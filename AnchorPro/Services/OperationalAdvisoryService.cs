using System.Text;
using AnchorPro.Data;
using AnchorPro.Data.Entities;
using AnchorPro.Data.Enums;
using AnchorPro.Data.Models;
using AnchorPro.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace AnchorPro.Services
{
    /// <summary>
    /// Strictly read-only Advisory Operational Intelligence Engine (Phase 6).
    /// Uses AsNoTracking() on all queries and never invokes SaveChangesAsync.
    /// </summary>
    public class OperationalAdvisoryService : IOperationalAdvisoryService
    {
        private readonly IDbContextFactory<ApplicationDbContext> _factory;
        private readonly ICurrentTenantService _tenant;
        private readonly IProductionPlanningService _planningService;

        public OperationalAdvisoryService(
            IDbContextFactory<ApplicationDbContext> factory,
            ICurrentTenantService tenant,
            IProductionPlanningService planningService)
        {
            _factory = factory;
            _tenant = tenant;
            _planningService = planningService;
        }

        private int RequireTenantId() =>
            _tenant.TenantId ?? throw new UnauthorizedAccessException("Tenant context is required for operational intelligence.");

        public async Task<OperationalAdvisoryReportDto> GetOperationalAdvisoriesAsync(int windowDays = 30)
        {
            var tenantId = RequireTenantId();
            var clampedDays = Math.Clamp(windowDays, 7, 365);
            var utcNow = DateTime.UtcNow;
            var windowStart = utcNow.AddDays(-clampedDays);

            await using var context = _factory.CreateDbContext();

            // ── Load read-only snapshots (strictly AsNoTracking + explicit TenantId isolation) ──
            var tenant = await context.Tenants
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.Id == tenantId);

            var tenantSettingRows = await context.SystemSettings
                .AsNoTracking()
                .Where(s => s.TenantId == tenantId)
                .ToListAsync();
            var effSettings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var def in TenantSettingsDefaults.OrganisationDefaults) effSettings[def.Key] = def.DefaultValue;
            foreach (var row in tenantSettingRows) effSettings[row.Key] = row.Value;

            var currencyCode = effSettings.GetValueOrDefault("Org.Currency", "ZMW");
            var minMarginWarnPct = TenantSettingsDefaults.GetDecimal(effSettings, "Op.MinGrossMarginWarningPercent");
            var costOverrunWarnRatio = TenantSettingsDefaults.GetDecimal(effSettings, "Op.CostOverrunWarningPercent") / 100m;
            var techOverloadWarnPct = TenantSettingsDefaults.GetDecimal(effSettings, "Op.TechOverloadWarningPercent");

            var equipment = await context.Equipment
                .AsNoTracking()
                .Where(e => e.TenantId == tenantId && e.Status != EquipmentStatus.Decommissioned)
                .ToListAsync();

            var allJobs = await context.JobCards
                .AsNoTracking()
                .Include(j => j.Equipment)
                .Include(j => j.Customer)
                .Include(j => j.JobType)
                .Include(j => j.AssignedTechnician)
                .Include(j => j.WorkshopBay)
                .Include(j => j.JobTasks)
                .Where(j => j.TenantId == tenantId)
                .ToListAsync();

            var maintenancePlans = await context.MaintenancePlans
                .AsNoTracking()
                .Include(m => m.Equipment)
                .Where(m => m.TenantId == tenantId && m.IsActive)
                .ToListAsync();

            var componentHistory = await context.ComponentHistoryRecords
                .AsNoTracking()
                .Include(c => c.Equipment)
                .Where(c => c.TenantId == tenantId && c.EventDate >= windowStart)
                .ToListAsync();

            var downtimes = await context.DowntimeEntries
                .AsNoTracking()
                .Include(d => d.DowntimeCategory)
                .Include(d => d.JobTask).ThenInclude(t => t!.JobCard)
                .Where(d => d.TenantId == tenantId && d.StartTime >= windowStart)
                .ToListAsync();

            var quotations = await context.Quotations
                .AsNoTracking()
                .Include(q => q.Customer)
                .Include(q => q.JobCard)
                .Where(q => q.TenantId == tenantId)
                .ToListAsync();

            var invoices = await context.Invoices
                .AsNoTracking()
                .Include(i => i.Customer)
                .Where(i => i.TenantId == tenantId && i.PaymentStatus != InvoicePaymentStatus.Cancelled)
                .ToListAsync();

            // Pull live scheduling & capacity intelligence (read-only)
            var planning = await _planningService.GetPlanningOverviewAsync(utcNow.AddDays(-1), utcNow.AddDays(13));

            var advisories = new List<OperationalAdvisoryDto>();
            int seq = 1;
            string NextId(string prefix) => $"{prefix}-{seq++:D3}";

            var openJobs = allJobs
                .Where(j => j.Status != JobStatus.Completed && j.Status != JobStatus.Cancelled)
                .ToList();

            var periodCompletedJobs = allJobs
                .Where(j => j.Status == JobStatus.Completed && (j.ActualEndDate ?? j.CreatedAt) >= windowStart)
                .ToList();

            // ═══════════════════════════════════════════════════════════════════════════
            // 1. PRODUCTION BOTTLENECKS (Parts, QC/Rework, Leading Downtime Categories)
            // ═══════════════════════════════════════════════════════════════════════════
            var materialBlocked = openJobs
                .Where(j => j.MaterialReadiness == MaterialReadinessStatus.AwaitingMaterials ||
                            j.MaterialReadiness == MaterialReadinessStatus.BlockedByProcurement ||
                            j.ProductionStage == JobProductionStage.AwaitingMaterials)
                .ToList();

            foreach (var job in materialBlocked.Take(6))
            {
                bool procBlocked = job.MaterialReadiness == MaterialReadinessStatus.BlockedByProcurement;
                advisories.Add(new OperationalAdvisoryDto
                {
                    Id = NextId("BTL"),
                    Category = "Bottlenecks",
                    Severity = procBlocked ? "critical" : "high",
                    Title = $"Material Bottleneck on Job #{job.JobNumber}",
                    Summary = $"{job.Equipment?.Name ?? "Asset"} is stalled in {job.ProductionStage} ({job.MaterialReadiness}). Execution cannot proceed reliably until required parts are reserved or received.",
                    RecommendedAction = procBlocked
                        ? "Expedite open Purchase Requisitions / Purchase Orders in Procurement or evaluate alternate suppliers."
                        : "Review required parts on the Job Card Execution panel and reserve available stock or raise a requisition.",
                    MetricBadge = procBlocked ? "Procurement Blocked" : "Awaiting Parts",
                    TargetRoute = $"/dashboard/jobs/{job.Id}",
                    TargetLabel = "Open Job",
                    EntityType = "JobCard",
                    EntityId = job.Id
                });
            }

            var qcOrRework = openJobs
                .Where(j => j.ProductionStage == JobProductionStage.ReworkRequired ||
                            j.ProductionStage == JobProductionStage.AwaitingQualityInspection)
                .ToList();

            foreach (var job in qcOrRework.Take(5))
            {
                bool rework = job.ProductionStage == JobProductionStage.ReworkRequired;
                advisories.Add(new OperationalAdvisoryDto
                {
                    Id = NextId("QCB"),
                    Category = "Bottlenecks",
                    Severity = rework ? "high" : "medium",
                    Title = rework
                        ? $"Rework Required on Job #{job.JobNumber}"
                        : $"Quality Inspection Queue: Job #{job.JobNumber}",
                    Summary = rework
                        ? $"{job.Equipment?.Name ?? "Asset"} failed quality verification and requires corrective rework before release."
                        : $"{job.Equipment?.Name ?? "Asset"} has completed execution and is waiting for supervisor QC verification & sign-off.",
                    RecommendedAction = rework
                        ? "Assign a senior specialist to resolve open rework defects and re-run quality inspection."
                        : "Schedule supervisor QC inspection in the Job Card Quality & Release tab to avoid bay congestion.",
                    MetricBadge = rework ? "Rework Active" : "Awaiting QC",
                    TargetRoute = $"/dashboard/jobs/{job.Id}",
                    TargetLabel = "Review QC",
                    EntityType = "JobCard",
                    EntityId = job.Id
                });
            }

            var totalDowntimeMin = downtimes.Sum(d => d.DurationMinutes);
            if (totalDowntimeMin >= 60)
            {
                var topDt = downtimes
                    .GroupBy(d => d.DowntimeCategory?.Name ?? d.ResponsibilityArea.ToString())
                    .Select(g => new { Name = g.Key, Minutes = g.Sum(x => x.DurationMinutes), Count = g.Count() })
                    .OrderByDescending(g => g.Minutes)
                    .FirstOrDefault();

                if (topDt != null)
                {
                    var pct = Math.Round((double)topDt.Minutes / totalDowntimeMin * 100.0, 1);
                    advisories.Add(new OperationalAdvisoryDto
                    {
                        Id = NextId("DTB"),
                        Category = "Bottlenecks",
                        Severity = pct >= 40 ? "high" : "medium",
                        Title = $"Primary Shop-Floor Delay Driver: {topDt.Name}",
                        Summary = $"{topDt.Name} accounted for {Math.Round(topDt.Minutes / 60.0, 1):N1}h across {topDt.Count} logged downtime events ({pct:N1}% of all workshop downtime in the last {clampedDays}d).",
                        RecommendedAction = "Audit root causes of this delay category in the Downtime Log and tighten handoff SLAs with the responsible operational area.",
                        MetricBadge = $"{Math.Round(topDt.Minutes / 60.0, 1):N1}h ({pct:N0}%)",
                        TargetRoute = "/dashboard/downtime",
                        TargetLabel = "Downtime Log",
                        EntityType = "Downtime"
                    });
                }
            }

            // ═══════════════════════════════════════════════════════════════════════════
            // 2. SCHEDULING CONFLICTS, TECHNICIAN OVERLOAD & ALTERNATIVE SCHEDULE SUGGESTIONS
            // ═══════════════════════════════════════════════════════════════════════════
            foreach (var conflict in planning.Conflicts.Take(10))
            {
                string rec = conflict.Code switch
                {
                    "TECHNICIAN_OVERLAP" => "Reassign one overlapping job to an available technician with matching skills or stagger the scheduled start time on the Planning Board.",
                    "BAY_CAPACITY_EXCEEDED" => "Move one conflicting job to an open workshop bay of matching type or shift its schedule window.",
                    "SAFETY_GATE_UNMET" => "Issue and activate the required Permit-to-Work / LOTO clearance in Safety & Compliance prior to starting work.",
                    "MATERIAL_NOT_READY" => "Hold bay release until parts are issued or reassign the bay slot to a material-ready job.",
                    "TECHNICIAN_OVERBOOKED" => "Redistribute tasks across lower-utilized crew members or adjust planned completion windows.",
                    _ => "Review resource allocation and schedule dates in the Production Planning Board."
                };

                advisories.Add(new OperationalAdvisoryDto
                {
                    Id = NextId("SCH"),
                    Category = "Schedule & Capacity",
                    Severity = conflict.Severity == "critical" ? "critical" : "high",
                    Title = conflict.Title,
                    Summary = conflict.Message,
                    RecommendedAction = rec,
                    MetricBadge = conflict.Code.Replace('_', ' '),
                    TargetRoute = conflict.JobCardId.HasValue ? "/dashboard/planning" : "/dashboard/planning",
                    TargetLabel = "Open Planner",
                    EntityType = "JobCard",
                    EntityId = conflict.JobCardId
                });
            }

            foreach (var tech in planning.Technicians.Where(t => t.IsOvercommitted || t.UtilizationPercent >= techOverloadWarnPct))
            {
                bool overloaded = tech.IsOvercommitted || tech.UtilizationPercent > 100m;
                advisories.Add(new OperationalAdvisoryDto
                {
                    Id = NextId("CAP"),
                    Category = "Schedule & Capacity",
                    Severity = overloaded ? "critical" : "high",
                    Title = overloaded
                        ? $"Technician Overloaded: {tech.TechnicianName}"
                        : $"High Technician Load: {tech.TechnicianName}",
                    Summary = $"{tech.TechnicianName} is scheduled for {tech.ScheduledHours:N1}h against {tech.WindowCapacityHours:N1}h available shift capacity ({tech.UtilizationPercent:N0}%) across {tech.ActiveJobsCount} active job(s).",
                    RecommendedAction = "Rebalance secondary tasks to technicians under 75% utilization or extend scheduled completion dates to preserve quality.",
                    MetricBadge = $"{tech.UtilizationPercent:N0}% Load",
                    TargetRoute = "/dashboard/planning",
                    TargetLabel = "Capacity View",
                    EntityType = "Technician"
                });
            }

            // Build read-only Alternative Schedule Suggestions for conflicted or unscheduled jobs
            var scheduleSuggestions = BuildAlternativeScheduleSuggestions(planning, openJobs, utcNow);

            // ═══════════════════════════════════════════════════════════════════════════
            // 3. JOBS AT RISK OF DELAY & COMPLETION FORECASTS
            // ═══════════════════════════════════════════════════════════════════════════
            var techCapLookup = planning.Technicians.ToDictionary(t => t.TechnicianId, t => t.DailyCapacityHours > 0 ? t.DailyCapacityHours : 8m);
            var forecasts = BuildCompletionForecasts(openJobs, techCapLookup, utcNow);

            foreach (var fc in forecasts.Where(f => f.RiskLevel == "critical" || f.RiskLevel == "high").Take(8))
            {
                advisories.Add(new OperationalAdvisoryDto
                {
                    Id = NextId("DLY"),
                    Category = "Delay Risk",
                    Severity = fc.RiskLevel == "critical" ? "critical" : "high",
                    Title = $"Delay Risk on Job #{fc.JobNumber} ({fc.EquipmentName})",
                    Summary = $"Projected completion {fc.ProjectedCompletionDate:dd MMM yyyy} with {fc.RemainingHours:N1}h remaining ({fc.ProgressPercent}% done). Risk drivers: {string.Join("; ", fc.RiskFactors)}.",
                    RecommendedAction = fc.ProjectedSlipHours > 0
                        ? $"Allocate additional technician support or proactively communicate an updated ETA (+{Math.Round(fc.ProjectedSlipHours / 24.0, 1):N1}d slip) to {fc.CustomerName}."
                        : "Confirm technician allocation and resolve blockers early to protect the target completion date.",
                    MetricBadge = fc.ProjectedSlipHours > 0
                        ? $"+{Math.Round(fc.ProjectedSlipHours, 0):N0}h Slip"
                        : $"{fc.ProgressPercent}% Done",
                    TargetRoute = $"/dashboard/jobs/{fc.JobCardId}",
                    TargetLabel = "Inspect Job",
                    EntityType = "JobCard",
                    EntityId = fc.JobCardId
                });
            }

            // ═══════════════════════════════════════════════════════════════════════════
            // 4. RECURRING EQUIPMENT FAILURES & OVERDUE PREVENTIVE MAINTENANCE
            // ═══════════════════════════════════════════════════════════════════════════
            var breakdownsByAsset = allJobs
                .Where(j => j.EquipmentId.HasValue &&
                            j.CreatedAt >= windowStart &&
                            j.Status != JobStatus.Cancelled &&
                            j.JobType != null &&
                            (j.JobType.Category == JobTypeCategory.BreakdownRepair ||
                             j.JobType.Category == JobTypeCategory.CorrectiveMaintenance))
                .GroupBy(j => j.EquipmentId!.Value)
                .Where(g => g.Count() >= 2)
                .ToList();

            foreach (var grp in breakdownsByAsset)
            {
                var eq = equipment.FirstOrDefault(e => e.Id == grp.Key) ?? grp.First().Equipment;
                var totalAssetCost = grp.Sum(j => j.TotalCost);
                advisories.Add(new OperationalAdvisoryDto
                {
                    Id = NextId("REL"),
                    Category = "Fleet Reliability",
                    Severity = grp.Count() >= 3 ? "critical" : "high",
                    Title = $"Recurring Breakdowns: {eq?.FleetNumber ?? $"EQ-{grp.Key}"} — {eq?.Name ?? "Asset"}",
                    Summary = $"Recorded {grp.Count()} breakdown/corrective jobs in the last {clampedDays} days (cumulative job cost {currencyCode} {totalAssetCost:N0}). Pattern indicates an unresolved systemic defect or overdue overhaul.",
                    RecommendedAction = "Inspect component failure lineage in the Equipment 360° Dossier and consider scheduling a targeted root-cause overhaul or tightening PM intervals.",
                    MetricBadge = $"{grp.Count()} Breakdowns",
                    TargetRoute = $"/dashboard/assets/{grp.Key}",
                    TargetLabel = "Asset 360°",
                    EntityType = "Equipment",
                    EntityId = grp.Key
                });
            }

            var repeatedCompEvents = componentHistory
                .Where(c => c.EventType == ComponentEventType.Replaced || c.EventType == ComponentEventType.Repaired || c.EventType == ComponentEventType.Overhauled)
                .GroupBy(c => c.EquipmentId)
                .Where(g => g.Count() >= 2)
                .ToList();

            foreach (var grp in repeatedCompEvents)
            {
                if (breakdownsByAsset.Any(b => b.Key == grp.Key)) continue; // Avoid duplicating asset alert
                var eq = equipment.FirstOrDefault(e => e.Id == grp.Key) ?? grp.First().Equipment;
                advisories.Add(new OperationalAdvisoryDto
                {
                    Id = NextId("CMP"),
                    Category = "Fleet Reliability",
                    Severity = "medium",
                    Title = $"Repeated Component Interventions: {eq?.Name ?? $"Asset #{grp.Key}"}",
                    Summary = $"{grp.Count()} component repair/replacement events recorded within {clampedDays} days. Repeated interventions elevate unplanned downtime exposure.",
                    RecommendedAction = "Review physical component unit history and oil/inspection diagnostics in the Equipment 360° Dossier.",
                    MetricBadge = $"{grp.Count()} Comp. Events",
                    TargetRoute = $"/dashboard/assets/{grp.Key}",
                    TargetLabel = "Asset 360°",
                    EntityType = "Equipment",
                    EntityId = grp.Key
                });
            }

            foreach (var plan in maintenancePlans)
            {
                var eq = plan.Equipment;
                if (eq == null) continue;

                bool overdueByHours = plan.NextDueHours.HasValue && eq.CurrentOperatingHours >= plan.NextDueHours.Value;
                bool overdueByDate = plan.NextDueDate.HasValue && plan.NextDueDate.Value <= utcNow;

                if (overdueByHours || overdueByDate)
                {
                    var detail = overdueByHours
                        ? $"Meter at {eq.CurrentOperatingHours:N0}h vs due at {plan.NextDueHours:N0}h (+{(eq.CurrentOperatingHours - plan.NextDueHours!.Value):N0}h overdue)"
                        : $"Calendar due date {plan.NextDueDate:dd MMM yyyy} has passed";

                    advisories.Add(new OperationalAdvisoryDto
                    {
                        Id = NextId("PMO"),
                        Category = "Fleet Reliability",
                        Severity = plan.ActiveJobCardId.HasValue ? "medium" : "high",
                        Title = $"Overdue PM Plan: {plan.Name} ({eq.FleetNumber ?? eq.Name})",
                        Summary = $"{detail}. {(plan.ActiveJobCardId.HasValue ? "A linked PM Job Card is already open — expedite execution." : "No active PM Job Card has been generated yet.")}",
                        RecommendedAction = plan.ActiveJobCardId.HasValue
                            ? "Prioritize the active PM Job Card on the Planning Board."
                            : "Open the Equipment 360° Dossier Preventive Maintenance tab to generate a PM Job Card.",
                        MetricBadge = plan.ActiveJobCardId.HasValue ? "PM Job Open" : "PM Overdue",
                        TargetRoute = $"/dashboard/assets/{eq.Id}",
                        TargetLabel = "Open PM Plan",
                        EntityType = "MaintenancePlan",
                        EntityId = plan.Id
                    });
                }
            }

            // ═══════════════════════════════════════════════════════════════════════════
            // 5. UNUSUAL JOB COST VARIATIONS & MARGIN EROSION
            // ═══════════════════════════════════════════════════════════════════════════
            var acceptedQuoteByJob = quotations
                .Where(q => q.Status == QuotationStatus.Accepted && q.JobCardId.HasValue)
                .GroupBy(q => q.JobCardId!.Value)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.VersionNumber).First());

            foreach (var job in allJobs.Where(j => j.Status != JobStatus.Cancelled && j.CreatedAt >= windowStart))
            {
                acceptedQuoteByJob.TryGetValue(job.Id, out var acceptedQ);
                decimal quotedSubtotal = acceptedQ?.Subtotal ?? 0m;

                // Flag cost overrun against configured tenant threshold (default 90% of quoted subtotal)
                if (quotedSubtotal > 0m && job.TotalCost > quotedSubtotal * costOverrunWarnRatio)
                {
                    var costRatioPct = Math.Round(job.TotalCost / quotedSubtotal * 100m, 1);
                    bool lossMaking = job.TotalCost > quotedSubtotal;
                    advisories.Add(new OperationalAdvisoryDto
                    {
                        Id = NextId("CST"),
                        Category = "Cost Variance",
                        Severity = lossMaking ? "critical" : "high",
                        Title = lossMaking
                            ? $"Cost Exceeds Quoted Value on Job #{job.JobNumber}"
                            : $"Tight Cost Variance on Job #{job.JobNumber}",
                        Summary = $"Actual job cost ({currencyCode} {job.TotalCost:N0}) is {costRatioPct:N1}% of accepted quotation subtotal ({currencyCode} {quotedSubtotal:N0}) for {job.Equipment?.Name ?? "Asset"}.",
                        RecommendedAction = "Review labour hours, direct purchases, and parts issued in Job Costing; issue a variation/additional-work quotation if scope expanded.",
                        MetricBadge = $"{costRatioPct:N0}% of Quote",
                        TargetRoute = $"/dashboard/jobs/{job.Id}",
                        TargetLabel = "Cost Breakdown",
                        EntityType = "JobCard",
                        EntityId = job.Id
                    });
                }
                else if (job.Status == JobStatus.Completed && job.InvoiceAmount > 0m && job.ProfitMarginPercent < minMarginWarnPct)
                {
                    advisories.Add(new OperationalAdvisoryDto
                    {
                        Id = NextId("MRG"),
                        Category = "Cost Variance",
                        Severity = job.ProfitMarginPercent < 0m ? "critical" : "medium",
                        Title = $"Low Gross Margin on Job #{job.JobNumber}",
                        Summary = $"Completed job invoiced {currencyCode} {job.InvoiceAmount:N0} against {currencyCode} {job.TotalCost:N0} cost ({job.ProfitMarginPercent:N1}% margin, below {minMarginWarnPct:N0}% configured threshold).",
                        RecommendedAction = "Audit labour productivity, rework overhead, and parts markup rules in the Finance Job Costing report.",
                        MetricBadge = $"{job.ProfitMarginPercent:N1}% Margin",
                        TargetRoute = "/dashboard/finance",
                        TargetLabel = "Job Costing",
                        EntityType = "JobCard",
                        EntityId = job.Id
                    });
                }
                else if (job.Status == JobStatus.Completed && job.TotalCost > 0m && job.InvoiceAmount == 0m &&
                         !invoices.Any(i => i.JobCardId == job.Id))
                {
                    advisories.Add(new OperationalAdvisoryDto
                    {
                        Id = NextId("UNB"),
                        Category = "Cost Variance",
                        Severity = "medium",
                        Title = $"Unbilled Completed Job #{job.JobNumber}",
                        Summary = $"Job #{job.JobNumber} ({job.Equipment?.Name ?? "Asset"}) is Completed with {currencyCode} {job.TotalCost:N0} recorded workshop cost and no customer invoice issued.",
                        RecommendedAction = "Verify whether this job is internal/warranty or generate the final customer invoice in Finance Hub.",
                        MetricBadge = $"{currencyCode} {job.TotalCost:N0} Unbilled",
                        TargetRoute = "/dashboard/finance",
                        TargetLabel = "Billing Hub",
                        EntityType = "JobCard",
                        EntityId = job.Id
                    });
                }
            }

            // ═══════════════════════════════════════════════════════════════════════════
            // 6. COMMERCIAL & RECEIVABLES RISKS
            // ═══════════════════════════════════════════════════════════════════════════
            var overdueInvoices = invoices
                .Where(i => i.Balance > 0m && i.DueDate.HasValue && i.DueDate.Value < utcNow)
                .OrderByDescending(i => i.Balance)
                .ToList();

            if (overdueInvoices.Any())
            {
                var overdueSum = overdueInvoices.Sum(i => i.Balance);
                advisories.Add(new OperationalAdvisoryDto
                {
                    Id = NextId("ARV"),
                    Category = "Commercial",
                    Severity = overdueSum > 10000m ? "high" : "medium",
                    Title = $"{overdueInvoices.Count} Overdue Customer Invoice(s)",
                    Summary = $"Total overdue accounts receivable stands at {currencyCode} {overdueSum:N2} across {overdueInvoices.Count} invoice(s). Largest exposure: {overdueInvoices[0].InvoiceNumber} ({overdueInvoices[0].Customer?.Name ?? "Customer"}, {currencyCode} {overdueInvoices[0].Balance:N2}).",
                    RecommendedAction = "Follow up using Customer Account Statements in Finance Hub and verify commercial clearance before releasing new equipment.",
                    MetricBadge = $"{currencyCode} {overdueSum:N0} Overdue",
                    TargetRoute = "/dashboard/finance",
                    TargetLabel = "Receivables",
                    EntityType = "Invoice",
                    EntityId = overdueInvoices[0].Id
                });
            }

            var expiringQuotes = quotations
                .Where(q => (q.Status == QuotationStatus.Sent || q.Status == QuotationStatus.PendingInternalApproval) &&
                            q.ExpiryDate <= utcNow.AddDays(7))
                .OrderBy(q => q.ExpiryDate)
                .ToList();

            foreach (var q in expiringQuotes.Take(4))
            {
                bool alreadyExpired = q.ExpiryDate < utcNow;
                advisories.Add(new OperationalAdvisoryDto
                {
                    Id = NextId("QTE"),
                    Category = "Commercial",
                    Severity = alreadyExpired ? "high" : "medium",
                    Title = alreadyExpired
                        ? $"Expired Quotation #{q.QuotationNumber} ({q.Customer?.Name ?? "Customer"})"
                        : $"Quotation #{q.QuotationNumber} Expiring Soon",
                    Summary = $"Quotation valued at {currencyCode} {q.Total:N2} (v{q.VersionNumber}, status: {q.Status}) {(alreadyExpired ? "expired on" : "expires on")} {q.ExpiryDate:dd MMM yyyy}.",
                    RecommendedAction = alreadyExpired
                        ? "Create a revised quotation version if customer still intends to proceed, or archive/reject to keep pipeline clean."
                        : "Follow up with internal approvers or the customer before validity lapses.",
                    MetricBadge = alreadyExpired ? "Expired" : $"{currencyCode} {q.Total:N0}",
                    TargetRoute = "/dashboard/finance",
                    TargetLabel = "Quotations",
                    EntityType = "Quotation",
                    EntityId = q.Id
                });
            }

            var acceptedWithoutInvoice = quotations
                .Where(q => q.Status == QuotationStatus.Accepted &&
                            !invoices.Any(i => i.QuotationId == q.Id || i.JobCardId == q.JobCardId))
                .ToList();

            foreach (var q in acceptedWithoutInvoice.Take(3))
            {
                advisories.Add(new OperationalAdvisoryDto
                {
                    Id = NextId("DEP"),
                    Category = "Commercial",
                    Severity = "info",
                    Title = $"Accepted Quote #{q.QuotationNumber} Ready for Deposit / Progress Billing",
                    Summary = $"Quotation #{q.QuotationNumber} ({currencyCode} {q.Total:N2}) for {q.Customer?.Name ?? "Customer"} is accepted for production with no deposit or progress invoice issued yet.",
                    RecommendedAction = "Consider issuing a deposit invoice in Finance Hub → Quotations if required by customer payment terms.",
                    MetricBadge = $"{currencyCode} {q.Total:N0} Accepted",
                    TargetRoute = "/dashboard/finance",
                    TargetLabel = "Issue Deposit",
                    EntityType = "Quotation",
                    EntityId = q.Id
                });
            }

            // Sort advisories by severity rank (critical -> high -> medium -> info)
            int SevRank(string s) => s switch { "critical" => 0, "high" => 1, "medium" => 2, _ => 3 };
            advisories = advisories.OrderBy(a => SevRank(a.Severity)).ThenBy(a => a.Category).ToList();

            // ═══════════════════════════════════════════════════════════════════════════
            // 7. EXECUTIVE MANAGEMENT SUMMARY (5 CORE MANAGEMENT QUESTIONS)
            // ═══════════════════════════════════════════════════════════════════════════
            var brief = BuildExecutiveManagementBrief(
                tenant?.Name ?? "Workshop Organization",
                currencyCode,
                clampedDays,
                utcNow,
                equipment,
                allJobs,
                openJobs,
                periodCompletedJobs,
                planning,
                invoices,
                quotations,
                downtimes,
                advisories);

            return new OperationalAdvisoryReportDto
            {
                GeneratedAtUtc = utcNow,
                WindowDays = clampedDays,
                IsReadOnlyAdvisory = true,
                TotalAdvisories = advisories.Count,
                CriticalCount = advisories.Count(a => a.Severity == "critical"),
                HighCount = advisories.Count(a => a.Severity == "high"),
                MediumCount = advisories.Count(a => a.Severity == "medium"),
                InfoCount = advisories.Count(a => a.Severity == "info"),
                CategoryCounts = advisories
                    .GroupBy(a => a.Category)
                    .ToDictionary(g => g.Key, g => g.Count()),
                Advisories = advisories,
                ScheduleSuggestions = scheduleSuggestions,
                CompletionForecasts = forecasts,
                ExecutiveBrief = brief
            };
        }

        private List<ScheduleSuggestionDto> BuildAlternativeScheduleSuggestions(
            ProductionPlanningOverviewDto planning,
            List<JobCard> openJobs,
            DateTime utcNow)
        {
            var suggestions = new List<ScheduleSuggestionDto>();
            var jobLookup = openJobs.ToDictionary(j => j.Id);

            // Candidate jobs: jobs with active planning conflicts OR unscheduled open jobs
            var candidateJobs = planning.Jobs
                .Where(j => j.Status != (int)JobStatus.Completed && j.Status != (int)JobStatus.Cancelled)
                .Where(j => j.ConflictCodes.Any() || !j.ScheduledStartDate.HasValue || !j.WorkshopBayId.HasValue)
                .OrderByDescending(j => j.ConflictCodes.Count)
                .ThenByDescending(j => j.Priority)
                .Take(10)
                .ToList();

            var availableBays = planning.Bays
                .OrderBy(b => b.HasCapacityConflict ? 1 : 0)
                .ThenBy(b => b.CapacityUnits > 0 ? (double)b.ActiveJobsCount / b.CapacityUnits : 99)
                .ThenBy(b => b.ScheduledHoursInWindow)
                .ToList();

            var rankedTechs = planning.Technicians
                .OrderBy(t => t.UtilizationPercent)
                .ThenBy(t => t.ActiveJobsCount)
                .ToList();

            foreach (var pj in candidateJobs)
            {
                jobLookup.TryGetValue(pj.Id, out var fullJob);
                var requiredSkills = fullJob?.JobTasks
                    .Where(t => !string.IsNullOrWhiteSpace(t.RequiredSkill))
                    .Select(t => t.RequiredSkill!.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList() ?? new List<string>();

                // Pick best bay (avoid current conflicted bay if BAY_CAPACITY_EXCEEDED)
                var bayConflict = pj.ConflictCodes.Contains("BAY_CAPACITY_EXCEEDED");
                var bestBay = availableBays.FirstOrDefault(b => (!bayConflict || b.Id != pj.WorkshopBayId) && b.ActiveJobsCount < b.CapacityUnits)
                              ?? availableBays.FirstOrDefault(b => !bayConflict || b.Id != pj.WorkshopBayId)
                              ?? availableBays.FirstOrDefault();

                // Pick best technician (skill match under 90% load preferred, else lowest load)
                var techConflict = pj.ConflictCodes.Contains("TECHNICIAN_OVERLAP") || pj.ConflictCodes.Contains("TECHNICIAN_OVERBOOKED");
                TechnicianCapacityRowDto? bestTech = null;
                bool skillMatched = false;

                if (requiredSkills.Any())
                {
                    bestTech = rankedTechs.FirstOrDefault(t =>
                        (!techConflict || t.TechnicianId != pj.AssignedTechnicianId) &&
                        t.UtilizationPercent < 95m &&
                        t.Skills.Any(s => requiredSkills.Any(rs => s.SkillName.Contains(rs, StringComparison.OrdinalIgnoreCase))));
                    if (bestTech != null) skillMatched = true;
                }

                bestTech ??= rankedTechs.FirstOrDefault(t => (!techConflict || t.TechnicianId != pj.AssignedTechnicianId) && t.UtilizationPercent < 95m)
                            ?? rankedTechs.FirstOrDefault();

                // Compute recommended non-overlapping window
                var estHours = Math.Max(4m, pj.EstimatedLaborHours > 0 ? pj.EstimatedLaborHours : 8m);
                var dailyHours = bestTech?.DailyCapacityHours > 0 ? bestTech.DailyCapacityHours : 8m;
                var durationDays = Math.Max(1, (int)Math.Ceiling(estHours / dailyHours));
                var startUtc = pj.ScheduledStartDate.HasValue && pj.ScheduledStartDate.Value > utcNow && !pj.ConflictCodes.Any()
                    ? pj.ScheduledStartDate.Value
                    : utcNow.Date.AddDays(1).AddHours(7.5);
                if (techConflict || bayConflict)
                {
                    startUtc = utcNow.Date.AddDays(2).AddHours(7.5);
                }
                var endUtc = startUtc.AddDays(durationDays);

                var prereqs = new List<string>();
                if (pj.RequiresSafetyPermit && !pj.SafetyGateCleared)
                    prereqs.Add("Activate Permit-to-Work / LOTO before start");
                if (pj.MaterialReadiness == MaterialReadinessStatus.AwaitingMaterials ||
                    pj.MaterialReadiness == MaterialReadinessStatus.BlockedByProcurement)
                    prereqs.Add("Confirm required parts availability");

                var issueText = pj.ConflictCodes.Any()
                    ? string.Join(", ", pj.ConflictCodes.Select(c => c.Replace('_', ' ')))
                    : (!pj.ScheduledStartDate.HasValue ? "Unscheduled backlog job" : "No workshop bay assigned");

                var rationaleParts = new List<string>();
                if (bestBay != null)
                    rationaleParts.Add($"Bay {bestBay.Code} ({bestBay.BayType}) has capacity ({bestBay.ActiveJobsCount}/{bestBay.CapacityUnits} active)");
                if (bestTech != null)
                    rationaleParts.Add(skillMatched
                        ? $"{bestTech.TechnicianName} matches required skill ({string.Join("/", requiredSkills)}) at {bestTech.UtilizationPercent:N0}% load"
                        : $"{bestTech.TechnicianName} has lowest shift load ({bestTech.UtilizationPercent:N0}%)");

                suggestions.Add(new ScheduleSuggestionDto
                {
                    JobCardId = pj.Id,
                    JobNumber = pj.JobNumber,
                    EquipmentName = pj.EquipmentName,
                    IssueSummary = issueText,
                    CurrentBayCode = pj.WorkshopBayCode,
                    CurrentTechnicianName = pj.AssignedTechnicianName,
                    SuggestedBayId = bestBay?.Id,
                    SuggestedBayCode = bestBay?.Code,
                    SuggestedBayName = bestBay?.Name,
                    SuggestedTechnicianId = bestTech?.TechnicianId,
                    SuggestedTechnicianName = bestTech?.TechnicianName,
                    SuggestedTechnicianUtilizationPct = bestTech?.UtilizationPercent,
                    SuggestedStartUtc = startUtc,
                    SuggestedEndUtc = endUtc,
                    PrerequisiteAction = prereqs.Any() ? string.Join(" · ", prereqs) : null,
                    Rationale = rationaleParts.Any() ? string.Join("; ", rationaleParts) + "." : "Review schedule slots on the Planning Board.",
                    TargetRoute = "/dashboard/planning"
                });
            }

            return suggestions;
        }

        private List<JobCompletionForecastDto> BuildCompletionForecasts(
            List<JobCard> openJobs,
            Dictionary<string, decimal> techCapLookup,
            DateTime utcNow)
        {
            var list = new List<JobCompletionForecastDto>();

            foreach (var job in openJobs)
            {
                var tasks = job.JobTasks?.ToList() ?? new List<JobTask>();
                int totalTasks = tasks.Count;
                int completedTasks = tasks.Count(t => t.IsCompleted || t.TaskStatus == JobTaskStatus.Completed);
                int progressPct = totalTasks > 0
                    ? (int)Math.Round(completedTasks * 100.0 / totalTasks)
                    : (job.Status == JobStatus.InProgress ? 35 : 0);

                decimal remainingHrs;
                if (totalTasks > 0)
                {
                    var remMin = tasks
                        .Where(t => !t.IsCompleted && t.TaskStatus != JobTaskStatus.Completed)
                        .Sum(t => Math.Max(30, t.EstimatedDurationMinutes - t.ActualDurationMinutes));
                    remainingHrs = Math.Round(remMin / 60m, 1);
                }
                else
                {
                    var loggedHrs = tasks.Sum(t => t.ActualDurationMinutes) / 60m;
                    remainingHrs = Math.Round(Math.Max(2m, (job.EstimatedLaborHours > 0 ? job.EstimatedLaborHours : 8m) - loggedHrs), 1);
                }

                decimal dailyCap = (!string.IsNullOrEmpty(job.AssignedTechnicianId) && techCapLookup.TryGetValue(job.AssignedTechnicianId, out var cap))
                    ? cap
                    : 8m;

                // Convert work hours to calendar hours (~1.4x factor for shifts/weekends) plus stage delay buffer
                double bufferHours = 0;
                var riskFactors = new List<string>();

                if (job.MaterialReadiness == MaterialReadinessStatus.BlockedByProcurement)
                {
                    bufferHours += 48;
                    riskFactors.Add("Blocked by procurement");
                }
                else if (job.MaterialReadiness == MaterialReadinessStatus.AwaitingMaterials ||
                         job.ProductionStage == JobProductionStage.AwaitingMaterials)
                {
                    bufferHours += 24;
                    riskFactors.Add("Awaiting materials");
                }

                if (job.ProductionStage == JobProductionStage.ReworkRequired)
                {
                    bufferHours += 12;
                    riskFactors.Add("QC rework required");
                }
                else if (job.ProductionStage == JobProductionStage.AwaitingQualityInspection)
                {
                    bufferHours += 4;
                    riskFactors.Add("Pending QC inspection");
                }

                if (string.IsNullOrEmpty(job.AssignedTechnicianId))
                {
                    bufferHours += 8;
                    riskFactors.Add("No lead technician assigned");
                }

                if (!job.ScheduledStartDate.HasValue)
                {
                    riskFactors.Add("Unscheduled in planner");
                }

                var workDaysNeeded = (double)(remainingHrs / Math.Max(1m, dailyCap));
                var baselineStart = job.ScheduledStartDate.HasValue && job.ScheduledStartDate.Value > utcNow
                    ? job.ScheduledStartDate.Value
                    : utcNow;

                var projectedEnd = baselineStart
                    .AddHours(workDaysNeeded * 24.0 * 1.15)
                    .AddHours(bufferHours);

                var targetDate = job.RequiredCompletionDate ?? job.ScheduledEndDate;
                double slipHours = targetDate.HasValue
                    ? Math.Round((projectedEnd - targetDate.Value).TotalHours, 1)
                    : 0;

                if (targetDate.HasValue && targetDate.Value < utcNow)
                {
                    riskFactors.Insert(0, $"Past due date ({targetDate.Value:dd MMM})");
                }
                else if (slipHours > 4)
                {
                    riskFactors.Insert(0, $"Projected +{Math.Round(slipHours / 24.0, 1):N1}d slip vs target");
                }

                string riskLevel;
                if ((targetDate.HasValue && targetDate.Value < utcNow) || slipHours >= 24)
                    riskLevel = "critical";
                else if (slipHours > 4 || (targetDate.HasValue && targetDate.Value <= utcNow.AddHours(48) && progressPct < 50))
                    riskLevel = "high";
                else if (riskFactors.Any())
                    riskLevel = "medium";
                else
                    riskLevel = "on-track";

                if (!riskFactors.Any()) riskFactors.Add("Tracking within planned schedule");

                var techName = job.AssignedTechnician != null
                    ? $"{job.AssignedTechnician.FirstName} {job.AssignedTechnician.LastName}".Trim()
                    : "Unassigned";

                list.Add(new JobCompletionForecastDto
                {
                    JobCardId = job.Id,
                    JobNumber = job.JobNumber ?? $"#{job.Id}",
                    EquipmentName = job.Equipment?.Name ?? "Asset",
                    CustomerName = job.Customer?.Name ?? "Internal Fleet",
                    Status = job.Status.ToString(),
                    ProductionStage = job.ProductionStage.ToString(),
                    AssignedTechnicianName = string.IsNullOrWhiteSpace(techName) ? "Unassigned" : techName,
                    ScheduledEndDate = job.ScheduledEndDate,
                    RequiredCompletionDate = job.RequiredCompletionDate,
                    ProjectedCompletionDate = projectedEnd,
                    RemainingHours = remainingHrs,
                    ProgressPercent = progressPct,
                    ProjectedSlipHours = Math.Max(0, slipHours),
                    RiskLevel = riskLevel,
                    RiskFactors = riskFactors,
                    TargetRoute = $"/dashboard/jobs/{job.Id}"
                });
            }

            int RiskRank(string r) => r switch { "critical" => 0, "high" => 1, "medium" => 2, _ => 3 };
            return list
                .OrderBy(f => RiskRank(f.RiskLevel))
                .ThenByDescending(f => f.ProjectedSlipHours)
                .ToList();
        }

        private ExecutiveManagementBriefDto BuildExecutiveManagementBrief(
            string tenantName,
            string currencyCode,
            int windowDays,
            DateTime utcNow,
            List<Equipment> equipment,
            List<JobCard> allJobs,
            List<JobCard> openJobs,
            List<JobCard> periodCompletedJobs,
            ProductionPlanningOverviewDto planning,
            List<Invoice> invoices,
            List<Quotation> quotations,
            List<DowntimeEntry> downtimes,
            List<OperationalAdvisoryDto> advisories)
        {
            var inWorkshopAssets = equipment.Count(e => e.Status == EquipmentStatus.InWorkshop || e.Status == EquipmentStatus.UnderOverhaul || e.Status == EquipmentStatus.AwaitingParts);
            var netInvoiced = invoices.Sum(i => Math.Max(0m, i.Total - i.CreditAppliedAmount));
            var cashCollected = invoices.Sum(i => i.AmountPaid);
            var openReceivables = invoices.Sum(i => i.Balance);
            var periodCost = periodCompletedJobs.Sum(j => j.TotalCost);
            var periodRevenue = periodCompletedJobs.Sum(j => j.InvoiceAmount);
            var periodMargin = periodRevenue > 0 ? Math.Round((periodRevenue - periodCost) / periodRevenue * 100m, 1) : 0m;
            var acceptedQuotesVal = quotations.Where(q => q.Status == QuotationStatus.Accepted).Sum(q => q.Total);
            var openPipelineVal = quotations.Where(q => q.Status == QuotationStatus.Sent || q.Status == QuotationStatus.PendingInternalApproval).Sum(q => q.Total);

            var avgTechUtil = planning.Technicians.Any()
                ? Math.Round(planning.Technicians.Average(t => t.UtilizationPercent), 1)
                : 0m;
            var totalDowntimeHrs = Math.Round(downtimes.Sum(d => d.DurationMinutes) / 60.0, 1);
            var onTimeCompleted = periodCompletedJobs.Count(j => !j.ScheduledEndDate.HasValue || (j.ActualEndDate ?? utcNow) <= j.ScheduledEndDate.Value);
            var onTimePct = periodCompletedJobs.Any() ? Math.Round(onTimeCompleted * 100.0 / periodCompletedJobs.Count, 1) : 100.0;

            var questions = new List<ExecutiveBriefQuestionDto>
            {
                new()
                {
                    QuestionNumber = 1,
                    Question = "What equipment and jobs are currently under our responsibility?",
                    HeadlineMetric = $"{equipment.Count} Active Assets · {openJobs.Count} Open Jobs",
                    Answer = $"{inWorkshopAssets} of {equipment.Count} active heavy equipment assets are currently in workshop care across {openJobs.Count} open job cards ({planning.Metrics.InProgressCount} in execution, {planning.Metrics.AwaitingPlanningCount} awaiting planning, {planning.Metrics.AwaitingQcOrReworkCount} in QC/rework).",
                    Tone = openJobs.Count > 0 ? "info" : "good"
                },
                new()
                {
                    QuestionNumber = 2,
                    Question = "What work needs to be performed?",
                    HeadlineMetric = $"{planning.Metrics.TotalBacklogHours:N1}h Production Backlog",
                    Answer = $"Open workshop backlog totals {planning.Metrics.TotalBacklogHours:N1} estimated labour hours: {planning.Metrics.ReadyForProductionCount} job(s) ready for production, {planning.Metrics.AwaitingPartsCount} blocked/awaiting parts, and {advisories.Count(a => a.Category == "Fleet Reliability")} reliability/PM advisory item(s).",
                    Tone = planning.Metrics.AwaitingPartsCount > 0 ? "warn" : "good"
                },
                new()
                {
                    QuestionNumber = 3,
                    Question = "How are we planning and executing that work?",
                    HeadlineMetric = $"{planning.Metrics.ActiveConflictsCount} Conflicts · {planning.Metrics.OverdueCount} Overdue",
                    Answer = $"Average scheduled technician capacity stands at {avgTechUtil:N1}% across {planning.Bays.Count} workshop bays. The planning engine detects {planning.Metrics.ActiveConflictsCount} active scheduling conflict(s) and {planning.Metrics.OverdueCount} overdue job(s) requiring supervisor intervention.",
                    Tone = (planning.Metrics.ActiveConflictsCount > 0 || planning.Metrics.OverdueCount > 0) ? "danger" : "good"
                },
                new()
                {
                    QuestionNumber = 4,
                    Question = "How much is that work costing and generating?",
                    HeadlineMetric = $"{currencyCode} {netInvoiced:N0} Net Billed · {currencyCode} {cashCollected:N0} Collected",
                    Answer = $"Net invoiced revenue is {currencyCode} {netInvoiced:N2} with {currencyCode} {cashCollected:N2} collected and {currencyCode} {openReceivables:N2} open receivables. Commercial pipeline holds {currencyCode} {acceptedQuotesVal:N0} accepted quotes and {currencyCode} {openPipelineVal:N0} pending approval/customer quotes; completed period margin averages {periodMargin:N1}%.",
                    Tone = openReceivables > netInvoiced * 0.6m && netInvoiced > 0 ? "warn" : "good"
                },
                new()
                {
                    QuestionNumber = 5,
                    Question = "How efficiently is the workshop operating?",
                    HeadlineMetric = $"{onTimePct:N0}% On-Time · {totalDowntimeHrs:N1}h Downtime",
                    Answer = $"Over the last {windowDays} days, the workshop completed {periodCompletedJobs.Count} job card(s) with {onTimePct:N1}% on-time adherence and {totalDowntimeHrs:N1}h total logged downtime. {advisories.Count(a => a.Severity == "critical")} critical advisory alert(s) currently require attention.",
                    Tone = advisories.Any(a => a.Severity == "critical") ? "danger" : (onTimePct >= 80 ? "good" : "warn")
                }
            };

            var sb = new StringBuilder();
            sb.AppendLine($"ANCHOR PRO — EXECUTIVE WORKSHOP MANAGEMENT BRIEF ({tenantName})");
            sb.AppendLine($"Period: Last {windowDays} Days | Generated: {utcNow:dd MMM yyyy HH:mm} UTC | Mode: Read-Only Advisory");
            sb.AppendLine(new string('-', 72));
            foreach (var q in questions)
            {
                sb.AppendLine($"{q.QuestionNumber}. {q.Question}");
                sb.AppendLine($"   [{q.HeadlineMetric}] {q.Answer}");
            }
            if (advisories.Any())
            {
                sb.AppendLine();
                sb.AppendLine($"TOP PRIORITY ADVISORIES ({advisories.Count} total):");
                foreach (var a in advisories.Take(5))
                {
                    sb.AppendLine($" - [{a.Severity.ToUpperInvariant()} | {a.Category}] {a.Title}: {a.RecommendedAction}");
                }
            }

            return new ExecutiveManagementBriefDto
            {
                PeriodLabel = $"Last {windowDays} Days",
                TenantName = tenantName,
                GeneratedAtUtc = utcNow,
                Questions = questions,
                PlainTextSummary = sb.ToString().TrimEnd()
            };
        }
    }
}
