using AnchorPro.Data;
using AnchorPro.Data.Entities;
using AnchorPro.Data.Enums;
using AnchorPro.Data.Models;
using AnchorPro.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace AnchorPro.Services
{
    public class ProductionPlanningService : IProductionPlanningService
    {
        private readonly IDbContextFactory<ApplicationDbContext> _factory;
        private readonly ICurrentTenantService _tenantService;

        public ProductionPlanningService(
            IDbContextFactory<ApplicationDbContext> factory,
            ICurrentTenantService tenantService)
        {
            _factory = factory;
            _tenantService = tenantService;
        }

        private async Task<int?> ResolveTenantIdAsync(ApplicationDbContext context, string userId)
        {
            if (_tenantService.TenantId.HasValue) return _tenantService.TenantId;
            if (string.IsNullOrWhiteSpace(userId)) return null;
            return await context.Users.AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => u.TenantId)
                .FirstOrDefaultAsync();
        }

        private static bool IsTenantAuthorized(int? entityTenantId, int? callerTenantId)
            => !callerTenantId.HasValue || entityTenantId == callerTenantId;

        private static string FormatUser(ApplicationUser? u)
        {
            if (u == null) return "Unassigned";
            var full = $"{u.FirstName} {u.LastName}".Trim();
            return string.IsNullOrWhiteSpace(full) ? (u.UserName ?? u.Email ?? u.Id) : full;
        }

        private static bool RangesOverlap(DateTime aStart, DateTime aEnd, DateTime bStart, DateTime bEnd)
            => aStart < bEnd && bStart < aEnd;

        private static int CountWorkingDays(DateTime start, DateTime end, string workingDaysCsv)
        {
            var allowed = new HashSet<string>(
                (workingDaysCsv ?? "Mon,Tue,Wed,Thu,Fri").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
                StringComparer.OrdinalIgnoreCase);

            int days = 0;
            for (var d = start.Date; d <= end.Date; d = d.AddDays(1))
            {
                var shortDay = d.DayOfWeek.ToString()[..3];
                if (allowed.Contains(shortDay)) days++;
            }
            return Math.Max(1, days);
        }

        public async Task<ProductionPlanningOverviewDto> GetPlanningOverviewAsync(DateTime? windowStart, DateTime? windowEnd)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = _tenantService.TenantId;
            var now = DateTime.UtcNow;

            var start = (windowStart ?? now.Date.AddDays(-2)).Date;
            var end = (windowEnd ?? now.Date.AddDays(12)).Date.AddHours(23).AddMinutes(59);

            var jobs = await context.JobCards
                .Include(j => j.Equipment)
                .Include(j => j.Customer)
                .Include(j => j.JobType)
                .Include(j => j.WorkshopBay)
                .Include(j => j.AssignedTechnician)
                .Include(j => j.JobCardTechnicians).ThenInclude(ct => ct.Technician)
                .Include(j => j.JobTasks)
                .Include(j => j.PermitToWork)
                .AsNoTracking()
                .OrderByDescending(j => j.Priority)
                .ThenBy(j => j.ScheduledStartDate ?? DateTime.MaxValue)
                .ToListAsync();

            var bays = await context.WorkshopBays.AsNoTracking()
                .Where(b => b.IsActive)
                .OrderBy(b => b.Code)
                .ToListAsync();

            // Fetch tenant technicians/staff (excluding platform owners without tenant if tenant active)
            var usersQuery = context.Users.AsNoTracking().AsQueryable();
            if (tenantId.HasValue)
                usersQuery = usersQuery.Where(u => u.TenantId == tenantId);
            var users = await usersQuery.OrderBy(u => u.FirstName).ThenBy(u => u.LastName).ToListAsync();
            var usersById = users.ToDictionary(u => u.Id, u => u);

            var skills = await context.TechnicianSkills.AsNoTracking()
                .Where(s => s.IsActive)
                .ToListAsync();

            var shifts = await context.WorkShiftSchedules.AsNoTracking()
                .Where(w => w.IsActive)
                .ToListAsync();
            var shiftsByTech = shifts.ToDictionary(s => s.TechnicianId, s => s);

            // Actual logged time per job from TimeEntries if any
            var jobIds = jobs.Select(j => j.Id).ToList();
            var taskLogs = await context.JobTasks.AsNoTracking()
                .Where(t => jobIds.Contains(t.JobCardId))
                .GroupBy(t => t.JobCardId)
                .Select(g => new { JobCardId = g.Key, ActualMins = g.Sum(x => x.ActualDurationMinutes) })
                .ToDictionaryAsync(x => x.JobCardId, x => x.ActualMins);

            // Map planned jobs
            var plannedJobs = new List<PlannedJobDto>();
            var conflicts = new List<PlanningConflictDto>();

            foreach (var j in jobs)
            {
                int totalTasks = j.JobTasks.Count;
                int compTasks = j.JobTasks.Count(t => t.IsCompleted || t.TaskStatus == JobTaskStatus.Completed);
                decimal loggedHrs = taskLogs.TryGetValue(j.Id, out var mins) ? Math.Round(mins / 60m, 1) : 0m;
                if (loggedHrs == 0 && j.ActualStartDate.HasValue && j.ActualEndDate.HasValue && j.ActualEndDate > j.ActualStartDate)
                    loggedHrs = Math.Round((decimal)(j.ActualEndDate.Value - j.ActualStartDate.Value).TotalHours, 1);

                bool isOverdue = j.Status is not (JobStatus.Completed or JobStatus.Cancelled) &&
                                 ((j.ScheduledEndDate.HasValue && j.ScheduledEndDate.Value < now) ||
                                  (j.RequiredCompletionDate.HasValue && j.RequiredCompletionDate.Value < now));

                var p = j.PermitToWork;
                bool safetyCleared = !j.RequiresSafetyPermit ||
                                     (p != null && p.Status == PermitStatus.Active && p.IsIsolated && p.IsLotoApplied && p.IsAreaSecure && p.IsPpeChecked);

                double? startVar = (j.ScheduledStartDate.HasValue && j.ActualStartDate.HasValue)
                    ? Math.Round((j.ActualStartDate.Value - j.ScheduledStartDate.Value).TotalHours, 1)
                    : null;
                double? endVar = (j.ScheduledEndDate.HasValue && j.ActualEndDate.HasValue)
                    ? Math.Round((j.ActualEndDate.Value - j.ScheduledEndDate.Value).TotalHours, 1)
                    : null;

                var dto = new PlannedJobDto
                {
                    Id = j.Id,
                    JobNumber = j.JobNumber,
                    Description = j.Description,
                    EquipmentId = j.EquipmentId ?? 0,
                    EquipmentName = j.Equipment?.Name ?? "Project Work Package",
                    FleetNumber = j.Equipment?.FleetNumber,
                    CustomerName = j.Customer?.Name,
                    JobTypeName = j.JobType?.Name,
                    Status = (int)j.Status,
                    Priority = (int)j.Priority,
                    ProductionStage = j.ProductionStage,
                    MaterialReadiness = j.MaterialReadiness,
                    RequiresSafetyPermit = j.RequiresSafetyPermit,
                    SafetyGateCleared = safetyCleared,
                    WorkshopBayId = j.WorkshopBayId,
                    WorkshopBayCode = j.WorkshopBay?.Code,
                    WorkshopBayName = j.WorkshopBay?.Name,
                    AssignedTechnicianId = j.AssignedTechnicianId,
                    AssignedTechnicianName = j.AssignedTechnician != null ? FormatUser(j.AssignedTechnician) : null,
                    CrewNames = j.JobCardTechnicians.Select(c => FormatUser(c.Technician)).Distinct().ToList(),
                    ScheduledStartDate = j.ScheduledStartDate,
                    ScheduledEndDate = j.ScheduledEndDate,
                    ActualStartDate = j.ActualStartDate,
                    ActualEndDate = j.ActualEndDate,
                    RequiredCompletionDate = j.RequiredCompletionDate,
                    EstimatedLaborHours = j.EstimatedLaborHours,
                    ActualLoggedHours = loggedHrs,
                    TotalTasks = totalTasks,
                    CompletedTasks = compTasks,
                    ProgressPercent = totalTasks > 0 ? (int)Math.Round((double)compTasks / totalTasks * 100) : (j.Status == JobStatus.Completed ? 100 : 0),
                    IsOverdue = isOverdue,
                    StartVarianceHours = startVar,
                    EndVarianceHours = endVar
                };

                // Material & Safety readiness conflicts on active/scheduled jobs
                if (j.Status is JobStatus.Scheduled or JobStatus.InProgress)
                {
                    if (j.MaterialReadiness is MaterialReadinessStatus.AwaitingMaterials or MaterialReadinessStatus.BlockedByProcurement)
                    {
                        dto.ConflictCodes.Add("MATERIAL_NOT_READY");
                        conflicts.Add(new PlanningConflictDto
                        {
                            Code = "MATERIAL_NOT_READY",
                            Severity = j.Status == JobStatus.InProgress ? "critical" : "warning",
                            Title = $"Material shortage on {j.JobNumber}",
                            Message = $"{j.JobNumber} ({dto.EquipmentName}) is scheduled/active while material status is {j.MaterialReadiness}.",
                            JobCardId = j.Id,
                            JobNumber = j.JobNumber
                        });
                    }

                    if (j.RequiresSafetyPermit && !safetyCleared)
                    {
                        dto.ConflictCodes.Add("SAFETY_GATE_UNMET");
                        conflicts.Add(new PlanningConflictDto
                        {
                            Code = "SAFETY_GATE_UNMET",
                            Severity = "warning",
                            Title = $"Safety PTW/LOTO pending on {j.JobNumber}",
                            Message = $"{j.JobNumber} requires an active Permit-to-Work with LOTO checks before workshop execution.",
                            JobCardId = j.Id,
                            JobNumber = j.JobNumber
                        });
                    }
                }

                plannedJobs.Add(dto);
            }

            // Active scheduled jobs for overlap detection
            var scheduledActive = plannedJobs
                .Where(j => j.Status is 1 or 2 or 5 && j.ScheduledStartDate.HasValue)
                .ToList();

            DateTime EffectiveEnd(PlannedJobDto j)
            {
                if (j.ScheduledEndDate.HasValue && j.ScheduledEndDate.Value > j.ScheduledStartDate!.Value)
                    return j.ScheduledEndDate.Value;
                var hrs = j.EstimatedLaborHours > 0 ? (double)j.EstimatedLaborHours : 8.0;
                return j.ScheduledStartDate!.Value.AddHours(hrs);
            }

            // 1. Technician Overlap Conflicts
            var byTech = scheduledActive
                .Where(j => !string.IsNullOrWhiteSpace(j.AssignedTechnicianId))
                .GroupBy(j => j.AssignedTechnicianId!);
            foreach (var grp in byTech)
            {
                var ordered = grp.OrderBy(j => j.ScheduledStartDate).ToList();
                for (int i = 0; i < ordered.Count; i++)
                {
                    for (int k = i + 1; k < ordered.Count; k++)
                    {
                        var a = ordered[i];
                        var b = ordered[k];
                        if (RangesOverlap(a.ScheduledStartDate!.Value, EffectiveEnd(a), b.ScheduledStartDate!.Value, EffectiveEnd(b)))
                        {
                            if (!a.ConflictCodes.Contains("TECHNICIAN_OVERLAP")) a.ConflictCodes.Add("TECHNICIAN_OVERLAP");
                            if (!b.ConflictCodes.Contains("TECHNICIAN_OVERLAP")) b.ConflictCodes.Add("TECHNICIAN_OVERLAP");
                            conflicts.Add(new PlanningConflictDto
                            {
                                Code = "TECHNICIAN_OVERLAP",
                                Severity = "critical",
                                Title = $"Technician double-booked: {a.AssignedTechnicianName}",
                                Message = $"{a.AssignedTechnicianName} is scheduled concurrently on {a.JobNumber} and {b.JobNumber}.",
                                JobCardId = a.Id,
                                JobNumber = a.JobNumber,
                                RelatedJobCardId = b.Id,
                                TechnicianId = grp.Key
                            });
                        }
                    }
                }
            }

            // 2. Workshop Bay Capacity Exceeded Conflicts
            var bayRows = new List<BayCapacityRowDto>();
            foreach (var bay in bays)
            {
                var bayJobs = plannedJobs
                    .Where(j => j.WorkshopBayId == bay.Id && j.Status is not (3 or 4))
                    .ToList();
                var baySched = bayJobs.Where(j => j.ScheduledStartDate.HasValue).OrderBy(j => j.ScheduledStartDate).ToList();
                bool bayConflict = false;

                for (int i = 0; i < baySched.Count; i++)
                {
                    int concurrent = 1;
                    var a = baySched[i];
                    for (int k = i + 1; k < baySched.Count; k++)
                    {
                        var b = baySched[k];
                        if (RangesOverlap(a.ScheduledStartDate!.Value, EffectiveEnd(a), b.ScheduledStartDate!.Value, EffectiveEnd(b)))
                        {
                            concurrent++;
                            if (concurrent > bay.CapacityUnits)
                            {
                                bayConflict = true;
                                if (!a.ConflictCodes.Contains("BAY_CAPACITY_EXCEEDED")) a.ConflictCodes.Add("BAY_CAPACITY_EXCEEDED");
                                if (!b.ConflictCodes.Contains("BAY_CAPACITY_EXCEEDED")) b.ConflictCodes.Add("BAY_CAPACITY_EXCEEDED");
                                conflicts.Add(new PlanningConflictDto
                                {
                                    Code = "BAY_CAPACITY_EXCEEDED",
                                    Severity = "critical",
                                    Title = $"Bay capacity exceeded: {bay.Code}",
                                    Message = $"{bay.Code} ({bay.Name}, capacity {bay.CapacityUnits}) has overlapping jobs {a.JobNumber} and {b.JobNumber}.",
                                    JobCardId = a.Id,
                                    JobNumber = a.JobNumber,
                                    RelatedJobCardId = b.Id,
                                    WorkshopBayId = bay.Id
                                });
                            }
                        }
                    }
                }

                bayRows.Add(new BayCapacityRowDto
                {
                    Id = bay.Id,
                    Code = bay.Code,
                    Name = bay.Name,
                    BayType = bay.BayType,
                    CapacityUnits = bay.CapacityUnits,
                    ActiveJobsCount = bayJobs.Count,
                    ScheduledHoursInWindow = Math.Round(bayJobs.Sum(j => j.EstimatedLaborHours > 0 ? j.EstimatedLaborHours : 4m), 1),
                    HasCapacityConflict = bayConflict,
                    AssignedJobs = bayJobs
                });
            }

            // 3. Technician Capacity & Skills Matrix
            var techRows = new List<TechnicianCapacityRowDto>();
            foreach (var u in users)
            {
                shiftsByTech.TryGetValue(u.Id, out var shift);
                var shiftName = shift?.ShiftName ?? "Day Shift";
                var workDaysCsv = shift?.WorkingDaysCsv ?? "Mon,Tue,Wed,Thu,Fri";
                var startT = shift?.StartTime ?? "07:30";
                var endT = shift?.EndTime ?? "16:30";
                var dailyHrs = shift?.DailyCapacityHours ?? 8.0m;

                int workDays = CountWorkingDays(start, end, workDaysCsv);
                decimal windowCap = Math.Round(workDays * dailyHrs, 1);

                var techJobs = plannedJobs
                    .Where(j => j.Status is not (3 or 4) &&
                                (j.AssignedTechnicianId == u.Id || j.CrewNames.Contains(FormatUser(u))))
                    .ToList();

                decimal schedHrs = Math.Round(techJobs.Sum(j => j.EstimatedLaborHours > 0 ? j.EstimatedLaborHours : 4m), 1);
                decimal utilPct = windowCap > 0 ? Math.Round((schedHrs / windowCap) * 100m, 1) : 0m;
                bool overbooked = utilPct > 100m;

                if (overbooked)
                {
                    conflicts.Add(new PlanningConflictDto
                    {
                        Code = "TECHNICIAN_OVERBOOKED",
                        Severity = "warning",
                        Title = $"Technician overcommitted: {FormatUser(u)}",
                        Message = $"{FormatUser(u)} has {schedHrs}h scheduled against {windowCap}h shift capacity ({utilPct}%).",
                        TechnicianId = u.Id
                    });
                }

                techRows.Add(new TechnicianCapacityRowDto
                {
                    TechnicianId = u.Id,
                    TechnicianName = FormatUser(u),
                    EmployeeNumber = u.EmployeeNumber,
                    ShiftName = shiftName,
                    WorkingDaysCsv = workDaysCsv,
                    StartTime = startT,
                    EndTime = endT,
                    DailyCapacityHours = dailyHrs,
                    WindowCapacityHours = windowCap,
                    ScheduledHours = schedHrs,
                    UtilizationPercent = utilPct,
                    IsOvercommitted = overbooked,
                    ActiveJobsCount = techJobs.Count,
                    Skills = skills.Where(s => s.TechnicianId == u.Id).Select(s => new TechnicianSkillDto
                    {
                        Id = s.Id,
                        TechnicianId = s.TechnicianId,
                        TechnicianName = FormatUser(u),
                        SkillName = s.SkillName,
                        ProficiencyLevel = s.ProficiencyLevel,
                        CertificationNumber = s.CertificationNumber,
                        CertificationExpiryDate = s.CertificationExpiryDate
                    }).ToList(),
                    AssignedJobs = techJobs
                });
            }

            // Metrics
            var activeJobs = plannedJobs.Where(j => j.Status is not (3 or 4)).ToList();
            var metrics = new PlanningOverviewMetricsDto
            {
                AwaitingPlanningCount = activeJobs.Count(j => j.Status == 0 || !j.ScheduledStartDate.HasValue),
                ReadyForProductionCount = activeJobs.Count(j => j.Status == 1 && j.MaterialReadiness is MaterialReadinessStatus.NotRequired or MaterialReadinessStatus.FullyReady),
                InProgressCount = activeJobs.Count(j => j.Status == 2),
                AwaitingPartsCount = activeJobs.Count(j => j.MaterialReadiness is MaterialReadinessStatus.AwaitingMaterials or MaterialReadinessStatus.BlockedByProcurement),
                AwaitingApprovalCount = activeJobs.Count(j => j.ProductionStage == JobProductionStage.AwaitingApproval),
                AwaitingQcOrReworkCount = plannedJobs.Count(j => j.ProductionStage is JobProductionStage.AwaitingQualityInspection or JobProductionStage.ReworkRequired),
                OverdueCount = activeJobs.Count(j => j.IsOverdue),
                CompletedInPeriodCount = plannedJobs.Count(j => j.Status == 3 && j.ActualEndDate >= start && j.ActualEndDate <= end),
                TotalBacklogHours = Math.Round(activeJobs.Sum(j => j.EstimatedLaborHours > 0 ? j.EstimatedLaborHours : 4m), 1),
                ActiveConflictsCount = conflicts.Count
            };

            return new ProductionPlanningOverviewDto
            {
                WindowStart = start,
                WindowEnd = end,
                Metrics = metrics,
                Conflicts = conflicts,
                Jobs = plannedJobs,
                Bays = bayRows,
                Technicians = techRows
            };
        }

        public async Task<PlannedJobDto> RescheduleJobAsync(int jobCardId, RescheduleJobRequest req, string userId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);

            var job = await context.JobCards
                .Include(j => j.Equipment)
                .Include(j => j.Customer)
                .Include(j => j.JobType)
                .Include(j => j.WorkshopBay)
                .Include(j => j.AssignedTechnician)
                .FirstOrDefaultAsync(j => j.Id == jobCardId);

            if (job == null || !IsTenantAuthorized(job.TenantId, tenantId))
                throw new KeyNotFoundException($"Job Card #{jobCardId} not found.");

            if (job.Status is JobStatus.Completed or JobStatus.Cancelled)
                throw new ConflictDomainException("Cannot reschedule a completed or cancelled job card.");

            if (req.ScheduledStartDate.HasValue && req.ScheduledEndDate.HasValue && req.ScheduledEndDate < req.ScheduledStartDate)
                throw new ArgumentException("Scheduled end date must be after scheduled start date.");

            if (req.WorkshopBayId.HasValue)
            {
                var bay = await context.WorkshopBays.AsNoTracking().FirstOrDefaultAsync(b => b.Id == req.WorkshopBayId.Value);
                if (bay == null || !IsTenantAuthorized(bay.TenantId, tenantId))
                    throw new ArgumentException("Selected workshop bay does not belong to this tenant.");
            }

            if (!string.IsNullOrWhiteSpace(req.AssignedTechnicianId))
            {
                var tech = await context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == req.AssignedTechnicianId);
                if (tech == null || !IsTenantAuthorized(tech.TenantId, tenantId))
                    throw new ArgumentException("Selected technician does not belong to this tenant.");
            }

            var reviser = await context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
            var nowUtc = DateTime.UtcNow;

            // Record immutable ScheduleRevision
            context.ScheduleRevisions.Add(new ScheduleRevision
            {
                TenantId = job.TenantId,
                JobCardId = job.Id,
                PreviousStart = job.ScheduledStartDate,
                PreviousEnd = job.ScheduledEndDate,
                NewStart = req.ScheduledStartDate,
                NewEnd = req.ScheduledEndDate,
                PreviousBayId = job.WorkshopBayId,
                NewBayId = req.WorkshopBayId,
                PreviousTechnicianId = job.AssignedTechnicianId,
                NewTechnicianId = string.IsNullOrWhiteSpace(req.AssignedTechnicianId) ? null : req.AssignedTechnicianId,
                Reason = string.IsNullOrWhiteSpace(req.Reason) ? "Production schedule updated" : req.Reason.Trim(),
                RevisedBy = FormatUser(reviser),
                RevisedAt = nowUtc,
                CreatedAt = nowUtc,
                CreatedBy = userId
            });

            job.ScheduledStartDate = req.ScheduledStartDate;
            job.ScheduledEndDate = req.ScheduledEndDate;
            job.WorkshopBayId = req.WorkshopBayId;
            job.AssignedTechnicianId = string.IsNullOrWhiteSpace(req.AssignedTechnicianId) ? null : req.AssignedTechnicianId;
            if (req.EstimatedLaborHours.HasValue && req.EstimatedLaborHours.Value >= 0)
                job.EstimatedLaborHours = req.EstimatedLaborHours.Value;

            if (job.Status == JobStatus.Unscheduled && job.ScheduledStartDate.HasValue)
            {
                job.Status = JobStatus.Scheduled;
                if (job.ProductionStage == JobProductionStage.Intake)
                    job.ProductionStage = JobProductionStage.ReadyForProduction;
            }

            job.UpdatedAt = nowUtc;
            job.UpdatedBy = userId;
            await context.SaveChangesAsync();

            var overview = await GetPlanningOverviewAsync(
                job.ScheduledStartDate?.AddDays(-1),
                job.ScheduledEndDate?.AddDays(1));
            return overview.Jobs.First(j => j.Id == job.Id);
        }

        public async Task<List<ScheduleRevisionDto>> GetJobScheduleRevisionsAsync(int jobCardId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = _tenantService.TenantId;

            var job = await context.JobCards.AsNoTracking().FirstOrDefaultAsync(j => j.Id == jobCardId);
            if (job == null || !IsTenantAuthorized(job.TenantId, tenantId))
                throw new KeyNotFoundException($"Job Card #{jobCardId} not found.");

            var revs = await context.ScheduleRevisions.AsNoTracking()
                .Where(r => r.JobCardId == jobCardId)
                .OrderByDescending(r => r.RevisedAt)
                .ToListAsync();

            var techIds = revs.SelectMany(r => new[] { r.PreviousTechnicianId, r.NewTechnicianId })
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct()
                .ToList();
            var techNames = await context.Users.AsNoTracking()
                .Where(u => techIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => FormatUser(u));

            return revs.Select(r => new ScheduleRevisionDto
            {
                Id = r.Id,
                JobCardId = r.JobCardId,
                PreviousStart = r.PreviousStart,
                PreviousEnd = r.PreviousEnd,
                NewStart = r.NewStart,
                NewEnd = r.NewEnd,
                PreviousBayId = r.PreviousBayId,
                NewBayId = r.NewBayId,
                PreviousTechnicianName = r.PreviousTechnicianId != null && techNames.TryGetValue(r.PreviousTechnicianId, out var pn) ? pn : null,
                NewTechnicianName = r.NewTechnicianId != null && techNames.TryGetValue(r.NewTechnicianId, out var nn) ? nn : null,
                Reason = r.Reason,
                RevisedBy = r.RevisedBy,
                RevisedAt = r.RevisedAt
            }).ToList();
        }

        public async Task<List<TechnicianSkillDto>> GetSkillsAsync()
        {
            using var context = _factory.CreateDbContext();
            var list = await context.TechnicianSkills
                .Include(s => s.Technician)
                .Where(s => s.IsActive)
                .OrderBy(s => s.SkillName)
                .AsNoTracking()
                .ToListAsync();

            return list.Select(s => new TechnicianSkillDto
            {
                Id = s.Id,
                TechnicianId = s.TechnicianId,
                TechnicianName = FormatUser(s.Technician),
                SkillName = s.SkillName,
                ProficiencyLevel = s.ProficiencyLevel,
                CertificationNumber = s.CertificationNumber,
                CertificationExpiryDate = s.CertificationExpiryDate
            }).ToList();
        }

        public async Task<TechnicianSkillDto> AddOrUpdateSkillAsync(UpsertTechnicianSkillRequest req, string userId)
        {
            if (string.IsNullOrWhiteSpace(req.TechnicianId) || string.IsNullOrWhiteSpace(req.SkillName))
                throw new ArgumentException("Technician and skill name are required.");

            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);

            var tech = await context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == req.TechnicianId);
            if (tech == null || !IsTenantAuthorized(tech.TenantId, tenantId))
                throw new KeyNotFoundException("Technician not found in this tenant.");

            var normalizedSkill = req.SkillName.Trim();
            var existing = await context.TechnicianSkills
                .FirstOrDefaultAsync(s => s.TechnicianId == req.TechnicianId && s.SkillName.ToLower() == normalizedSkill.ToLower());

            if (existing != null)
            {
                existing.ProficiencyLevel = Math.Clamp(req.ProficiencyLevel, 1, 4);
                existing.CertificationNumber = req.CertificationNumber?.Trim();
                existing.CertificationExpiryDate = req.CertificationExpiryDate;
                existing.IsActive = true;
                existing.UpdatedAt = DateTime.UtcNow;
                existing.UpdatedBy = userId;
            }
            else
            {
                existing = new TechnicianSkill
                {
                    TenantId = tech.TenantId ?? tenantId,
                    TechnicianId = req.TechnicianId,
                    SkillName = normalizedSkill,
                    ProficiencyLevel = Math.Clamp(req.ProficiencyLevel, 1, 4),
                    CertificationNumber = req.CertificationNumber?.Trim(),
                    CertificationExpiryDate = req.CertificationExpiryDate,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = userId
                };
                context.TechnicianSkills.Add(existing);
            }

            await context.SaveChangesAsync();
            return new TechnicianSkillDto
            {
                Id = existing.Id,
                TechnicianId = existing.TechnicianId,
                TechnicianName = FormatUser(tech),
                SkillName = existing.SkillName,
                ProficiencyLevel = existing.ProficiencyLevel,
                CertificationNumber = existing.CertificationNumber,
                CertificationExpiryDate = existing.CertificationExpiryDate
            };
        }

        public async Task DeleteSkillAsync(int skillId, string userId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);
            var skill = await context.TechnicianSkills.FirstOrDefaultAsync(s => s.Id == skillId);
            if (skill == null || !IsTenantAuthorized(skill.TenantId, tenantId))
                throw new KeyNotFoundException($"Skill #{skillId} not found.");

            context.TechnicianSkills.Remove(skill);
            await context.SaveChangesAsync();
        }

        public async Task<TechnicianCapacityRowDto> UpsertShiftScheduleAsync(UpsertWorkShiftRequest req, string userId)
        {
            if (string.IsNullOrWhiteSpace(req.TechnicianId))
                throw new ArgumentException("TechnicianId is required.");
            if (req.DailyCapacityHours <= 0 || req.DailyCapacityHours > 24)
                throw new ArgumentException("Daily capacity hours must be between 0.5 and 24.");

            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);
            var tech = await context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == req.TechnicianId);
            if (tech == null || !IsTenantAuthorized(tech.TenantId, tenantId))
                throw new KeyNotFoundException("Technician not found in this tenant.");

            var existing = await context.WorkShiftSchedules
                .FirstOrDefaultAsync(w => w.TechnicianId == req.TechnicianId);

            if (existing != null)
            {
                existing.ShiftName = req.ShiftName.Trim();
                existing.WorkingDaysCsv = req.WorkingDaysCsv.Trim();
                existing.StartTime = req.StartTime.Trim();
                existing.EndTime = req.EndTime.Trim();
                existing.DailyCapacityHours = req.DailyCapacityHours;
                existing.IsActive = true;
                existing.UpdatedAt = DateTime.UtcNow;
                existing.UpdatedBy = userId;
            }
            else
            {
                existing = new WorkShiftSchedule
                {
                    TenantId = tech.TenantId ?? tenantId,
                    TechnicianId = req.TechnicianId,
                    ShiftName = req.ShiftName.Trim(),
                    WorkingDaysCsv = req.WorkingDaysCsv.Trim(),
                    StartTime = req.StartTime.Trim(),
                    EndTime = req.EndTime.Trim(),
                    DailyCapacityHours = req.DailyCapacityHours,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = userId
                };
                context.WorkShiftSchedules.Add(existing);
            }

            await context.SaveChangesAsync();
            var overview = await GetPlanningOverviewAsync(null, null);
            return overview.Technicians.First(t => t.TechnicianId == req.TechnicianId);
        }
    }
}
