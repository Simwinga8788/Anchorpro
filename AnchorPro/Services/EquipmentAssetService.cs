using System.Text.Json;
using AnchorPro.Data;
using AnchorPro.Data.Entities;
using AnchorPro.Data.Enums;
using AnchorPro.Data.Models;
using AnchorPro.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace AnchorPro.Services
{
    public class EquipmentAssetService : IEquipmentAssetService
    {
        private readonly IDbContextFactory<ApplicationDbContext> _factory;
        private readonly ICurrentTenantService _tenantService;
        private readonly ITimeZoneResolver _tzResolver;
        private readonly ISettingsService _settingsService;
        private readonly IAlertService _alertService;

        private static readonly JsonSerializerOptions JsonOpts = new()
        {
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        public EquipmentAssetService(
            IDbContextFactory<ApplicationDbContext> factory,
            ICurrentTenantService tenantService,
            ITimeZoneResolver tzResolver,
            ISettingsService settingsService,
            IAlertService alertService)
        {
            _factory = factory;
            _tenantService = tenantService;
            _tzResolver = tzResolver;
            _settingsService = settingsService;
            _alertService = alertService;
        }

        private async Task<int?> ResolveTenantIdAsync(ApplicationDbContext context, string? userId = null)
        {
            if (_tenantService.TenantId.HasValue) return _tenantService.TenantId;
            if (!string.IsNullOrWhiteSpace(userId))
            {
                var user = await context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
                if (user?.TenantId != null) return user.TenantId;
            }
            return context.CurrentTenantId;
        }

        private static bool IsTenantAuthorized(int? entityTenantId, int? currentTenantId)
        {
            // Platform owner (currentTenantId == null) can access any tenant when impersonation isn't set;
            // tenant users MUST strictly match TenantId.
            return !currentTenantId.HasValue || entityTenantId == currentTenantId;
        }

        private async Task<Equipment> GetOwnedEquipmentOrThrowAsync(ApplicationDbContext context, int equipmentId, int? tenantId, bool asNoTracking = false)
        {
            IQueryable<Equipment> query = context.Equipment;
            if (asNoTracking) query = query.AsNoTracking();
            var equip = await query.FirstOrDefaultAsync(e => e.Id == equipmentId);
            if (equip == null || !IsTenantAuthorized(equip.TenantId, tenantId))
                throw new KeyNotFoundException($"Equipment #{equipmentId} not found.");
            return equip;
        }

        // ═══════════════════════════════════════════════════════════════════════
        // 1. FLEET REGISTRY
        // ═══════════════════════════════════════════════════════════════════════

        public async Task<List<EquipmentRegistryItemDto>> GetFleetRegistryAsync(bool includeDecommissioned = false)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = _tenantService.TenantId;
            var (tz, _) = await _tzResolver.GetTenantTimeZoneAsync(tenantId);
            var todayLocal = _tzResolver.ToLocalDate(DateTime.UtcNow, tz);

            var equipQuery = context.Equipment
                .Include(e => e.Department)
                .Include(e => e.Customer)
                .AsNoTracking()
                .AsQueryable();

            if (!includeDecommissioned)
                equipQuery = equipQuery.Where(e => e.Status != EquipmentStatus.Decommissioned);

            var equipment = await equipQuery.OrderByDescending(e => e.CreatedAt).ToListAsync();
            if (!equipment.Any()) return new List<EquipmentRegistryItemDto>();

            var equipIds = equipment.Select(e => e.Id).ToList();

            var plans = await context.MaintenancePlans
                .Include(p => p.ActiveJobCard)
                .AsNoTracking()
                .Where(p => equipIds.Contains(p.EquipmentId) && p.IsActive)
                .ToListAsync();

            var jobs = await context.JobCards
                .AsNoTracking()
                .Where(j => j.EquipmentId.HasValue && equipIds.Contains(j.EquipmentId.Value))
                .Select(j => new { j.Id, EquipmentId = j.EquipmentId!.Value, j.Status, j.TotalCost })
                .ToListAsync();

            var openJobIds = jobs.Where(j => j.Status != JobStatus.Completed && j.Status != JobStatus.Cancelled).Select(j => j.Id).ToList();
            var openPartsByJob = openJobIds.Any()
                ? await context.JobCardParts.AsNoTracking()
                    .Where(p => openJobIds.Contains(p.JobCardId) && p.IsIssued)
                    .GroupBy(p => p.JobCardId)
                    .Select(g => new { JobId = g.Key, Cost = g.Sum(p => p.UnitCostSnapshot * p.QuantityUsed) })
                    .ToDictionaryAsync(x => x.JobId, x => x.Cost)
                : new Dictionary<int, decimal>();

            var openPosByJob = openJobIds.Any()
                ? await context.PurchaseOrders.AsNoTracking()
                    .Where(po => po.JobCardId.HasValue && openJobIds.Contains(po.JobCardId.Value) && po.Status == PurchaseOrderStatus.Received)
                    .GroupBy(po => po.JobCardId!.Value)
                    .Select(g => new { JobId = g.Key, Cost = g.Sum(po => po.TotalAmount) })
                    .ToDictionaryAsync(x => x.JobId, x => x.Cost)
                : new Dictionary<int, decimal>();

            var openExpensesByJob = openJobIds.Any()
                ? await context.Expenses.AsNoTracking()
                    .Where(e => e.JobCardId.HasValue && openJobIds.Contains(e.JobCardId.Value))
                    .GroupBy(e => e.JobCardId!.Value)
                    .Select(g => new { JobId = g.Key, Cost = g.Sum(e => e.Amount) })
                    .ToDictionaryAsync(x => x.JobId, x => x.Cost)
                : new Dictionary<int, decimal>();

            var standaloneCompCosts = await context.ComponentHistoryRecords.AsNoTracking()
                .Where(h => equipIds.Contains(h.EquipmentId) && h.JobCardId == null)
                .GroupBy(h => h.EquipmentId)
                .Select(g => new { EquipmentId = g.Key, Cost = g.Sum(h => h.Cost) })
                .ToDictionaryAsync(x => x.EquipmentId, x => x.Cost);

            var componentCounts = await context.EquipmentComponents.AsNoTracking()
                .Where(c => equipIds.Contains(c.EquipmentId))
                .GroupBy(c => c.EquipmentId)
                .Select(g => new { EquipmentId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.EquipmentId, x => x.Count);

            var result = new List<EquipmentRegistryItemDto>(equipment.Count);
            foreach (var e in equipment)
            {
                var eqPlans = plans.Where(p => p.EquipmentId == e.Id).ToList();
                int overdue = 0, dueSoon = 0;
                foreach (var p in eqPlans)
                {
                    var (status, _, _, _) = EvaluatePlanStatus(p, e.CurrentOperatingHours, tz, todayLocal);
                    if (status == "Overdue") overdue++;
                    else if (status == "DueToday" || status == "DueSoon") dueSoon++;
                }

                var eqJobs = jobs.Where(j => j.EquipmentId == e.Id).ToList();
                var completedSpend = eqJobs.Where(j => j.Status == JobStatus.Completed).Sum(j => j.TotalCost);
                var standaloneSpend = standaloneCompCosts.GetValueOrDefault(e.Id, 0m);

                var eqOpenJobs = eqJobs.Where(j => j.Status != JobStatus.Completed && j.Status != JobStatus.Cancelled).ToList();
                var wipCost = eqOpenJobs.Sum(j =>
                    openPartsByJob.GetValueOrDefault(j.Id, 0m) +
                    openPosByJob.GetValueOrDefault(j.Id, 0m) +
                    openExpensesByJob.GetValueOrDefault(j.Id, 0m));

                var pmStatus = overdue > 0 ? "Overdue"
                    : dueSoon > 0 ? "DueSoon"
                    : eqPlans.Count > 0 ? "OnTrack"
                    : "None";

                result.Add(MapEquipmentRegistryItem(e, eqPlans.Count, overdue, dueSoon, pmStatus,
                    eqOpenJobs.Count, componentCounts.GetValueOrDefault(e.Id, 0),
                    Math.Round(completedSpend + standaloneSpend, 2), Math.Round(wipCost, 2)));
            }

            return result;
        }

        private static EquipmentRegistryItemDto MapEquipmentRegistryItem(
            Equipment e, int pmActive, int pmOverdue, int pmDueSoon, string pmStatus,
            int activeJobs, int compCount, decimal lifetimeSpend, decimal wipCost)
        {
            return new EquipmentRegistryItemDto
            {
                Id = e.Id,
                Name = e.Name,
                FleetNumber = e.FleetNumber,
                Category = e.Category,
                SerialNumber = e.SerialNumber,
                ModelNumber = e.ModelNumber,
                Manufacturer = e.Manufacturer,
                RegistrationNumber = e.RegistrationNumber,
                YearOfManufacture = e.YearOfManufacture,
                Location = e.Location,
                DepartmentId = e.DepartmentId,
                DepartmentName = e.Department?.Name,
                CustomerId = e.CustomerId,
                CustomerName = e.Customer?.Name,
                Status = e.Status,
                HourlyRate = e.HourlyRate,
                CurrentOperatingHours = e.CurrentOperatingHours,
                LatestRawMeterReading = e.LatestRawMeterReading,
                MeterOffsetHours = e.MeterOffsetHours,
                LastMeterReadingDate = e.LastMeterReadingDate,
                MeterUnit = string.IsNullOrWhiteSpace(e.MeterUnit) ? "Hours" : e.MeterUnit,
                ScheduledHoursPerDay = e.ScheduledHoursPerDay,
                DecommissionedAt = e.DecommissionedAt,
                DecommissionReason = e.DecommissionReason,
                Notes = e.Notes,
                PmActivePlansCount = pmActive,
                PmOverdueCount = pmOverdue,
                PmDueSoonCount = pmDueSoon,
                PmStatus = pmStatus,
                ActiveJobsCount = activeJobs,
                ComponentCount = compCount,
                LifetimeFinalizedSpend = lifetimeSpend,
                OpenWipCost = wipCost
            };
        }

        // ═══════════════════════════════════════════════════════════════════════
        // 2. EQUIPMENT 360° OPERATIONAL DOSSIER
        // ═══════════════════════════════════════════════════════════════════════

        public async Task<EquipmentDossierDto?> GetEquipmentDossierAsync(int equipmentId, string period = "90d")
        {
            using var context = _factory.CreateDbContext();
            var tenantId = _tenantService.TenantId;

            var equip = await context.Equipment
                .Include(e => e.Department)
                .Include(e => e.Customer)
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.Id == equipmentId);

            if (equip == null || !IsTenantAuthorized(equip.TenantId, tenantId))
                return null;

            var (tz, tzId) = await _tzResolver.GetTenantTimeZoneAsync(equip.TenantId ?? tenantId);
            var nowUtc = DateTime.UtcNow;
            var todayLocal = _tzResolver.ToLocalDate(nowUtc, tz);

            var normalizedPeriod = (period ?? "90d").Trim().ToLowerInvariant();
            DateTime periodStartUtc = normalizedPeriod switch
            {
                "30d" => nowUtc.AddDays(-30),
                "90d" => nowUtc.AddDays(-90),
                "365d" => nowUtc.AddDays(-365),
                "all" => equip.CreatedAt < nowUtc.AddDays(-1) ? equip.CreatedAt : nowUtc.AddDays(-30),
                _ => nowUtc.AddDays(-90)
            };
            if (normalizedPeriod is not ("30d" or "90d" or "365d" or "all"))
                normalizedPeriod = "90d";

            // 1. Load all jobs for this equipment
            var allJobs = await context.JobCards
                .Include(j => j.JobType)
                .Include(j => j.AssignedTechnician)
                .Include(j => j.JobTasks)
                .AsNoTracking()
                .Where(j => j.EquipmentId == equipmentId)
                .OrderByDescending(j => j.CreatedAt)
                .ToListAsync();

            var completedAll = allJobs.Where(j => j.Status == JobStatus.Completed).ToList();
            var completedInPeriod = completedAll
                .Where(j => (j.ActualEndDate ?? j.UpdatedAt ?? j.CreatedAt) >= periodStartUtc)
                .ToList();
            var activeJobs = allJobs
                .Where(j => j.Status != JobStatus.Completed && j.Status != JobStatus.Cancelled)
                .ToList();

            // 2. Finalized Expenditure (6 mutually exclusive buckets — ZERO double counting!)
            var periodCompletedIds = completedInPeriod.Select(j => j.Id).ToList();
            var periodJobLinkedExpenses = periodCompletedIds.Any()
                ? await context.Expenses.AsNoTracking()
                    .Where(x => x.JobCardId.HasValue && periodCompletedIds.Contains(x.JobCardId.Value))
                    .SumAsync(x => x.Amount)
                : 0m;

            var periodStandaloneCompCost = await context.ComponentHistoryRecords.AsNoTracking()
                .Where(h => h.EquipmentId == equipmentId && h.JobCardId == null && h.EventDate >= periodStartUtc && h.EventDate <= nowUtc)
                .SumAsync(h => h.Cost);

            var breakdown = new ExpenditureBreakdownDto
            {
                LaborCost = Math.Round(completedInPeriod.Sum(j => j.LaborCost), 2),
                PartsCost = Math.Round(completedInPeriod.Sum(j => j.PartsCost), 2),
                DirectPurchaseCost = Math.Round(completedInPeriod.Sum(j => j.DirectPurchaseCost), 2),
                SubcontractingCost = Math.Round(completedInPeriod.Sum(j => j.SubcontractingCost), 2),
                JobLinkedExpenses = Math.Round(periodJobLinkedExpenses, 2),
                StandaloneComponentCost = Math.Round(periodStandaloneCompCost, 2)
            };
            breakdown.Total = Math.Round(
                breakdown.LaborCost + breakdown.PartsCost + breakdown.DirectPurchaseCost +
                breakdown.SubcontractingCost + breakdown.JobLinkedExpenses + breakdown.StandaloneComponentCost, 2);

            // Lifetime finalized spend (JobCard.TotalCost already includes its job-linked expenses)
            var lifetimeStandaloneCompCost = await context.ComponentHistoryRecords.AsNoTracking()
                .Where(h => h.EquipmentId == equipmentId && h.JobCardId == null)
                .SumAsync(h => h.Cost);
            var lifetimeFinalized = Math.Round(completedAll.Sum(j => j.TotalCost) + lifetimeStandaloneCompCost, 2);

            // WIP accrued cost on open jobs (separate from finalized expenditure)
            var activeJobIds = activeJobs.Select(j => j.Id).ToList();
            decimal wipAccrued = 0m;
            if (activeJobIds.Any())
            {
                var wipParts = await context.JobCardParts.AsNoTracking()
                    .Where(p => activeJobIds.Contains(p.JobCardId) && p.IsIssued)
                    .SumAsync(p => p.UnitCostSnapshot * p.QuantityUsed);
                var wipPos = await context.PurchaseOrders.AsNoTracking()
                    .Where(po => po.JobCardId.HasValue && activeJobIds.Contains(po.JobCardId.Value) && po.Status == PurchaseOrderStatus.Received)
                    .SumAsync(po => po.TotalAmount);
                var wipExp = await context.Expenses.AsNoTracking()
                    .Where(e => e.JobCardId.HasValue && activeJobIds.Contains(e.JobCardId.Value))
                    .SumAsync(e => e.Amount);
                wipAccrued = Math.Round(wipParts + wipPos + wipExp, 2);
            }

            decimal? costPerHour = equip.CurrentOperatingHours > 0
                ? Math.Round(lifetimeFinalized / equip.CurrentOperatingHours, 2)
                : null;

            // 3. Downtime & Availability (Calendar 24x7 + Explicit Scheduled Model ONLY when configured)
            var allEquipJobIds = allJobs.Select(j => j.Id).ToList();
            var downtimeRows = allEquipJobIds.Any()
                ? await context.DowntimeEntries
                    .Include(d => d.DowntimeCategory)
                    .Include(d => d.JobTask)
                        .ThenInclude(t => t!.JobCard)
                    .AsNoTracking()
                    .Where(d => d.JobTask != null && allEquipJobIds.Contains(d.JobTask.JobCardId))
                    .OrderByDescending(d => d.StartTime)
                    .ToListAsync()
                : new List<DowntimeEntry>();

            double recordedDowntimeHours = 0;
            foreach (var d in downtimeRows)
            {
                var start = d.StartTime < periodStartUtc ? periodStartUtc : d.StartTime;
                var endRaw = d.EndTime ?? nowUtc;
                var end = endRaw > nowUtc ? nowUtc : endRaw;
                if (end > start)
                {
                    recordedDowntimeHours += (end - start).TotalHours;
                }
            }

            double calendarPeriodHours = Math.Max(1.0, (nowUtc - periodStartUtc).TotalHours);
            double calendarDays = calendarPeriodHours / 24.0;

            decimal calAvailPct = (decimal)Math.Max(0.0, Math.Min(100.0, 100.0 * (calendarPeriodHours - recordedDowntimeHours) / calendarPeriodHours));
            calAvailPct = Math.Round(calAvailPct, 2);

            decimal? schedAvailPct = null;
            string schedCaption;
            if (equip.ScheduledHoursPerDay.HasValue && equip.ScheduledHoursPerDay.Value > 0m && equip.ScheduledHoursPerDay.Value <= 24m)
            {
                double schedTotal = calendarDays * (double)equip.ScheduledHoursPerDay.Value;
                var rawSched = Math.Max(0.0, Math.Min(100.0, 100.0 * (schedTotal - recordedDowntimeHours) / schedTotal));
                schedAvailPct = Math.Round((decimal)rawSched, 2);
                schedCaption = $"Nominal daily scheduled hours ({equip.ScheduledHoursPerDay.Value:0.##} h/day); does not model shift calendars.";
            }
            else
            {
                schedCaption = "Configure asset daily operating hours to track scheduled availability.";
            }

            string? downtimeWarning = null;
            if (equip.Status is EquipmentStatus.InWorkshop or EquipmentStatus.OutOfService or EquipmentStatus.AwaitingParts or EquipmentStatus.UnderOverhaul
                && recordedDowntimeHours == 0)
            {
                downtimeWarning = $"Asset status is '{equip.Status}' with 0 recorded task downtime entries in this period. Availability reflects task-logged downtime only.";
            }

            // 4. Structured Reliability: MTTR (Elapsed Clock) vs Mean Labour Effort (Logged Task Minutes)
            var breakdownJobs = completedInPeriod
                .Where(j => j.JobType != null &&
                    (j.JobType.Category == JobTypeCategory.BreakdownRepair ||
                     j.JobType.Category == JobTypeCategory.CorrectiveMaintenance))
                .ToList();

            var validClockBreakdowns = breakdownJobs
                .Where(j => j.ActualStartDate.HasValue && j.ActualEndDate.HasValue && j.ActualEndDate.Value >= j.ActualStartDate.Value)
                .ToList();

            decimal? mttrElapsed = validClockBreakdowns.Any()
                ? Math.Round((decimal)validClockBreakdowns.Average(j => (j.ActualEndDate!.Value - j.ActualStartDate!.Value).TotalHours), 2)
                : null;

            decimal? meanLabour = breakdownJobs.Any()
                ? Math.Round((decimal)breakdownJobs.Average(j => j.JobTasks.Sum(t => t.ActualDurationMinutes) / 60.0), 2)
                : null;

            // 5. Components, Plans, Meter Readings
            var components = await GetComponentsInternalAsync(context, equip);
            var plans = await GetMaintenancePlansInternalAsync(context, equip, tz, todayLocal);
            var readings = await GetMeterReadingsInternalAsync(context, equipmentId, 50);

            int pmOverdue = plans.Count(p => p.IsActive && p.ComputedStatus == "Overdue");
            int pmDueSoon = plans.Count(p => p.IsActive && (p.ComputedStatus == "DueSoon" || p.ComputedStatus == "DueToday"));
            int pmOnTrack = plans.Count(p => p.IsActive && (p.ComputedStatus == "OnTrack" || p.ComputedStatus == "ActiveJobOpen"));
            string pmSummaryStatus = pmOverdue > 0 ? "Overdue"
                : pmDueSoon > 0 ? "DueSoon"
                : plans.Any(p => p.IsActive) ? "OnTrack" : "None";

            var registryItem = MapEquipmentRegistryItem(
                equip, plans.Count(p => p.IsActive), pmOverdue, pmDueSoon, pmSummaryStatus,
                activeJobs.Count, components.Count, lifetimeFinalized, wipAccrued);

            var recentJobs = allJobs.Take(50).Select(j => new DossierJobSummaryDto
            {
                Id = j.Id,
                JobNumber = j.JobNumber,
                Description = j.Description,
                JobTypeName = j.JobType?.Name,
                JobTypeCategory = j.JobType?.Category ?? JobTypeCategory.General,
                Status = j.Status,
                Priority = j.Priority,
                AssignedTechnicianName = j.AssignedTechnician != null
                    ? $"{j.AssignedTechnician.FirstName} {j.AssignedTechnician.LastName}".Trim()
                    : null,
                CreatedAt = j.CreatedAt,
                ActualStartDate = j.ActualStartDate,
                ActualEndDate = j.ActualEndDate,
                ElapsedRepairHours = j.ActualStartDate.HasValue && j.ActualEndDate.HasValue && j.ActualEndDate >= j.ActualStartDate
                    ? Math.Round((decimal)(j.ActualEndDate.Value - j.ActualStartDate.Value).TotalHours, 2)
                    : null,
                LoggedLabourHours = Math.Round((decimal)(j.JobTasks.Sum(t => t.ActualDurationMinutes) / 60.0), 2),
                TotalCost = j.TotalCost
            }).ToList();

            var recentDowntime = downtimeRows.Take(50).Select(d => new DossierDowntimeDto
            {
                Id = d.Id,
                JobCardId = d.JobTask?.JobCardId ?? 0,
                JobNumber = d.JobTask?.JobCard?.JobNumber,
                TaskName = d.JobTask?.Name,
                CategoryName = d.DowntimeCategory?.Name ?? "Uncategorized",
                StartTime = d.StartTime,
                EndTime = d.EndTime,
                DurationMinutes = d.DurationMinutes > 0
                    ? d.DurationMinutes
                    : (int)Math.Max(0, ((d.EndTime ?? nowUtc) - d.StartTime).TotalMinutes),
                Notes = d.Notes
            }).ToList();

            return new EquipmentDossierDto
            {
                Equipment = registryItem,
                Period = normalizedPeriod,
                PeriodStartUtc = periodStartUtc,
                PeriodEndUtc = nowUtc,
                TenantTimezone = tzId,
                Kpis = new EquipmentDossierKpisDto
                {
                    CalendarAvailabilityPercent = calAvailPct,
                    ScheduledAvailabilityPercent = schedAvailPct,
                    ScheduledHoursPerDay = equip.ScheduledHoursPerDay,
                    ScheduledAvailabilityCaption = schedCaption,
                    RecordedDowntimeHours = Math.Round((decimal)recordedDowntimeHours, 2),
                    CalendarPeriodHours = Math.Round((decimal)calendarPeriodHours, 2),
                    DowntimeCoverageMode = "TaskScopedDowntimeOnly",
                    DowntimeCompletenessWarning = downtimeWarning,
                    FinalizedExpenditure = breakdown,
                    WipAccruedCost = wipAccrued,
                    LifetimeFinalizedExpenditure = lifetimeFinalized,
                    CostPerOperatingHour = costPerHour,
                    BreakdownCount = breakdownJobs.Count,
                    MttrElapsedHours = mttrElapsed,
                    MttrSampleSize = validClockBreakdowns.Count,
                    MeanLabourHoursPerRepair = meanLabour,
                    ActiveJobCardsCount = activeJobs.Count,
                    CompletedJobCardsInPeriod = completedInPeriod.Count,
                    PmTotalPlans = plans.Count(p => p.IsActive),
                    PmOverdueCount = pmOverdue,
                    PmDueSoonCount = pmDueSoon,
                    PmOnTrackCount = pmOnTrack,
                    ComponentsTotal = components.Count,
                    ComponentsNeedsAttention = components.Count(c =>
                        c.Status is ComponentPositionStatus.NeedsInspection or ComponentPositionStatus.Degraded or ComponentPositionStatus.UnderRebuild
                        || (c.LifeUsedPercent.HasValue && c.LifeUsedPercent.Value >= 85m))
                },
                Components = components,
                MaintenancePlans = plans,
                RecentMeterReadings = readings,
                RecentJobCards = recentJobs,
                RecentDowntimeEntries = recentDowntime
            };
        }

        // ═══════════════════════════════════════════════════════════════════════
        // 3. DECOMMISSION & REACTIVATE
        // ═══════════════════════════════════════════════════════════════════════

        public async Task DecommissionEquipmentAsync(int equipmentId, string reason, string userId)
        {
            if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 5)
                throw new ArgumentException("A decommission reason of at least 5 characters is required.");

            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);
            var equip = await GetOwnedEquipmentOrThrowAsync(context, equipmentId, tenantId);

            if (equip.Status == EquipmentStatus.Decommissioned)
                throw new ConflictDomainException("Equipment is already decommissioned.");

            var oldStatus = equip.Status;
            equip.Status = EquipmentStatus.Decommissioned;
            equip.DecommissionedAt = DateTime.UtcNow;
            equip.DecommissionedBy = userId;
            equip.DecommissionReason = reason.Trim();
            equip.UpdatedAt = DateTime.UtcNow;
            equip.UpdatedBy = userId;

            // Deactivate active maintenance plans so no new PM alerts/jobs fire
            var activePlans = await context.MaintenancePlans
                .Where(p => p.EquipmentId == equipmentId && p.IsActive)
                .ToListAsync();
            foreach (var p in activePlans)
            {
                p.IsActive = false;
                p.UpdatedAt = DateTime.UtcNow;
                p.UpdatedBy = userId;
            }

            context.SystemAuditLogs.Add(new SystemAuditLog
            {
                TenantId = equip.TenantId,
                Module = "Equipment",
                Action = $"Decommission_{equip.Id}",
                ChangedBy = userId,
                OldValue = oldStatus.ToString(),
                NewValue = $"Decommissioned: {reason.Trim()}",
                Timestamp = DateTime.UtcNow
            });

            await context.SaveChangesAsync();
        }

        public async Task ReactivateEquipmentAsync(int equipmentId, string userId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);
            var equip = await GetOwnedEquipmentOrThrowAsync(context, equipmentId, tenantId);

            if (equip.Status != EquipmentStatus.Decommissioned)
                throw new ConflictDomainException("Equipment is not currently decommissioned.");

            equip.Status = EquipmentStatus.Operational;
            equip.DecommissionedAt = null;
            equip.DecommissionedBy = null;
            equip.DecommissionReason = null;
            equip.UpdatedAt = DateTime.UtcNow;
            equip.UpdatedBy = userId;

            context.SystemAuditLogs.Add(new SystemAuditLog
            {
                TenantId = equip.TenantId,
                Module = "Equipment",
                Action = $"Reactivate_{equip.Id}",
                ChangedBy = userId,
                OldValue = EquipmentStatus.Decommissioned.ToString(),
                NewValue = EquipmentStatus.Operational.ToString(),
                Timestamp = DateTime.UtcNow
            });

            await context.SaveChangesAsync();
        }

        // ═══════════════════════════════════════════════════════════════════════
        // 4. AUDITED METER READING ENGINE (Amendments 1, 2, 6)
        // ═══════════════════════════════════════════════════════════════════════

        public async Task<List<MeterReadingDto>> GetMeterReadingsAsync(int equipmentId, int limit = 100)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = _tenantService.TenantId;
            await GetOwnedEquipmentOrThrowAsync(context, equipmentId, tenantId, asNoTracking: true);
            return await GetMeterReadingsInternalAsync(context, equipmentId, Math.Clamp(limit, 1, 500));
        }

        private static async Task<List<MeterReadingDto>> GetMeterReadingsInternalAsync(ApplicationDbContext context, int equipmentId, int limit)
        {
            return await context.EquipmentMeterReadings
                .Include(r => r.JobCard)
                .AsNoTracking()
                .Where(r => r.EquipmentId == equipmentId)
                .OrderByDescending(r => r.RecordedAt)
                .ThenByDescending(r => r.Id)
                .Take(limit)
                .Select(r => new MeterReadingDto
                {
                    Id = r.Id,
                    EquipmentId = r.EquipmentId,
                    RawMeterReading = r.RawMeterReading,
                    AppliedMeterOffsetHours = r.AppliedMeterOffsetHours,
                    CumulativeEquipmentHours = r.CumulativeEquipmentHours,
                    PreviousCumulativeHours = r.PreviousCumulativeHours,
                    DeltaHours = r.DeltaHours,
                    RecordedAt = r.RecordedAt,
                    RecordedByUserId = r.RecordedByUserId,
                    RecordedByName = r.RecordedByName,
                    Source = r.Source,
                    IsBackdated = r.IsBackdated,
                    IsMeterResetOrRollover = r.IsMeterResetOrRollover,
                    IsSuperseded = r.IsSuperseded,
                    CorrectsReadingId = r.CorrectsReadingId,
                    OverrideReason = r.OverrideReason,
                    JobCardId = r.JobCardId,
                    JobNumber = r.JobCard != null ? r.JobCard.JobNumber : null,
                    Notes = r.Notes
                })
                .ToListAsync();
        }

        public async Task<MeterReadingDto> RecordMeterReadingAsync(
            int equipmentId, RecordMeterReadingRequest req, string userId, IList<string> userRoles)
        {
            if (req.RawMeterReading < 0m)
                throw new ArgumentException("Meter reading cannot be negative.");

            bool isPrivileged = userRoles.Any(r =>
                r.Equals("Admin", StringComparison.OrdinalIgnoreCase) ||
                r.Equals("Supervisor", StringComparison.OrdinalIgnoreCase));

            bool isOverrideOp = req.IsBackdated || req.IsMeterReplacement || req.IsMeterRollover || req.CorrectsReadingId.HasValue;

            // Amendment 6: Strict Admin / Supervisor only for backdated, replacement, rollover & correction
            if (isOverrideOp && !isPrivileged)
                throw new ForbiddenDomainException("Only Admin and Supervisor roles are authorized to record backdated readings, meter replacements, rollovers, or corrections.");

            if (isOverrideOp && (string.IsNullOrWhiteSpace(req.OverrideReason) || req.OverrideReason.Trim().Length < 10))
                throw new ArgumentException("An OverrideReason of at least 10 characters is required for replacements, rollovers, backdated entries, or corrections.");

            int modeCount = (req.IsMeterReplacement ? 1 : 0) + (req.IsMeterRollover ? 1 : 0) + (req.CorrectsReadingId.HasValue ? 1 : 0);
            if (modeCount > 1)
                throw new ArgumentException("Specify at most one override mode (Meter Replacement, Meter Rollover, or Correction) per request.");

            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);

            var recorder = await context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
            var recorderName = recorder != null
                ? $"{recorder.FirstName} {recorder.LastName}".Trim()
                : "Workshop User";
            if (string.IsNullOrWhiteSpace(recorderName)) recorderName = recorder?.Email ?? userId;

            if (req.JobCardId.HasValue)
            {
                var jc = await context.JobCards.AsNoTracking().FirstOrDefaultAsync(j => j.Id == req.JobCardId.Value);
                if (jc == null || !IsTenantAuthorized(jc.TenantId, tenantId) || jc.EquipmentId != equipmentId)
                    throw new ArgumentException("Linked Job Card does not exist for this equipment.");
            }

            await using var tx = await context.Database.BeginTransactionAsync();

            // Row-level FOR UPDATE lock on Equipment to serialize concurrent meter submissions
            await context.Database.ExecuteSqlRawAsync("SELECT 1 FROM \"Equipment\" WHERE \"Id\" = {0} FOR UPDATE", equipmentId);
            var equip = await context.Equipment.FirstOrDefaultAsync(e => e.Id == equipmentId);

            if (equip == null || !IsTenantAuthorized(equip.TenantId, tenantId))
                throw new KeyNotFoundException($"Equipment #{equipmentId} not found.");

            if (equip.Status == EquipmentStatus.Decommissioned)
                throw new ConflictDomainException("Cannot log meter readings against a decommissioned asset.");

            var nowUtc = DateTime.UtcNow;
            var recordedAt = req.RecordedAt.HasValue
                ? DateTime.SpecifyKind(req.RecordedAt.Value.ToUniversalTime(), DateTimeKind.Utc)
                : nowUtc;

            if (recordedAt > nowUtc.AddMinutes(5))
                throw new ArgumentException("Reading timestamp cannot be in the future.");

            var activeChain = await context.EquipmentMeterReadings
                .Where(r => r.EquipmentId == equipmentId && !r.IsSuperseded)
                .OrderBy(r => r.RecordedAt)
                .ThenBy(r => r.Id)
                .ToListAsync();

            EquipmentMeterReading created;

            if (req.CorrectsReadingId.HasValue)
            {
                // ── AMENDMENT 2: Backdated Correction + Full Chronological Chain Recalculation ──
                var target = activeChain.FirstOrDefault(r => r.Id == req.CorrectsReadingId.Value);
                if (target == null)
                    throw new KeyNotFoundException($"Active meter reading #{req.CorrectsReadingId.Value} not found for this equipment.");

                decimal appliedOffset = target.AppliedMeterOffsetHours;
                decimal newCumulative = Math.Round(appliedOffset + req.RawMeterReading, 2);
                if (newCumulative < 0m)
                    throw new ArgumentException("Corrected cumulative hours cannot be negative.");

                target.IsSuperseded = true;
                target.UpdatedAt = nowUtc;
                target.UpdatedBy = userId;

                created = new EquipmentMeterReading
                {
                    TenantId = equip.TenantId,
                    EquipmentId = equipmentId,
                    RawMeterReading = Math.Round(req.RawMeterReading, 2),
                    AppliedMeterOffsetHours = appliedOffset,
                    CumulativeEquipmentHours = newCumulative,
                    PreviousCumulativeHours = 0m,
                    DeltaHours = 0m,
                    RecordedAt = req.RecordedAt.HasValue ? recordedAt : target.RecordedAt,
                    RecordedByUserId = userId,
                    RecordedByName = recorderName,
                    Source = MeterReadingSource.Correction,
                    IsBackdated = true,
                    IsMeterResetOrRollover = target.IsMeterResetOrRollover,
                    IsSuperseded = false,
                    CorrectsReadingId = target.Id,
                    OverrideReason = req.OverrideReason!.Trim(),
                    JobCardId = req.JobCardId ?? target.JobCardId,
                    Notes = req.Notes,
                    CreatedAt = nowUtc,
                    CreatedBy = userId
                };

                context.EquipmentMeterReadings.Add(created);
                await context.SaveChangesAsync(); // get created.Id for deterministic ordering

                // Rebuild and validate entire chronological chain
                var updatedChain = activeChain
                    .Where(r => r.Id != target.Id)
                    .Append(created)
                    .OrderBy(r => r.RecordedAt)
                    .ThenBy(r => r.Id)
                    .ToList();

                decimal runningPrev = 0m;
                for (int i = 0; i < updatedChain.Count; i++)
                {
                    var row = updatedChain[i];
                    var delta = Math.Round(row.CumulativeEquipmentHours - runningPrev, 2);
                    if (i > 0 && delta < 0m)
                    {
                        throw new ArgumentException(
                            $"Correction invalidates chronology: reading at {row.RecordedAt:u} ({row.CumulativeEquipmentHours:0.##}h) would precede lower cumulative hours ({runningPrev:0.##}h, delta {delta:0.##}h).");
                    }
                    row.PreviousCumulativeHours = runningPrev;
                    row.DeltaHours = delta;
                    runningPrev = row.CumulativeEquipmentHours;
                }

                var latest = updatedChain.Last();
                equip.CurrentOperatingHours = latest.CumulativeEquipmentHours;
                equip.LatestRawMeterReading = latest.RawMeterReading;
                equip.MeterOffsetHours = latest.AppliedMeterOffsetHours;
                equip.LastMeterReadingDate = latest.RecordedAt;
                equip.UpdatedAt = nowUtc;
                equip.UpdatedBy = userId;

                context.SystemAuditLogs.Add(new SystemAuditLog
                {
                    TenantId = equip.TenantId,
                    Module = "EquipmentMeters",
                    Action = $"MeterCorrection_{equip.Id}",
                    ChangedBy = userId,
                    OldValue = $"Reading #{target.Id}: Raw={target.RawMeterReading}, Cumulative={target.CumulativeEquipmentHours}",
                    NewValue = $"Reading #{created.Id}: Raw={created.RawMeterReading}, Cumulative={created.CumulativeEquipmentHours} | Reason: {req.OverrideReason!.Trim()}",
                    Timestamp = nowUtc
                });
            }
            else if (req.IsMeterReplacement)
            {
                // ── AMENDMENT 1: Unified Meter Replacement Offset (Zeroed & Non-Zero Replacement Gauges) ──
                decimal prevCumulative = equip.CurrentOperatingHours;
                decimal prevRaw = equip.LatestRawMeterReading;
                decimal prevOffset = equip.MeterOffsetHours;
                decimal actualCumulativeAtSwap = Math.Round(req.ActualCumulativeHoursAtReplacement ?? prevCumulative, 2);

                if (actualCumulativeAtSwap < prevCumulative)
                    throw new ArgumentException(
                        $"Actual cumulative hours at replacement ({actualCumulativeAtSwap:0.##}) cannot be lower than current lifetime hours ({prevCumulative:0.##}).");

                ValidatePlausibilityJump(prevCumulative, actualCumulativeAtSwap, equip.LastMeterReadingDate, recordedAt, req.ConfirmAnomaly, isPrivileged, req.OverrideReason);

                // Supports zeroed gauge (Raw=0 -> Offset=actualCumulative) AND used gauge (Raw>0 -> Offset can be negative!)
                decimal newOffset = Math.Round(actualCumulativeAtSwap - req.RawMeterReading, 2);
                decimal delta = Math.Round(actualCumulativeAtSwap - prevCumulative, 2);

                created = new EquipmentMeterReading
                {
                    TenantId = equip.TenantId,
                    EquipmentId = equipmentId,
                    RawMeterReading = Math.Round(req.RawMeterReading, 2),
                    AppliedMeterOffsetHours = newOffset,
                    CumulativeEquipmentHours = actualCumulativeAtSwap,
                    PreviousCumulativeHours = prevCumulative,
                    DeltaHours = delta,
                    RecordedAt = recordedAt,
                    RecordedByUserId = userId,
                    RecordedByName = recorderName,
                    Source = MeterReadingSource.MeterReplacement,
                    IsBackdated = false,
                    IsMeterResetOrRollover = true,
                    OverrideReason = req.OverrideReason!.Trim(),
                    JobCardId = req.JobCardId,
                    Notes = req.Notes,
                    CreatedAt = nowUtc,
                    CreatedBy = userId
                };

                equip.MeterOffsetHours = newOffset;
                equip.LatestRawMeterReading = created.RawMeterReading;
                equip.CurrentOperatingHours = actualCumulativeAtSwap;
                equip.LastMeterReadingDate = recordedAt;
                equip.UpdatedAt = nowUtc;
                equip.UpdatedBy = userId;

                context.EquipmentMeterReadings.Add(created);
                context.SystemAuditLogs.Add(new SystemAuditLog
                {
                    TenantId = equip.TenantId,
                    Module = "EquipmentMeters",
                    Action = $"MeterReplacement_{equip.Id}",
                    ChangedBy = userId,
                    OldValue = $"Raw={prevRaw}, Offset={prevOffset}, Cumulative={prevCumulative}",
                    NewValue = $"Raw={created.RawMeterReading}, NewOffset={newOffset}, Cumulative={actualCumulativeAtSwap} | Reason: {req.OverrideReason!.Trim()}",
                    Timestamp = nowUtc
                });
            }
            else if (req.IsMeterRollover)
            {
                // ── AMENDMENT 1: Meter Rollover (e.g., 9,999.9 -> 12.0 with RolloverMaxValue = 10,000) ──
                if (!req.RolloverMaxValue.HasValue || req.RolloverMaxValue.Value <= equip.LatestRawMeterReading)
                    throw new ArgumentException($"RolloverMaxValue must be greater than the previous raw reading ({equip.LatestRawMeterReading:0.##}).");

                if (req.RawMeterReading >= equip.LatestRawMeterReading)
                    throw new ArgumentException($"Rollover raw reading ({req.RawMeterReading:0.##}) must be less than the previous raw reading ({equip.LatestRawMeterReading:0.##}).");

                decimal prevCumulative = equip.CurrentOperatingHours;
                decimal newOffset = Math.Round(equip.MeterOffsetHours + req.RolloverMaxValue.Value, 2);
                decimal newCumulative = Math.Round(newOffset + req.RawMeterReading, 2);

                ValidatePlausibilityJump(prevCumulative, newCumulative, equip.LastMeterReadingDate, recordedAt, req.ConfirmAnomaly, isPrivileged, req.OverrideReason);

                created = new EquipmentMeterReading
                {
                    TenantId = equip.TenantId,
                    EquipmentId = equipmentId,
                    RawMeterReading = Math.Round(req.RawMeterReading, 2),
                    AppliedMeterOffsetHours = newOffset,
                    CumulativeEquipmentHours = newCumulative,
                    PreviousCumulativeHours = prevCumulative,
                    DeltaHours = Math.Round(newCumulative - prevCumulative, 2),
                    RecordedAt = recordedAt,
                    RecordedByUserId = userId,
                    RecordedByName = recorderName,
                    Source = MeterReadingSource.MeterRollover,
                    IsBackdated = false,
                    IsMeterResetOrRollover = true,
                    OverrideReason = req.OverrideReason!.Trim(),
                    JobCardId = req.JobCardId,
                    Notes = req.Notes,
                    CreatedAt = nowUtc,
                    CreatedBy = userId
                };

                equip.MeterOffsetHours = newOffset;
                equip.LatestRawMeterReading = created.RawMeterReading;
                equip.CurrentOperatingHours = newCumulative;
                equip.LastMeterReadingDate = recordedAt;
                equip.UpdatedAt = nowUtc;
                equip.UpdatedBy = userId;

                context.EquipmentMeterReadings.Add(created);
                context.SystemAuditLogs.Add(new SystemAuditLog
                {
                    TenantId = equip.TenantId,
                    Module = "EquipmentMeters",
                    Action = $"MeterRollover_{equip.Id}",
                    ChangedBy = userId,
                    OldValue = $"Cumulative={prevCumulative}",
                    NewValue = $"RolloverMax={req.RolloverMaxValue.Value}, Raw={created.RawMeterReading}, Cumulative={newCumulative} | Reason: {req.OverrideReason!.Trim()}",
                    Timestamp = nowUtc
                });
            }
            else
            {
                // ── Standard Current Reading OR Backdated Historical Insertion ──
                var latestRow = activeChain.LastOrDefault();
                bool actuallyBackdated = latestRow != null && recordedAt < latestRow.RecordedAt;

                if (actuallyBackdated)
                {
                    if (!isPrivileged)
                        throw new ForbiddenDomainException("Only Admin and Supervisor roles may record backdated meter readings.");
                    if (string.IsNullOrWhiteSpace(req.OverrideReason) || req.OverrideReason.Trim().Length < 10)
                        throw new ArgumentException("An OverrideReason of at least 10 characters is required for backdated readings.");

                    var prevRow = activeChain.LastOrDefault(r => r.RecordedAt <= recordedAt);
                    var nextRow = activeChain.FirstOrDefault(r => r.RecordedAt > recordedAt);

                    decimal appliedOffset = prevRow?.AppliedMeterOffsetHours ?? 0m;
                    decimal newCumulative = Math.Round(appliedOffset + req.RawMeterReading, 2);
                    decimal prevCumulative = prevRow?.CumulativeEquipmentHours ?? 0m;

                    if (newCumulative < prevCumulative)
                        throw new ArgumentException($"Backdated cumulative hours ({newCumulative:0.##}) cannot be less than prior reading ({prevCumulative:0.##}).");
                    if (nextRow != null && newCumulative > nextRow.CumulativeEquipmentHours)
                        throw new ArgumentException($"Backdated cumulative hours ({newCumulative:0.##}) cannot exceed the subsequent reading ({nextRow.CumulativeEquipmentHours:0.##} at {nextRow.RecordedAt:u}).");

                    created = new EquipmentMeterReading
                    {
                        TenantId = equip.TenantId,
                        EquipmentId = equipmentId,
                        RawMeterReading = Math.Round(req.RawMeterReading, 2),
                        AppliedMeterOffsetHours = appliedOffset,
                        CumulativeEquipmentHours = newCumulative,
                        PreviousCumulativeHours = prevCumulative,
                        DeltaHours = Math.Round(newCumulative - prevCumulative, 2),
                        RecordedAt = recordedAt,
                        RecordedByUserId = userId,
                        RecordedByName = recorderName,
                        Source = req.Source,
                        IsBackdated = true,
                        IsMeterResetOrRollover = false,
                        OverrideReason = req.OverrideReason!.Trim(),
                        JobCardId = req.JobCardId,
                        Notes = req.Notes,
                        CreatedAt = nowUtc,
                        CreatedBy = userId
                    };
                    context.EquipmentMeterReadings.Add(created);

                    // Recalculate immediate chronological successor
                    if (nextRow != null)
                    {
                        nextRow.PreviousCumulativeHours = newCumulative;
                        nextRow.DeltaHours = Math.Round(nextRow.CumulativeEquipmentHours - newCumulative, 2);
                    }
                }
                else
                {
                    // Standard forward reading
                    decimal appliedOffset = equip.MeterOffsetHours;
                    decimal newCumulative = Math.Round(appliedOffset + req.RawMeterReading, 2);
                    decimal prevCumulative = equip.CurrentOperatingHours;

                    if (newCumulative < prevCumulative)
                    {
                        throw new ArgumentException(
                            $"Meter reading ({req.RawMeterReading:0.##} → cumulative {newCumulative:0.##}h) is lower than current hours ({prevCumulative:0.##}h). Use Meter Replacement or Rollover (Admin/Supervisor) if the gauge was replaced or rolled over.");
                    }

                    // Plausibility jump guard (skip on initial baseline when CurrentOperatingHours == 0 & no prior reading)
                    if (equip.LastMeterReadingDate.HasValue && prevCumulative > 0m)
                    {
                        ValidatePlausibilityJump(prevCumulative, newCumulative, equip.LastMeterReadingDate, recordedAt, req.ConfirmAnomaly, isPrivileged, req.OverrideReason);
                    }

                    created = new EquipmentMeterReading
                    {
                        TenantId = equip.TenantId,
                        EquipmentId = equipmentId,
                        RawMeterReading = Math.Round(req.RawMeterReading, 2),
                        AppliedMeterOffsetHours = appliedOffset,
                        CumulativeEquipmentHours = newCumulative,
                        PreviousCumulativeHours = prevCumulative,
                        DeltaHours = Math.Round(newCumulative - prevCumulative, 2),
                        RecordedAt = recordedAt,
                        RecordedByUserId = userId,
                        RecordedByName = recorderName,
                        Source = req.Source,
                        IsBackdated = false,
                        IsMeterResetOrRollover = false,
                        OverrideReason = req.ConfirmAnomaly ? req.OverrideReason?.Trim() : null,
                        JobCardId = req.JobCardId,
                        Notes = req.Notes,
                        CreatedAt = nowUtc,
                        CreatedBy = userId
                    };

                    equip.LatestRawMeterReading = created.RawMeterReading;
                    equip.CurrentOperatingHours = newCumulative;
                    equip.LastMeterReadingDate = recordedAt;
                    equip.UpdatedAt = nowUtc;
                    equip.UpdatedBy = userId;

                    context.EquipmentMeterReadings.Add(created);
                }
            }

            await context.SaveChangesAsync();
            await tx.CommitAsync();

            // Re-evaluate PM alerts with cycle-keyed deduplication (Amendment 8)
            try
            {
                await EvaluatePmAlertsForEquipmentAsync(equipmentId);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Warning: PM alert evaluation failed after meter update on equipment #{equipmentId}: {ex.Message}");
            }

            return new MeterReadingDto
            {
                Id = created.Id,
                EquipmentId = created.EquipmentId,
                RawMeterReading = created.RawMeterReading,
                AppliedMeterOffsetHours = created.AppliedMeterOffsetHours,
                CumulativeEquipmentHours = created.CumulativeEquipmentHours,
                PreviousCumulativeHours = created.PreviousCumulativeHours,
                DeltaHours = created.DeltaHours,
                RecordedAt = created.RecordedAt,
                RecordedByUserId = created.RecordedByUserId,
                RecordedByName = created.RecordedByName,
                Source = created.Source,
                IsBackdated = created.IsBackdated,
                IsMeterResetOrRollover = created.IsMeterResetOrRollover,
                IsSuperseded = created.IsSuperseded,
                CorrectsReadingId = created.CorrectsReadingId,
                OverrideReason = created.OverrideReason,
                JobCardId = created.JobCardId,
                Notes = created.Notes
            };
        }

        private static void ValidatePlausibilityJump(
            decimal prevCumulative,
            decimal newCumulative,
            DateTime? lastReadingDateUtc,
            DateTime newReadingDateUtc,
            bool confirmAnomaly,
            bool isPrivileged,
            string? overrideReason)
        {
            if (!lastReadingDateUtc.HasValue) return;
            var delta = newCumulative - prevCumulative;
            if (delta <= 0m) return;

            var elapsedHours = Math.Max(0.0, (newReadingDateUtc - lastReadingDateUtc.Value).TotalHours);
            // Physical ceiling: 24h/day elapsed + 10% tolerance + 24h grace for catch-up readings
            var maxPlausible = (decimal)(elapsedHours * 1.1 + 24.0);
            if (delta > maxPlausible)
            {
                if (!confirmAnomaly)
                {
                    throw new UnprocessableDomainException(
                        $"Reading jump of +{delta:0.##}h over {elapsedHours:0.#} elapsed clock hours exceeds physical ceiling (~{maxPlausible:0.#}h). Confirm anomaly with reason to proceed.",
                        code: "ANOMALY_CONFIRMATION_REQUIRED",
                        details: new { deltaHours = delta, elapsedClockHours = Math.Round(elapsedHours, 1), maxPlausibleHours = Math.Round(maxPlausible, 1) });
                }
                if (!isPrivileged)
                {
                    throw new ForbiddenDomainException("Only Admin or Supervisor can confirm an anomalous operating-hour jump.");
                }
                if (string.IsNullOrWhiteSpace(overrideReason) || overrideReason.Trim().Length < 10)
                {
                    throw new ArgumentException("An OverrideReason of at least 10 characters is required to confirm an anomalous reading jump.");
                }
            }
        }

        // ═══════════════════════════════════════════════════════════════════════
        // 5. COMPONENT HIERARCHY & PHYSICAL UNIT LINEAGE (Amendment 5)
        // ═══════════════════════════════════════════════════════════════════════

        public async Task<List<EquipmentComponentDto>> GetComponentsAsync(int equipmentId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = _tenantService.TenantId;
            var equip = await GetOwnedEquipmentOrThrowAsync(context, equipmentId, tenantId, asNoTracking: true);
            return await GetComponentsInternalAsync(context, equip);
        }

        private static async Task<List<EquipmentComponentDto>> GetComponentsInternalAsync(ApplicationDbContext context, Equipment equip)
        {
            var comps = await context.EquipmentComponents
                .Include(c => c.CurrentUnit)
                .Include(c => c.ParentComponent)
                .AsNoTracking()
                .Where(c => c.EquipmentId == equip.Id)
                .OrderBy(c => c.ParentComponentId.HasValue ? 1 : 0)
                .ThenBy(c => c.SystemType)
                .ThenBy(c => c.PositionCode ?? c.Name)
                .ToListAsync();

            var compIds = comps.Select(c => c.Id).ToList();
            var historyCounts = compIds.Any()
                ? await context.ComponentHistoryRecords.AsNoTracking()
                    .Where(h => compIds.Contains(h.EquipmentComponentId))
                    .GroupBy(h => h.EquipmentComponentId)
                    .Select(g => new { ComponentId = g.Key, Count = g.Count() })
                    .ToDictionaryAsync(x => x.ComponentId, x => x.Count)
                : new Dictionary<int, int>();

            var childCounts = comps
                .Where(c => c.ParentComponentId.HasValue)
                .GroupBy(c => c.ParentComponentId!.Value)
                .ToDictionary(g => g.Key, g => g.Count());

            return comps.Select(c =>
            {
                decimal hrsSinceInstall = Math.Max(0m, equip.CurrentOperatingHours - c.InstalledAtEquipmentHours);
                decimal unitTotalHrs = c.CurrentUnit != null
                    ? Math.Round(c.CurrentUnit.HoursAtLastInstall + hrsSinceInstall, 2)
                    : Math.Round(hrsSinceInstall, 2);

                decimal? lifePct = c.ExpectedLifeHours.HasValue && c.ExpectedLifeHours.Value > 0m
                    ? Math.Round((unitTotalHrs / c.ExpectedLifeHours.Value) * 100m, 1)
                    : null;

                return new EquipmentComponentDto
                {
                    Id = c.Id,
                    EquipmentId = c.EquipmentId,
                    ParentComponentId = c.ParentComponentId,
                    ParentComponentName = c.ParentComponent?.Name,
                    SystemType = c.SystemType,
                    PositionCode = c.PositionCode,
                    Name = c.Name,
                    ExpectedLifeHours = c.ExpectedLifeHours,
                    CurrentUnitId = c.CurrentUnitId,
                    CurrentUnit = c.CurrentUnit == null ? null : new ComponentUnitDto
                    {
                        Id = c.CurrentUnit.Id,
                        PartNumber = c.CurrentUnit.PartNumber,
                        SerialNumber = c.CurrentUnit.SerialNumber,
                        Manufacturer = c.CurrentUnit.Manufacturer,
                        Model = c.CurrentUnit.Model,
                        Condition = c.CurrentUnit.Condition,
                        HoursAtLastInstall = c.CurrentUnit.HoursAtLastInstall,
                        RebuildCount = c.CurrentUnit.RebuildCount,
                        Notes = c.CurrentUnit.Notes
                    },
                    InstalledDate = c.InstalledDate,
                    InstalledAtEquipmentHours = c.InstalledAtEquipmentHours,
                    UnitAccumulatedHours = unitTotalHrs,
                    LifeUsedPercent = lifePct,
                    Status = c.Status,
                    Notes = c.Notes,
                    HistoryCount = historyCounts.GetValueOrDefault(c.Id, 0),
                    ChildCount = childCounts.GetValueOrDefault(c.Id, 0)
                };
            }).ToList();
        }

        private async Task ValidateParentComponentAsync(ApplicationDbContext context, int equipmentId, int? tenantId, int? currentComponentId, int? parentComponentId)
        {
            if (!parentComponentId.HasValue) return;
            if (currentComponentId.HasValue && parentComponentId.Value == currentComponentId.Value)
                throw new ArgumentException("A component cannot be its own parent.");

            var allComps = await context.EquipmentComponents.AsNoTracking()
                .Where(c => c.EquipmentId == equipmentId)
                .Select(c => new { c.Id, c.ParentComponentId, c.TenantId })
                .ToDictionaryAsync(c => c.Id);

            if (!allComps.TryGetValue(parentComponentId.Value, out var parent) || !IsTenantAuthorized(parent.TenantId, tenantId))
                throw new ArgumentException("Parent component must belong to the same equipment and tenant.");

            // Walk ancestors up to max depth 5 to detect cycles or excessive nesting
            int depth = 1;
            int? cursor = parent.ParentComponentId;
            var visited = new HashSet<int> { parentComponentId.Value };
            if (currentComponentId.HasValue) visited.Add(currentComponentId.Value);

            while (cursor.HasValue)
            {
                if (!visited.Add(cursor.Value))
                    throw new ArgumentException("Component hierarchy cycle detected.");
                depth++;
                if (depth > 5)
                    throw new ArgumentException("Component hierarchy depth cannot exceed 5 levels.");
                cursor = allComps.TryGetValue(cursor.Value, out var anc) ? anc.ParentComponentId : null;
            }
        }

        public async Task<EquipmentComponentDto> CreateComponentAsync(int equipmentId, CreateComponentRequest req, string userId)
        {
            if (string.IsNullOrWhiteSpace(req.Name))
                throw new ArgumentException("Component name is required.");

            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);
            var equip = await GetOwnedEquipmentOrThrowAsync(context, equipmentId, tenantId);

            await ValidateParentComponentAsync(context, equipmentId, tenantId, null, req.ParentComponentId);

            var posCode = string.IsNullOrWhiteSpace(req.PositionCode) ? null : req.PositionCode.Trim().ToUpperInvariant();
            if (posCode != null)
            {
                var dupPos = await context.EquipmentComponents.AnyAsync(c => c.EquipmentId == equipmentId && c.PositionCode == posCode);
                if (dupPos)
                    throw new ConflictDomainException($"Position code '{posCode}' already exists on this equipment.");
            }

            var nowUtc = DateTime.UtcNow;
            ComponentUnit? unit = null;
            if (req.InitialUnit != null &&
                (!string.IsNullOrWhiteSpace(req.InitialUnit.SerialNumber) ||
                 !string.IsNullOrWhiteSpace(req.InitialUnit.PartNumber) ||
                 !string.IsNullOrWhiteSpace(req.InitialUnit.Manufacturer) ||
                 !string.IsNullOrWhiteSpace(req.InitialUnit.Model)))
            {
                unit = new ComponentUnit
                {
                    TenantId = equip.TenantId,
                    PartNumber = req.InitialUnit.PartNumber?.Trim(),
                    SerialNumber = req.InitialUnit.SerialNumber?.Trim(),
                    Manufacturer = req.InitialUnit.Manufacturer?.Trim(),
                    Model = req.InitialUnit.Model?.Trim(),
                    Condition = ComponentUnitCondition.InService,
                    HoursAtLastInstall = Math.Max(0m, req.InitialUnit.HoursAtLastInstall),
                    RebuildCount = Math.Max(0, req.InitialUnit.RebuildCount),
                    Notes = req.InitialUnit.Notes?.Trim(),
                    CreatedAt = nowUtc,
                    CreatedBy = userId
                };
                context.ComponentUnits.Add(unit);
                await context.SaveChangesAsync();
            }

            var comp = new EquipmentComponent
            {
                TenantId = equip.TenantId,
                EquipmentId = equipmentId,
                ParentComponentId = req.ParentComponentId,
                SystemType = req.SystemType,
                PositionCode = posCode,
                Name = req.Name.Trim(),
                ExpectedLifeHours = req.ExpectedLifeHours > 0 ? req.ExpectedLifeHours : null,
                CurrentUnitId = unit?.Id,
                InstalledDate = req.InstalledDate?.ToUniversalTime() ?? nowUtc,
                InstalledAtEquipmentHours = req.InstalledAtEquipmentHours ?? equip.CurrentOperatingHours,
                Status = req.Status,
                Notes = req.Notes?.Trim(),
                CreatedAt = nowUtc,
                CreatedBy = userId
            };
            context.EquipmentComponents.Add(comp);
            await context.SaveChangesAsync();

            if (unit != null)
            {
                context.ComponentHistoryRecords.Add(new ComponentHistoryRecord
                {
                    TenantId = equip.TenantId,
                    EquipmentId = equipmentId,
                    EquipmentComponentId = comp.Id,
                    ComponentUnitId = unit.Id,
                    EventType = ComponentEventType.Installed,
                    EventDate = comp.InstalledDate ?? nowUtc,
                    EquipmentHoursAtEvent = comp.InstalledAtEquipmentHours,
                    UnitHoursAtEvent = unit.HoursAtLastInstall,
                    Cost = 0m,
                    PerformedBy = "Initial Registration",
                    Summary = $"Installed unit {(unit.SerialNumber ?? unit.PartNumber ?? $"#{unit.Id}")} into {comp.Name}",
                    CreatedAt = nowUtc,
                    CreatedBy = userId
                });
                await context.SaveChangesAsync();
            }

            var list = await GetComponentsInternalAsync(context, equip);
            return list.First(c => c.Id == comp.Id);
        }

        public async Task<EquipmentComponentDto> UpdateComponentAsync(int equipmentId, int componentId, UpdateComponentRequest req, string userId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);
            var equip = await GetOwnedEquipmentOrThrowAsync(context, equipmentId, tenantId);

            var comp = await context.EquipmentComponents
                .FirstOrDefaultAsync(c => c.Id == componentId && c.EquipmentId == equipmentId);
            if (comp == null || !IsTenantAuthorized(comp.TenantId, tenantId))
                throw new KeyNotFoundException($"Component #{componentId} not found on equipment #{equipmentId}.");

            await ValidateParentComponentAsync(context, equipmentId, tenantId, componentId, req.ParentComponentId);

            var posCode = string.IsNullOrWhiteSpace(req.PositionCode) ? null : req.PositionCode.Trim().ToUpperInvariant();
            if (posCode != null && posCode != comp.PositionCode)
            {
                var dupPos = await context.EquipmentComponents.AnyAsync(c => c.EquipmentId == equipmentId && c.PositionCode == posCode && c.Id != componentId);
                if (dupPos)
                    throw new ConflictDomainException($"Position code '{posCode}' already exists on this equipment.");
            }

            comp.ParentComponentId = req.ParentComponentId;
            comp.SystemType = req.SystemType;
            comp.PositionCode = posCode;
            comp.Name = string.IsNullOrWhiteSpace(req.Name) ? comp.Name : req.Name.Trim();
            comp.ExpectedLifeHours = req.ExpectedLifeHours > 0 ? req.ExpectedLifeHours : null;
            comp.Status = req.Status;
            comp.Notes = req.Notes?.Trim();
            comp.UpdatedAt = DateTime.UtcNow;
            comp.UpdatedBy = userId;

            await context.SaveChangesAsync();

            var list = await GetComponentsInternalAsync(context, equip);
            return list.First(c => c.Id == comp.Id);
        }

        public async Task<List<EquipmentComponentDto>> SeedStandardComponentsAsync(int equipmentId, string userId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);
            var equip = await GetOwnedEquipmentOrThrowAsync(context, equipmentId, tenantId);

            var existingCodes = await context.EquipmentComponents
                .Where(c => c.EquipmentId == equipmentId && c.PositionCode != null)
                .Select(c => c.PositionCode!)
                .ToListAsync();
            var existingSet = new HashSet<string>(existingCodes, StringComparer.OrdinalIgnoreCase);

            var template = new (string Code, string Name, ComponentSystemType Sys, decimal ExpectedLife)[]
            {
                ("ENG-01", "Diesel Engine Assembly", ComponentSystemType.Engine, 12000m),
                ("TRN-01", "Transmission & Torque Converter", ComponentSystemType.Transmission, 10000m),
                ("HYD-01", "Main Hydraulic Pump & Circuit", ComponentSystemType.HydraulicSystem, 8000m),
                ("ELC-01", "Electrical & Alternator System", ComponentSystemType.ElectricalSystem, 6000m),
                ("BRK-01", "Service & Parking Brake System", ComponentSystemType.BrakingSystem, 5000m),
                ("STR-01", "Steering Hydraulics & Cylinders", ComponentSystemType.SteeringSystem, 8000m),
                ("SUS-01", "Suspension & Axle Mounts", ComponentSystemType.Suspension, 10000m),
                ("DIF-01", "Front / Rear Differential", ComponentSystemType.Differential, 12000m),
                ("FD-L",   "Left Final Drive", ComponentSystemType.FinalDrive, 10000m),
                ("FD-R",   "Right Final Drive", ComponentSystemType.FinalDrive, 10000m),
                ("COL-01", "Radiator & Cooling Package", ComponentSystemType.CoolingSystem, 6000m),
            };

            var nowUtc = DateTime.UtcNow;
            foreach (var item in template)
            {
                if (existingSet.Contains(item.Code)) continue;
                context.EquipmentComponents.Add(new EquipmentComponent
                {
                    TenantId = equip.TenantId,
                    EquipmentId = equipmentId,
                    PositionCode = item.Code,
                    Name = item.Name,
                    SystemType = item.Sys,
                    ExpectedLifeHours = item.ExpectedLife,
                    InstalledDate = nowUtc,
                    InstalledAtEquipmentHours = equip.CurrentOperatingHours,
                    Status = ComponentPositionStatus.Active,
                    CreatedAt = nowUtc,
                    CreatedBy = userId
                });
            }

            await context.SaveChangesAsync();
            return await GetComponentsInternalAsync(context, equip);
        }

        public async Task<ComponentHistoryRecordDto> ReplaceComponentUnitAsync(
            int equipmentId, int componentId, ReplaceComponentUnitRequest req, string userId)
        {
            if (string.IsNullOrWhiteSpace(req.Summary))
                throw new ArgumentException("Replacement summary is required.");

            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);
            var equip = await GetOwnedEquipmentOrThrowAsync(context, equipmentId, tenantId);

            await using var tx = await context.Database.BeginTransactionAsync();

            var comp = await context.EquipmentComponents
                .Include(c => c.CurrentUnit)
                .FirstOrDefaultAsync(c => c.Id == componentId && c.EquipmentId == equipmentId);

            if (comp == null || !IsTenantAuthorized(comp.TenantId, tenantId))
                throw new KeyNotFoundException($"Component position #{componentId} not found on equipment #{equipmentId}.");

            if (req.JobCardId.HasValue)
            {
                var jc = await context.JobCards.AsNoTracking().FirstOrDefaultAsync(j => j.Id == req.JobCardId.Value);
                if (jc == null || !IsTenantAuthorized(jc.TenantId, tenantId) || jc.EquipmentId != equipmentId)
                    throw new ArgumentException("Linked Job Card does not belong to this equipment.");
            }

            var nowUtc = DateTime.UtcNow;
            var eventDate = req.EventDate?.ToUniversalTime() ?? nowUtc;
            var equipHours = req.EquipmentHoursAtEvent ?? equip.CurrentOperatingHours;

            // 1. Retire / remove existing physical unit (if any)
            ComponentUnit? removedUnit = comp.CurrentUnit;
            decimal removedUnitHoursAtEvent = 0m;
            if (removedUnit != null)
            {
                var deltaSinceInstall = Math.Max(0m, equipHours - comp.InstalledAtEquipmentHours);
                removedUnitHoursAtEvent = Math.Round(removedUnit.HoursAtLastInstall + deltaSinceInstall, 2);
                removedUnit.HoursAtLastInstall = removedUnitHoursAtEvent;
                removedUnit.Condition = req.RemovedUnitCondition is ComponentUnitCondition.RemovedForRebuild
                    or ComponentUnitCondition.CoreReturn or ComponentUnitCondition.Scrapped
                    ? req.RemovedUnitCondition
                    : ComponentUnitCondition.RemovedForRebuild;
                removedUnit.UpdatedAt = nowUtc;
                removedUnit.UpdatedBy = userId;
            }

            // 2. Resolve or create replacement physical unit (Amendment 5: strictly prevent dual active installation!)
            ComponentUnit? newUnit = null;
            if (req.ExistingUnitId.HasValue)
            {
                newUnit = await context.ComponentUnits.FirstOrDefaultAsync(u => u.Id == req.ExistingUnitId.Value);
                if (newUnit == null || !IsTenantAuthorized(newUnit.TenantId, tenantId))
                    throw new KeyNotFoundException($"Physical component unit #{req.ExistingUnitId.Value} not found.");

                var alreadyInstalledAt = await context.EquipmentComponents
                    .Include(c => c.Equipment)
                    .AsNoTracking()
                    .FirstOrDefaultAsync(c => c.CurrentUnitId == newUnit.Id && c.Id != comp.Id);
                if (alreadyInstalledAt != null)
                {
                    throw new ConflictDomainException(
                        $"Physical unit #{newUnit.Id} ({newUnit.SerialNumber ?? newUnit.PartNumber}) is already actively installed on '{alreadyInstalledAt.Equipment?.Name}' ({alreadyInstalledAt.Name}). Remove it there first.");
                }

                newUnit.Condition = ComponentUnitCondition.InService;
                newUnit.UpdatedAt = nowUtc;
                newUnit.UpdatedBy = userId;
            }
            else if (req.NewUnit != null)
            {
                newUnit = new ComponentUnit
                {
                    TenantId = equip.TenantId,
                    PartNumber = req.NewUnit.PartNumber?.Trim(),
                    SerialNumber = req.NewUnit.SerialNumber?.Trim(),
                    Manufacturer = req.NewUnit.Manufacturer?.Trim(),
                    Model = req.NewUnit.Model?.Trim(),
                    Condition = ComponentUnitCondition.InService,
                    HoursAtLastInstall = Math.Max(0m, req.NewUnit.HoursAtLastInstall),
                    RebuildCount = Math.Max(0, req.NewUnit.RebuildCount),
                    Notes = req.NewUnit.Notes?.Trim(),
                    CreatedAt = nowUtc,
                    CreatedBy = userId
                };
                context.ComponentUnits.Add(newUnit);
                await context.SaveChangesAsync();
            }

            // 3. Update functional slot
            comp.CurrentUnitId = newUnit?.Id;
            comp.InstalledDate = eventDate;
            comp.InstalledAtEquipmentHours = equipHours;
            comp.Status = newUnit != null ? ComponentPositionStatus.Active : ComponentPositionStatus.Empty;
            comp.UpdatedAt = nowUtc;
            comp.UpdatedBy = userId;

            // 4. Write immutable replacement lineage record
            var record = new ComponentHistoryRecord
            {
                TenantId = equip.TenantId,
                EquipmentId = equipmentId,
                EquipmentComponentId = comp.Id,
                ComponentUnitId = removedUnit?.Id,
                ReplacedByComponentUnitId = newUnit?.Id,
                EventType = newUnit != null ? ComponentEventType.Replaced : ComponentEventType.Removed,
                EventDate = eventDate,
                EquipmentHoursAtEvent = equipHours,
                UnitHoursAtEvent = removedUnitHoursAtEvent,
                Cost = Math.Max(0m, req.Cost),
                JobCardId = req.JobCardId,
                PerformedBy = req.PerformedBy?.Trim(),
                Summary = req.Summary.Trim(),
                Findings = req.Findings?.Trim(),
                CreatedAt = nowUtc,
                CreatedBy = userId
            };
            context.ComponentHistoryRecords.Add(record);

            await context.SaveChangesAsync();
            await tx.CommitAsync();

            return new ComponentHistoryRecordDto
            {
                Id = record.Id,
                EquipmentComponentId = comp.Id,
                ComponentName = comp.Name,
                PositionCode = comp.PositionCode,
                EquipmentId = equipmentId,
                ComponentUnitId = removedUnit?.Id,
                UnitSerialNumber = removedUnit?.SerialNumber,
                ReplacedByComponentUnitId = newUnit?.Id,
                ReplacedByUnitSerialNumber = newUnit?.SerialNumber,
                EventType = record.EventType,
                EventDate = record.EventDate,
                EquipmentHoursAtEvent = record.EquipmentHoursAtEvent,
                UnitHoursAtEvent = record.UnitHoursAtEvent,
                Cost = record.Cost,
                JobCardId = record.JobCardId,
                PerformedBy = record.PerformedBy,
                Summary = record.Summary,
                Findings = record.Findings
            };
        }

        public async Task<ComponentHistoryRecordDto> LogComponentHistoryAsync(
            int equipmentId, int componentId, LogComponentHistoryRequest req, string userId)
        {
            if (string.IsNullOrWhiteSpace(req.Summary))
                throw new ArgumentException("Event summary is required.");

            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);
            var equip = await GetOwnedEquipmentOrThrowAsync(context, equipmentId, tenantId);

            var comp = await context.EquipmentComponents
                .Include(c => c.CurrentUnit)
                .FirstOrDefaultAsync(c => c.Id == componentId && c.EquipmentId == equipmentId);

            if (comp == null || !IsTenantAuthorized(comp.TenantId, tenantId))
                throw new KeyNotFoundException($"Component #{componentId} not found on equipment #{equipmentId}.");

            if (req.JobCardId.HasValue)
            {
                var jc = await context.JobCards.AsNoTracking().FirstOrDefaultAsync(j => j.Id == req.JobCardId.Value);
                if (jc == null || !IsTenantAuthorized(jc.TenantId, tenantId) || jc.EquipmentId != equipmentId)
                    throw new ArgumentException("Linked Job Card does not belong to this equipment.");
            }

            var nowUtc = DateTime.UtcNow;
            var eventDate = req.EventDate?.ToUniversalTime() ?? nowUtc;
            var equipHours = req.EquipmentHoursAtEvent ?? equip.CurrentOperatingHours;
            var unitHours = comp.CurrentUnit != null
                ? Math.Round(comp.CurrentUnit.HoursAtLastInstall + Math.Max(0m, equipHours - comp.InstalledAtEquipmentHours), 2)
                : Math.Max(0m, equipHours - comp.InstalledAtEquipmentHours);

            if (req.NewPositionStatus.HasValue)
            {
                comp.Status = req.NewPositionStatus.Value;
                comp.UpdatedAt = nowUtc;
                comp.UpdatedBy = userId;
            }

            if ((req.IncrementRebuildCount || req.EventType == ComponentEventType.Overhauled) && comp.CurrentUnit != null)
            {
                comp.CurrentUnit.RebuildCount += 1;
                comp.CurrentUnit.UpdatedAt = nowUtc;
                comp.CurrentUnit.UpdatedBy = userId;
            }

            var record = new ComponentHistoryRecord
            {
                TenantId = equip.TenantId,
                EquipmentId = equipmentId,
                EquipmentComponentId = comp.Id,
                ComponentUnitId = comp.CurrentUnitId,
                EventType = req.EventType,
                EventDate = eventDate,
                EquipmentHoursAtEvent = equipHours,
                UnitHoursAtEvent = unitHours,
                Cost = Math.Max(0m, req.Cost),
                JobCardId = req.JobCardId,
                PerformedBy = req.PerformedBy?.Trim(),
                Summary = req.Summary.Trim(),
                Findings = req.Findings?.Trim(),
                CreatedAt = nowUtc,
                CreatedBy = userId
            };
            context.ComponentHistoryRecords.Add(record);
            await context.SaveChangesAsync();

            return new ComponentHistoryRecordDto
            {
                Id = record.Id,
                EquipmentComponentId = comp.Id,
                ComponentName = comp.Name,
                PositionCode = comp.PositionCode,
                EquipmentId = equipmentId,
                ComponentUnitId = record.ComponentUnitId,
                UnitSerialNumber = comp.CurrentUnit?.SerialNumber,
                EventType = record.EventType,
                EventDate = record.EventDate,
                EquipmentHoursAtEvent = record.EquipmentHoursAtEvent,
                UnitHoursAtEvent = record.UnitHoursAtEvent,
                Cost = record.Cost,
                JobCardId = record.JobCardId,
                PerformedBy = record.PerformedBy,
                Summary = record.Summary,
                Findings = record.Findings
            };
        }

        public async Task<List<ComponentHistoryRecordDto>> GetComponentHistoryAsync(int equipmentId, int componentId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = _tenantService.TenantId;
            await GetOwnedEquipmentOrThrowAsync(context, equipmentId, tenantId, asNoTracking: true);

            return await context.ComponentHistoryRecords
                .Include(h => h.EquipmentComponent)
                .Include(h => h.ComponentUnit)
                .Include(h => h.ReplacedByComponentUnit)
                .Include(h => h.JobCard)
                .AsNoTracking()
                .Where(h => h.EquipmentId == equipmentId && h.EquipmentComponentId == componentId)
                .OrderByDescending(h => h.EventDate)
                .ThenByDescending(h => h.Id)
                .Select(h => new ComponentHistoryRecordDto
                {
                    Id = h.Id,
                    EquipmentComponentId = h.EquipmentComponentId,
                    ComponentName = h.EquipmentComponent != null ? h.EquipmentComponent.Name : "",
                    PositionCode = h.EquipmentComponent != null ? h.EquipmentComponent.PositionCode : null,
                    EquipmentId = h.EquipmentId,
                    ComponentUnitId = h.ComponentUnitId,
                    UnitSerialNumber = h.ComponentUnit != null ? h.ComponentUnit.SerialNumber : null,
                    ReplacedByComponentUnitId = h.ReplacedByComponentUnitId,
                    ReplacedByUnitSerialNumber = h.ReplacedByComponentUnit != null ? h.ReplacedByComponentUnit.SerialNumber : null,
                    EventType = h.EventType,
                    EventDate = h.EventDate,
                    EquipmentHoursAtEvent = h.EquipmentHoursAtEvent,
                    UnitHoursAtEvent = h.UnitHoursAtEvent,
                    Cost = h.Cost,
                    JobCardId = h.JobCardId,
                    JobNumber = h.JobCard != null ? h.JobCard.JobNumber : null,
                    PerformedBy = h.PerformedBy,
                    Summary = h.Summary,
                    Findings = h.Findings
                })
                .ToListAsync();
        }

        public async Task<List<ComponentHistoryRecordDto>> GetUnitHistoryAsync(int unitId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = _tenantService.TenantId;
            var unit = await context.ComponentUnits.AsNoTracking().FirstOrDefaultAsync(u => u.Id == unitId);
            if (unit == null || !IsTenantAuthorized(unit.TenantId, tenantId))
                throw new KeyNotFoundException($"Component unit #{unitId} not found.");

            return await context.ComponentHistoryRecords
                .Include(h => h.EquipmentComponent)
                .Include(h => h.ComponentUnit)
                .Include(h => h.ReplacedByComponentUnit)
                .Include(h => h.JobCard)
                .AsNoTracking()
                .Where(h => h.ComponentUnitId == unitId || h.ReplacedByComponentUnitId == unitId)
                .OrderByDescending(h => h.EventDate)
                .ThenByDescending(h => h.Id)
                .Select(h => new ComponentHistoryRecordDto
                {
                    Id = h.Id,
                    EquipmentComponentId = h.EquipmentComponentId,
                    ComponentName = h.EquipmentComponent != null ? h.EquipmentComponent.Name : "",
                    PositionCode = h.EquipmentComponent != null ? h.EquipmentComponent.PositionCode : null,
                    EquipmentId = h.EquipmentId,
                    ComponentUnitId = h.ComponentUnitId,
                    UnitSerialNumber = h.ComponentUnit != null ? h.ComponentUnit.SerialNumber : null,
                    ReplacedByComponentUnitId = h.ReplacedByComponentUnitId,
                    ReplacedByUnitSerialNumber = h.ReplacedByComponentUnit != null ? h.ReplacedByComponentUnit.SerialNumber : null,
                    EventType = h.EventType,
                    EventDate = h.EventDate,
                    EquipmentHoursAtEvent = h.EquipmentHoursAtEvent,
                    UnitHoursAtEvent = h.UnitHoursAtEvent,
                    Cost = h.Cost,
                    JobCardId = h.JobCardId,
                    JobNumber = h.JobCard != null ? h.JobCard.JobNumber : null,
                    PerformedBy = h.PerformedBy,
                    Summary = h.Summary,
                    Findings = h.Findings
                })
                .ToListAsync();
        }

        // ═══════════════════════════════════════════════════════════════════════
        // 6. PREVENTIVE MAINTENANCE ENGINE (Amendments 4, 8 + Timezone + FOR UPDATE)
        // ═══════════════════════════════════════════════════════════════════════

        public async Task<List<MaintenancePlanDto>> GetMaintenancePlansAsync(int equipmentId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = _tenantService.TenantId;
            var equip = await GetOwnedEquipmentOrThrowAsync(context, equipmentId, tenantId, asNoTracking: true);
            var (tz, _) = await _tzResolver.GetTenantTimeZoneAsync(equip.TenantId ?? tenantId);
            var todayLocal = _tzResolver.ToLocalDate(DateTime.UtcNow, tz);
            return await GetMaintenancePlansInternalAsync(context, equip, tz, todayLocal);
        }

        private async Task<List<MaintenancePlanDto>> GetMaintenancePlansInternalAsync(
            ApplicationDbContext context, Equipment equip, TimeZoneInfo tz, DateOnly todayLocal)
        {
            var plans = await context.MaintenancePlans
                .Include(p => p.EquipmentComponent)
                .Include(p => p.DefaultJobType)
                .Include(p => p.ActiveJobCard)
                .Include(p => p.LastCompletedJobCard)
                .AsNoTracking()
                .Where(p => p.EquipmentId == equip.Id)
                .OrderByDescending(p => p.IsActive)
                .ThenBy(p => p.Name)
                .ToListAsync();

            return plans.Select(p => MapMaintenancePlan(p, equip.CurrentOperatingHours, tz, todayLocal)).ToList();
        }

        private MaintenancePlanDto MapMaintenancePlan(MaintenancePlan p, decimal currentHours, TimeZoneInfo tz, DateOnly todayLocal)
        {
            var (status, remHours, remDays, summary) = EvaluatePlanStatus(p, currentHours, tz, todayLocal);

            List<ChecklistTemplateItemDto> checklist = new();
            if (!string.IsNullOrWhiteSpace(p.ChecklistTemplateJson))
            {
                try
                {
                    checklist = JsonSerializer.Deserialize<List<ChecklistTemplateItemDto>>(p.ChecklistTemplateJson, JsonOpts) ?? new();
                }
                catch { }
            }

            return new MaintenancePlanDto
            {
                Id = p.Id,
                EquipmentId = p.EquipmentId,
                EquipmentComponentId = p.EquipmentComponentId,
                ComponentName = p.EquipmentComponent?.Name,
                Name = p.Name,
                Description = p.Description,
                TriggerType = p.TriggerType,
                IntervalHours = p.IntervalHours,
                IntervalDays = p.IntervalDays,
                WarningThresholdHours = p.WarningThresholdHours,
                WarningThresholdDays = p.WarningThresholdDays,
                CycleNumber = p.CycleNumber,
                LastServicedHours = p.LastServicedHours,
                LastServiceHoursBasis = p.LastServiceHoursBasis,
                LastServicedDate = p.LastServicedDate,
                NextDueHours = p.NextDueHours,
                NextDueDate = p.NextDueDate,
                DefaultJobTypeId = p.DefaultJobTypeId,
                DefaultJobTypeName = p.DefaultJobType?.Name,
                DefaultPriority = p.DefaultPriority,
                EstimatedLaborHours = p.EstimatedLaborHours,
                ChecklistItems = checklist,
                ActiveJobCardId = p.ActiveJobCardId,
                ActiveJobNumber = p.ActiveJobCard?.JobNumber,
                ActiveJobStatus = p.ActiveJobCard?.Status,
                LastCompletedJobCardId = p.LastCompletedJobCardId,
                LastCompletedJobNumber = p.LastCompletedJobCard?.JobNumber,
                IsActive = p.IsActive,
                ComputedStatus = status,
                RemainingHours = remHours,
                RemainingDays = remDays,
                DueSummary = summary
            };
        }

        private (string Status, decimal? RemainingHours, int? RemainingDays, string Summary) EvaluatePlanStatus(
            MaintenancePlan p, decimal currentHours, TimeZoneInfo tz, DateOnly todayLocal)
        {
            if (!p.IsActive)
                return ("Paused", null, null, "Plan paused");

            if (p.ActiveJobCardId.HasValue && p.ActiveJobCard != null &&
                p.ActiveJobCard.Status != JobStatus.Completed && p.ActiveJobCard.Status != JobStatus.Cancelled)
            {
                decimal? rh = p.NextDueHours.HasValue ? Math.Round(p.NextDueHours.Value - currentHours, 1) : null;
                int? rd = p.NextDueDate.HasValue ? _tzResolver.ToLocalDate(p.NextDueDate.Value, tz).DayNumber - todayLocal.DayNumber : null;
                return ("ActiveJobOpen", rh, rd, $"Active Work Order #{p.ActiveJobCard.JobNumber}");
            }

            decimal? remHours = null;
            int? remDays = null;
            int hoursSeverity = 0; // 0=OnTrack, 1=DueSoon, 2=DueToday, 3=Overdue
            int daysSeverity = 0;

            if ((p.TriggerType == MaintenanceTriggerType.OperatingHours || p.TriggerType == MaintenanceTriggerType.DualWhicheverFirst)
                && p.NextDueHours.HasValue)
            {
                remHours = Math.Round(p.NextDueHours.Value - currentHours, 1);
                if (remHours <= 0m) hoursSeverity = 3;
                else if (remHours <= p.WarningThresholdHours) hoursSeverity = 1;
            }

            if ((p.TriggerType == MaintenanceTriggerType.CalendarDays || p.TriggerType == MaintenanceTriggerType.DualWhicheverFirst)
                && p.NextDueDate.HasValue)
            {
                var dueLocal = _tzResolver.ToLocalDate(p.NextDueDate.Value, tz);
                remDays = dueLocal.DayNumber - todayLocal.DayNumber;
                if (remDays < 0) daysSeverity = 3;
                else if (remDays == 0) daysSeverity = 2;
                else if (remDays <= p.WarningThresholdDays) daysSeverity = 1;
            }

            int worst = Math.Max(hoursSeverity, daysSeverity);
            string status = worst switch
            {
                3 => "Overdue",
                2 => "DueToday",
                1 => "DueSoon",
                _ => "OnTrack"
            };

            var parts = new List<string>();
            if (remHours.HasValue)
            {
                parts.Add(remHours.Value <= 0
                    ? $"Overdue by {Math.Abs(remHours.Value):0.#} h"
                    : $"Due in {remHours.Value:0.#} h");
            }
            if (remDays.HasValue)
            {
                parts.Add(remDays.Value < 0
                    ? $"Overdue by {Math.Abs(remDays.Value)} d"
                    : remDays.Value == 0 ? "Due today"
                    : $"Due in {remDays.Value} d");
            }

            return (status, remHours, remDays, parts.Any() ? string.Join(" · ", parts) : "Scheduled");
        }

        private async Task ValidatePlanInputsAsync(ApplicationDbContext context, int equipmentId, int? tenantId, UpsertMaintenancePlanRequest req)
        {
            if (string.IsNullOrWhiteSpace(req.Name))
                throw new ArgumentException("Maintenance plan name is required.");

            if ((req.TriggerType == MaintenanceTriggerType.OperatingHours || req.TriggerType == MaintenanceTriggerType.DualWhicheverFirst)
                && (!req.IntervalHours.HasValue || req.IntervalHours.Value <= 0m))
                throw new ArgumentException("IntervalHours (> 0) is required for Operating Hours or Dual plans.");

            if ((req.TriggerType == MaintenanceTriggerType.CalendarDays || req.TriggerType == MaintenanceTriggerType.DualWhicheverFirst)
                && (!req.IntervalDays.HasValue || req.IntervalDays.Value <= 0))
                throw new ArgumentException("IntervalDays (> 0) is required for Calendar Days or Dual plans.");

            if (req.EquipmentComponentId.HasValue)
            {
                var comp = await context.EquipmentComponents.AsNoTracking()
                    .FirstOrDefaultAsync(c => c.Id == req.EquipmentComponentId.Value);
                if (comp == null || !IsTenantAuthorized(comp.TenantId, tenantId) || comp.EquipmentId != equipmentId)
                    throw new ArgumentException("Selected component does not belong to this equipment.");
            }

            if (req.DefaultJobTypeId.HasValue)
            {
                var jt = await context.JobTypes.AsNoTracking().FirstOrDefaultAsync(j => j.Id == req.DefaultJobTypeId.Value);
                if (jt == null || (jt.TenantId != null && !IsTenantAuthorized(jt.TenantId, tenantId)))
                    throw new ArgumentException("Selected default Job Type is not valid for this tenant.");
            }
        }

        public async Task<MaintenancePlanDto> CreateMaintenancePlanAsync(int equipmentId, UpsertMaintenancePlanRequest req, string userId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);
            var equip = await GetOwnedEquipmentOrThrowAsync(context, equipmentId, tenantId);
            await ValidatePlanInputsAsync(context, equipmentId, tenantId, req);

            var nowUtc = DateTime.UtcNow;
            decimal? lastHrs = req.LastServicedHours ?? (req.TriggerType != MaintenanceTriggerType.CalendarDays ? equip.CurrentOperatingHours : null);
            DateTime? lastDate = req.LastServicedDate?.ToUniversalTime() ?? (req.TriggerType != MaintenanceTriggerType.OperatingHours ? nowUtc : null);

            decimal? nextHrs = null;
            if (req.TriggerType is MaintenanceTriggerType.OperatingHours or MaintenanceTriggerType.DualWhicheverFirst)
                nextHrs = req.NextDueHours ?? ((lastHrs ?? equip.CurrentOperatingHours) + req.IntervalHours!.Value);

            DateTime? nextDate = null;
            if (req.TriggerType is MaintenanceTriggerType.CalendarDays or MaintenanceTriggerType.DualWhicheverFirst)
                nextDate = req.NextDueDate?.ToUniversalTime() ?? (lastDate ?? nowUtc).AddDays(req.IntervalDays!.Value);

            var cleanedChecklist = (req.ChecklistItems ?? new())
                .Where(c => !string.IsNullOrWhiteSpace(c.Name))
                .Select(c => new ChecklistTemplateItemDto
                {
                    Name = c.Name.Trim(),
                    Instructions = c.Instructions?.Trim(),
                    EstimatedMinutes = c.EstimatedMinutes > 0 ? c.EstimatedMinutes : 30
                }).ToList();

            var effSettings = await _settingsService.GetEffectiveTenantSettingsAsync(equip.TenantId);
            decimal defaultWarnHours = TenantSettingsDefaults.GetDecimal(effSettings, "Maint.DefaultWarningHours");
            int defaultWarnDays = TenantSettingsDefaults.GetInt(effSettings, "Maint.DefaultWarningDays");

            var plan = new MaintenancePlan
            {
                TenantId = equip.TenantId,
                EquipmentId = equipmentId,
                EquipmentComponentId = req.EquipmentComponentId,
                Name = req.Name.Trim(),
                Description = req.Description?.Trim(),
                TriggerType = req.TriggerType,
                IntervalHours = req.TriggerType == MaintenanceTriggerType.CalendarDays ? null : req.IntervalHours,
                IntervalDays = req.TriggerType == MaintenanceTriggerType.OperatingHours ? null : req.IntervalDays,
                WarningThresholdHours = req.WarningThresholdHours > 0m ? req.WarningThresholdHours : defaultWarnHours,
                WarningThresholdDays = req.WarningThresholdDays > 0 ? req.WarningThresholdDays : defaultWarnDays,
                CycleNumber = 1,
                LastServicedHours = lastHrs,
                LastServiceHoursBasis = PmBaselineBasis.VerifiedMeterReading,
                LastServicedDate = lastDate,
                NextDueHours = nextHrs,
                NextDueDate = nextDate,
                DefaultJobTypeId = req.DefaultJobTypeId,
                DefaultPriority = req.DefaultPriority,
                EstimatedLaborHours = req.EstimatedLaborHours > 0 ? req.EstimatedLaborHours : 4m,
                ChecklistTemplateJson = cleanedChecklist.Any() ? JsonSerializer.Serialize(cleanedChecklist, JsonOpts) : null,
                IsActive = req.IsActive,
                CreatedAt = nowUtc,
                CreatedBy = userId
            };

            context.MaintenancePlans.Add(plan);
            await context.SaveChangesAsync();

            var (tz, _) = await _tzResolver.GetTenantTimeZoneAsync(equip.TenantId ?? tenantId);
            var todayLocal = _tzResolver.ToLocalDate(nowUtc, tz);
            var list = await GetMaintenancePlansInternalAsync(context, equip, tz, todayLocal);
            return list.First(p => p.Id == plan.Id);
        }

        public async Task<MaintenancePlanDto> UpdateMaintenancePlanAsync(int equipmentId, int planId, UpsertMaintenancePlanRequest req, string userId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);
            var equip = await GetOwnedEquipmentOrThrowAsync(context, equipmentId, tenantId);
            await ValidatePlanInputsAsync(context, equipmentId, tenantId, req);

            var plan = await context.MaintenancePlans.FirstOrDefaultAsync(p => p.Id == planId && p.EquipmentId == equipmentId);
            if (plan == null || !IsTenantAuthorized(plan.TenantId, tenantId))
                throw new KeyNotFoundException($"Maintenance plan #{planId} not found.");

            var nowUtc = DateTime.UtcNow;
            plan.Name = req.Name.Trim();
            plan.Description = req.Description?.Trim();
            plan.EquipmentComponentId = req.EquipmentComponentId;
            plan.TriggerType = req.TriggerType;
            plan.IntervalHours = req.TriggerType == MaintenanceTriggerType.CalendarDays ? null : req.IntervalHours;
            plan.IntervalDays = req.TriggerType == MaintenanceTriggerType.OperatingHours ? null : req.IntervalDays;
            plan.WarningThresholdHours = Math.Max(0m, req.WarningThresholdHours);
            plan.WarningThresholdDays = Math.Max(0, req.WarningThresholdDays);
            plan.DefaultJobTypeId = req.DefaultJobTypeId;
            plan.DefaultPriority = req.DefaultPriority;
            plan.EstimatedLaborHours = req.EstimatedLaborHours > 0 ? req.EstimatedLaborHours : 4m;
            plan.IsActive = req.IsActive;

            if (req.NextDueHours.HasValue) plan.NextDueHours = req.NextDueHours;
            else if (plan.TriggerType != MaintenanceTriggerType.CalendarDays && plan.IntervalHours.HasValue)
                plan.NextDueHours = (plan.LastServicedHours ?? equip.CurrentOperatingHours) + plan.IntervalHours.Value;
            else if (plan.TriggerType == MaintenanceTriggerType.CalendarDays)
                plan.NextDueHours = null;

            if (req.NextDueDate.HasValue) plan.NextDueDate = req.NextDueDate.Value.ToUniversalTime();
            else if (plan.TriggerType != MaintenanceTriggerType.OperatingHours && plan.IntervalDays.HasValue)
                plan.NextDueDate = (plan.LastServicedDate ?? nowUtc).AddDays(plan.IntervalDays.Value);
            else if (plan.TriggerType == MaintenanceTriggerType.OperatingHours)
                plan.NextDueDate = null;

            if (req.ChecklistItems != null)
            {
                var cleaned = req.ChecklistItems
                    .Where(c => !string.IsNullOrWhiteSpace(c.Name))
                    .Select(c => new ChecklistTemplateItemDto
                    {
                        Name = c.Name.Trim(),
                        Instructions = c.Instructions?.Trim(),
                        EstimatedMinutes = c.EstimatedMinutes > 0 ? c.EstimatedMinutes : 30
                    }).ToList();
                plan.ChecklistTemplateJson = cleaned.Any() ? JsonSerializer.Serialize(cleaned, JsonOpts) : null;
            }

            plan.UpdatedAt = nowUtc;
            plan.UpdatedBy = userId;
            await context.SaveChangesAsync();

            var (tz, _) = await _tzResolver.GetTenantTimeZoneAsync(equip.TenantId ?? tenantId);
            var todayLocal = _tzResolver.ToLocalDate(nowUtc, tz);
            var list = await GetMaintenancePlansInternalAsync(context, equip, tz, todayLocal);
            return list.First(p => p.Id == plan.Id);
        }

        public async Task<MaintenancePlanDto> ToggleMaintenancePlanAsync(int equipmentId, int planId, bool isActive, string userId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);
            var equip = await GetOwnedEquipmentOrThrowAsync(context, equipmentId, tenantId);

            var plan = await context.MaintenancePlans.FirstOrDefaultAsync(p => p.Id == planId && p.EquipmentId == equipmentId);
            if (plan == null || !IsTenantAuthorized(plan.TenantId, tenantId))
                throw new KeyNotFoundException($"Maintenance plan #{planId} not found.");

            plan.IsActive = isActive;
            plan.UpdatedAt = DateTime.UtcNow;
            plan.UpdatedBy = userId;
            await context.SaveChangesAsync();

            var (tz, _) = await _tzResolver.GetTenantTimeZoneAsync(equip.TenantId ?? tenantId);
            var todayLocal = _tzResolver.ToLocalDate(DateTime.UtcNow, tz);
            var list = await GetMaintenancePlansInternalAsync(context, equip, tz, todayLocal);
            return list.First(p => p.Id == plan.Id);
        }

        public async Task DeleteMaintenancePlanAsync(int equipmentId, int planId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = _tenantService.TenantId;
            await GetOwnedEquipmentOrThrowAsync(context, equipmentId, tenantId, asNoTracking: true);

            var plan = await context.MaintenancePlans
                .Include(p => p.ActiveJobCard)
                .FirstOrDefaultAsync(p => p.Id == planId && p.EquipmentId == equipmentId);
            if (plan == null || !IsTenantAuthorized(plan.TenantId, tenantId))
                throw new KeyNotFoundException($"Maintenance plan #{planId} not found.");

            if (plan.ActiveJobCard != null && plan.ActiveJobCard.Status != JobStatus.Completed && plan.ActiveJobCard.Status != JobStatus.Cancelled)
                throw new ConflictDomainException($"Cannot delete plan while active Work Order #{plan.ActiveJobCard.JobNumber} is open.");

            context.MaintenancePlans.Remove(plan);
            await context.SaveChangesAsync();
        }

        public async Task<JobCard> GenerateMaintenanceJobCardAsync(int planId, string userId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);

            await using var tx = await context.Database.BeginTransactionAsync();

            // Row-level FOR UPDATE lock on MaintenancePlans to prevent concurrent duplicate PM work orders
            await context.Database.ExecuteSqlRawAsync("SELECT 1 FROM \"MaintenancePlans\" WHERE \"Id\" = {0} FOR UPDATE", planId);
            var plan = await context.MaintenancePlans.FirstOrDefaultAsync(p => p.Id == planId);

            if (plan == null || !IsTenantAuthorized(plan.TenantId, tenantId))
                throw new KeyNotFoundException($"Maintenance plan #{planId} not found.");

            var equip = await context.Equipment.FirstOrDefaultAsync(e => e.Id == plan.EquipmentId);
            if (equip == null || !IsTenantAuthorized(equip.TenantId, tenantId))
                throw new KeyNotFoundException($"Equipment #{plan.EquipmentId} not found.");

            if (equip.Status == EquipmentStatus.Decommissioned)
                throw new ConflictDomainException("Cannot generate maintenance work orders for a decommissioned asset.");

            if (!plan.IsActive)
                throw new ConflictDomainException("Cannot generate a job card from a paused maintenance plan. Activate the plan first.");

            // Check existing active PM Job Card
            if (plan.ActiveJobCardId.HasValue)
            {
                var existingJob = await context.JobCards.AsNoTracking()
                    .FirstOrDefaultAsync(j => j.Id == plan.ActiveJobCardId.Value);

                if (existingJob != null && existingJob.Status != JobStatus.Completed && existingJob.Status != JobStatus.Cancelled)
                {
                    throw new ConflictDomainException(
                        $"An active maintenance Job Card (#{existingJob.JobNumber}) is already open for this plan.",
                        new { activeJobCardId = existingJob.Id, activeJobNumber = existingJob.JobNumber });
                }

                // Cancelled or stale link — clear cleanly without advancing intervals
                plan.ActiveJobCardId = null;
            }

            // Deterministic PM Job Type resolution:
            // 1) plan.DefaultJobTypeId -> 2) Op.DefaultPmJobTypeId -> 3) tenant JobType with Category == PreventiveMaintenance (lowest Id)
            int? jobTypeId = await ResolveDeterministicPmJobTypeIdAsync(context, plan, equip.TenantId);
            if (!jobTypeId.HasValue)
            {
                throw new UnprocessableDomainException(
                    "No Preventive Maintenance Job Type is configured. Open Settings → Job Types and assign the 'Preventive Maintenance' category to a job type (or configure Default PM Job Type in Operations Settings).",
                    code: "MISSING_PM_JOB_TYPE");
            }

            // Allocate next sequential tenant JobNumber
            var tenantJobNumbers = await context.JobCards.AsNoTracking()
                .Where(j => j.TenantId == equip.TenantId)
                .Select(j => j.JobNumber)
                .ToListAsync();

            int maxNum = 1000;
            foreach (var numStr in tenantJobNumbers)
            {
                if (int.TryParse(numStr, out int parsed) && parsed > maxNum)
                    maxNum = parsed;
            }

            var nowUtc = DateTime.UtcNow;
            var fleetTag = !string.IsNullOrWhiteSpace(equip.FleetNumber) ? $" [{equip.FleetNumber}]" : "";
            var desc = $"[PM Cycle #{plan.CycleNumber}] {plan.Name} — {equip.Name}{fleetTag}";
            if (!string.IsNullOrWhiteSpace(plan.Description))
                desc += $"\n{plan.Description}";

            var jobCard = new JobCard
            {
                TenantId = equip.TenantId,
                JobNumber = (maxNum + 1).ToString(),
                Description = desc,
                EquipmentId = equip.Id,
                JobTypeId = jobTypeId.Value,
                CustomerId = equip.CustomerId,
                Status = JobStatus.Unscheduled,
                Priority = plan.DefaultPriority,
                EstimatedLaborHours = plan.EstimatedLaborHours,
                CreatedAt = nowUtc,
                CreatedBy = userId
            };

            context.JobCards.Add(jobCard);
            await context.SaveChangesAsync();

            // Seed JobTasks from ChecklistTemplateJson
            if (!string.IsNullOrWhiteSpace(plan.ChecklistTemplateJson))
            {
                try
                {
                    var items = JsonSerializer.Deserialize<List<ChecklistTemplateItemDto>>(plan.ChecklistTemplateJson, JsonOpts);
                    if (items != null && items.Any())
                    {
                        int seq = 1;
                        foreach (var item in items.Where(i => !string.IsNullOrWhiteSpace(i.Name)))
                        {
                            context.JobTasks.Add(new JobTask
                            {
                                TenantId = equip.TenantId,
                                JobCardId = jobCard.Id,
                                Name = item.Name.Trim(),
                                Instructions = item.Instructions?.Trim(),
                                Sequence = seq++,
                                EstimatedDurationMinutes = item.EstimatedMinutes > 0 ? item.EstimatedMinutes : 30,
                                IsCompleted = false,
                                CreatedAt = nowUtc,
                                CreatedBy = userId
                            });
                        }
                    }
                }
                catch { }
            }

            plan.ActiveJobCardId = jobCard.Id;
            plan.UpdatedAt = nowUtc;
            plan.UpdatedBy = userId;

            context.SystemAuditLogs.Add(new SystemAuditLog
            {
                TenantId = equip.TenantId,
                Module = "PreventiveMaintenance",
                Action = $"GeneratePmJob_{plan.Id}",
                ChangedBy = userId,
                OldValue = $"Cycle {plan.CycleNumber}",
                NewValue = $"Created JobCard #{jobCard.JobNumber} (Id={jobCard.Id})",
                Timestamp = nowUtc
            });

            await context.SaveChangesAsync();
            await tx.CommitAsync();

            return jobCard;
        }

        private async Task<int?> ResolveDeterministicPmJobTypeIdAsync(ApplicationDbContext context, MaintenancePlan plan, int? tenantId)
        {
            // Priority 1: Explicit plan default
            if (plan.DefaultJobTypeId.HasValue)
            {
                var explicitJt = await context.JobTypes.AsNoTracking()
                    .FirstOrDefaultAsync(j => j.Id == plan.DefaultJobTypeId.Value && (j.TenantId == tenantId || j.TenantId == null));
                if (explicitJt != null) return explicitJt.Id;
            }

            // Priority 2: Tenant Op.DefaultPmJobTypeId setting
            var defaultSetting = await _settingsService.GetSettingAsync("Op.DefaultPmJobTypeId");
            if (int.TryParse(defaultSetting, out var settingJtId) && settingJtId > 0)
            {
                var settingJt = await context.JobTypes.AsNoTracking()
                    .FirstOrDefaultAsync(j => j.Id == settingJtId && (j.TenantId == tenantId || j.TenantId == null));
                if (settingJt != null) return settingJt.Id;
            }

            // Priority 3: Deterministic tenant JobType with Category == PreventiveMaintenance (tenant-owned first, then global, ordered by Id)
            var pmJt = await context.JobTypes.AsNoTracking()
                .Where(j => j.Category == JobTypeCategory.PreventiveMaintenance && (j.TenantId == tenantId || j.TenantId == null))
                .OrderByDescending(j => j.TenantId.HasValue)
                .ThenBy(j => j.Id)
                .FirstOrDefaultAsync();

            return pmJt?.Id;
        }

        public async Task HandleJobStatusTransitionForPmAsync(
            ApplicationDbContext context,
            JobCard job,
            JobStatus newStatus,
            string userId,
            decimal? completionMeterReading = null,
            bool confirmEstimatedBaseline = false)
        {
            if (newStatus != JobStatus.Completed && newStatus != JobStatus.Cancelled)
                return;

            var linkedPlan = await context.MaintenancePlans
                .FirstOrDefaultAsync(p => p.ActiveJobCardId == job.Id);

            if (linkedPlan == null)
                return;

            var nowUtc = DateTime.UtcNow;

            if (newStatus == JobStatus.Cancelled)
            {
                // Clear ActiveJobCardId without advancing PM cycle/intervals
                linkedPlan.ActiveJobCardId = null;
                linkedPlan.UpdatedAt = nowUtc;
                linkedPlan.UpdatedBy = userId;
                return;
            }

            // ── Job Completed: Advance PM Cycle (Amendment 4: Verified Baseline or Confirmed Estimate) ──
            var equip = await context.Equipment.FirstOrDefaultAsync(e => e.Id == linkedPlan.EquipmentId);
            if (equip == null) return;

            bool needsHoursBaseline = linkedPlan.TriggerType is MaintenanceTriggerType.OperatingHours or MaintenanceTriggerType.DualWhicheverFirst;
            decimal baselineHours = equip.CurrentOperatingHours;
            PmBaselineBasis basis = PmBaselineBasis.VerifiedMeterReading;

            if (needsHoursBaseline)
            {
                if (completionMeterReading.HasValue)
                {
                    // Record verified completion reading in the append-only ledger
                    if (completionMeterReading.Value < 0m)
                        throw new ArgumentException("Completion meter reading cannot be negative.");

                    var appliedOffset = equip.MeterOffsetHours;
                    var newCumulative = Math.Round(appliedOffset + completionMeterReading.Value, 2);
                    if (newCumulative < equip.CurrentOperatingHours)
                    {
                        throw new ArgumentException(
                            $"Completion meter reading ({completionMeterReading.Value:0.##} → cumulative {newCumulative:0.##}h) is below current equipment hours ({equip.CurrentOperatingHours:0.##}h).");
                    }

                    var user = await context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
                    var userName = user != null ? $"{user.FirstName} {user.LastName}".Trim() : "Technician";
                    if (string.IsNullOrWhiteSpace(userName)) userName = user?.Email ?? userId;

                    context.EquipmentMeterReadings.Add(new EquipmentMeterReading
                    {
                        TenantId = equip.TenantId,
                        EquipmentId = equip.Id,
                        RawMeterReading = Math.Round(completionMeterReading.Value, 2),
                        AppliedMeterOffsetHours = appliedOffset,
                        CumulativeEquipmentHours = newCumulative,
                        PreviousCumulativeHours = equip.CurrentOperatingHours,
                        DeltaHours = Math.Round(newCumulative - equip.CurrentOperatingHours, 2),
                        RecordedAt = nowUtc,
                        RecordedByUserId = userId,
                        RecordedByName = userName,
                        Source = MeterReadingSource.JobCardCompletion,
                        JobCardId = job.Id,
                        Notes = $"Verified at PM completion ({linkedPlan.Name})",
                        CreatedAt = nowUtc,
                        CreatedBy = userId
                    });

                    equip.LatestRawMeterReading = Math.Round(completionMeterReading.Value, 2);
                    equip.CurrentOperatingHours = newCumulative;
                    equip.LastMeterReadingDate = nowUtc;
                    equip.UpdatedAt = nowUtc;
                    equip.UpdatedBy = userId;

                    baselineHours = newCumulative;
                    basis = PmBaselineBasis.VerifiedMeterReading;
                }
                else if (!confirmEstimatedBaseline)
                {
                    throw new UnprocessableDomainException(
                        $"This Job Card closes an hour-based PM plan ('{linkedPlan.Name}'). Enter the verified completion meter reading, or explicitly confirm using the last known hours ({equip.CurrentOperatingHours:0.##} {equip.MeterUnit}) as an estimated baseline.",
                        code: "PM_COMPLETION_METER_REQUIRED",
                        details: new
                        {
                            planId = linkedPlan.Id,
                            planName = linkedPlan.Name,
                            currentOperatingHours = equip.CurrentOperatingHours,
                            latestRawMeterReading = equip.LatestRawMeterReading,
                            meterUnit = equip.MeterUnit
                        });
                }
                else
                {
                    baselineHours = equip.CurrentOperatingHours;
                    basis = PmBaselineBasis.EstimatedConfirmed;
                }
            }

            linkedPlan.LastServicedDate = nowUtc;
            linkedPlan.LastCompletedJobCardId = job.Id;
            linkedPlan.ActiveJobCardId = null;
            linkedPlan.CycleNumber += 1;
            linkedPlan.LastAlertedCycleNumber = null;
            linkedPlan.LastAlertedSeverity = null;

            if (needsHoursBaseline && linkedPlan.IntervalHours.HasValue)
            {
                linkedPlan.LastServicedHours = baselineHours;
                linkedPlan.LastServiceHoursBasis = basis;
                linkedPlan.NextDueHours = Math.Round(baselineHours + linkedPlan.IntervalHours.Value, 2);
            }

            if ((linkedPlan.TriggerType is MaintenanceTriggerType.CalendarDays or MaintenanceTriggerType.DualWhicheverFirst)
                && linkedPlan.IntervalDays.HasValue)
            {
                linkedPlan.NextDueDate = nowUtc.AddDays(linkedPlan.IntervalDays.Value);
            }

            linkedPlan.UpdatedAt = nowUtc;
            linkedPlan.UpdatedBy = userId;
        }

        // ── AMENDMENT 8: Cycle-Keyed PM Alert Deduplication ───────────────────
        public async Task EvaluatePmAlertsForEquipmentAsync(int equipmentId)
        {
            using var context = _factory.CreateDbContext();
            var equip = await context.Equipment.AsNoTracking().FirstOrDefaultAsync(e => e.Id == equipmentId);
            if (equip == null || equip.Status == EquipmentStatus.Decommissioned) return;

            var (tz, _) = await _tzResolver.GetTenantTimeZoneAsync(equip.TenantId);
            var todayLocal = _tzResolver.ToLocalDate(DateTime.UtcNow, tz);

            var plans = await context.MaintenancePlans
                .Include(p => p.ActiveJobCard)
                .Where(p => p.EquipmentId == equipmentId && p.IsActive)
                .ToListAsync();

            bool dirty = false;
            foreach (var plan in plans)
            {
                var (status, _, _, summary) = EvaluatePlanStatus(plan, equip.CurrentOperatingHours, tz, todayLocal);
                if (status is not ("DueSoon" or "DueToday" or "Overdue"))
                    continue;

                string targetSeverityKey = status == "Overdue" ? "Overdue" : "DueSoon";
                string alertSeverity = status == "Overdue" ? "Critical" : "Warning";

                // Already alerted for this cycle at same or higher severity? Skip!
                if (plan.LastAlertedCycleNumber == plan.CycleNumber)
                {
                    if (plan.LastAlertedSeverity == "Overdue") continue;
                    if (plan.LastAlertedSeverity == "DueSoon" && targetSeverityKey == "DueSoon") continue;
                }

                var fleetPrefix = !string.IsNullOrWhiteSpace(equip.FleetNumber) ? $"[{equip.FleetNumber}] " : "";
                var title = targetSeverityKey == "Overdue"
                    ? $"PM Overdue: {fleetPrefix}{equip.Name} — {plan.Name}"
                    : $"PM Due Soon: {fleetPrefix}{equip.Name} — {plan.Name}";

                await _alertService.CreateAlertAsync(
                    title: title,
                    message: $"{plan.Name} (Cycle #{plan.CycleNumber}) is {summary}. Current hours: {equip.CurrentOperatingHours:0.##} {equip.MeterUnit}.",
                    severity: alertSeverity,
                    category: "PreventiveMaintenance");

                plan.LastAlertedCycleNumber = plan.CycleNumber;
                plan.LastAlertedSeverity = targetSeverityKey;
                dirty = true;
            }

            if (dirty)
                await context.SaveChangesAsync();
        }
    }
}
