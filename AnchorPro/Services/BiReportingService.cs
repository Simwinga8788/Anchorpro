using System.Text;
using AnchorPro.Data;
using AnchorPro.Data.Entities;
using AnchorPro.Data.Enums;
using AnchorPro.Data.Models;
using AnchorPro.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace AnchorPro.Services
{
    public class BiReportingService : IBiReportingService
    {
        private readonly IDbContextFactory<ApplicationDbContext> _factory;
        private readonly ICurrentTenantService _tenantService;

        public BiReportingService(
            IDbContextFactory<ApplicationDbContext> factory,
            ICurrentTenantService tenantService)
        {
            _factory = factory;
            _tenantService = tenantService;
        }

        private static string FormatUser(ApplicationUser? u)
        {
            if (u == null) return "Unassigned";
            var full = $"{u.FirstName} {u.LastName}".Trim();
            return string.IsNullOrWhiteSpace(full) ? (u.UserName ?? u.Email ?? u.Id) : full;
        }

        // ═══════════════════════════════════════════════════════════════════════
        // GLOBAL TENANT-ISOLATED SEARCH (Ctrl+K)
        // ═══════════════════════════════════════════════════════════════════════

        public async Task<GlobalSearchResponseDto> SearchAsync(string query, int maxPerGroup = 5)
        {
            var term = (query ?? string.Empty).Trim();
            var resp = new GlobalSearchResponseDto { Query = term };
            if (term.Length < 1) return resp;

            using var context = _factory.CreateDbContext();
            var pattern = $"%{term}%";

            var jobs = await context.JobCards
                .Include(j => j.Equipment)
                .AsNoTracking()
                .Where(j => EF.Functions.ILike(j.JobNumber, pattern) ||
                            EF.Functions.ILike(j.Description, pattern) ||
                            (j.Equipment != null && EF.Functions.ILike(j.Equipment.Name, pattern)))
                .OrderByDescending(j => j.CreatedAt)
                .Take(maxPerGroup)
                .ToListAsync();

            foreach (var j in jobs)
            {
                resp.Results.Add(new GlobalSearchItemDto
                {
                    EntityType = "JobCard",
                    Id = j.Id,
                    Title = $"Job #{j.JobNumber}",
                    Subtitle = $"{j.Equipment?.Name ?? "Asset"} · {j.Description}",
                    Badge = j.Status.ToString(),
                    Route = $"/dashboard/jobs/{j.Id}"
                });
            }

            var equipment = await context.Equipment
                .AsNoTracking()
                .Where(e => EF.Functions.ILike(e.Name, pattern) ||
                            (e.FleetNumber != null && EF.Functions.ILike(e.FleetNumber, pattern)) ||
                            (e.SerialNumber != null && EF.Functions.ILike(e.SerialNumber, pattern)) ||
                            (e.ModelNumber != null && EF.Functions.ILike(e.ModelNumber, pattern)))
                .OrderBy(e => e.Name)
                .Take(maxPerGroup)
                .ToListAsync();

            foreach (var eq in equipment)
            {
                resp.Results.Add(new GlobalSearchItemDto
                {
                    EntityType = "Equipment",
                    Id = eq.Id,
                    Title = string.IsNullOrWhiteSpace(eq.FleetNumber) ? eq.Name : $"{eq.FleetNumber} — {eq.Name}",
                    Subtitle = $"{eq.Manufacturer ?? ""} {eq.ModelNumber ?? ""} · {eq.CurrentOperatingHours:N1} hrs".Trim(),
                    Badge = eq.Status.ToString(),
                    Route = $"/dashboard/assets/{eq.Id}"
                });
            }

            var customers = await context.Customers
                .AsNoTracking()
                .Where(c => EF.Functions.ILike(c.Name, pattern) ||
                            (c.CustomerNumber != null && EF.Functions.ILike(c.CustomerNumber, pattern)) ||
                            (c.Email != null && EF.Functions.ILike(c.Email, pattern)))
                .OrderBy(c => c.Name)
                .Take(maxPerGroup)
                .ToListAsync();

            foreach (var c in customers)
            {
                resp.Results.Add(new GlobalSearchItemDto
                {
                    EntityType = "Customer",
                    Id = c.Id,
                    Title = c.Name,
                    Subtitle = $"{c.CustomerNumber ?? ""} · {c.Email ?? c.Phone ?? ""}".Trim(' ', '·'),
                    Badge = "Customer",
                    Route = "/dashboard/customers"
                });
            }

            var quotes = await context.Quotations
                .Include(q => q.Customer)
                .AsNoTracking()
                .Where(q => EF.Functions.ILike(q.QuotationNumber, pattern) ||
                            (q.Customer != null && EF.Functions.ILike(q.Customer.Name, pattern)))
                .OrderByDescending(q => q.QuoteDate)
                .Take(maxPerGroup)
                .ToListAsync();

            foreach (var q in quotes)
            {
                resp.Results.Add(new GlobalSearchItemDto
                {
                    EntityType = "Quotation",
                    Id = q.Id,
                    Title = $"Quotation #{q.QuotationNumber} (v{Math.Max(1, q.VersionNumber)})",
                    Subtitle = $"{q.Customer?.Name ?? "Customer"} · Total {q.Total:N2}",
                    Badge = q.Status.ToString(),
                    Route = q.JobCardId > 0 ? $"/dashboard/jobs/{q.JobCardId}" : "/dashboard/finance"
                });
            }

            var invoices = await context.Invoices
                .Include(i => i.Customer)
                .AsNoTracking()
                .Where(i => (i.InvoiceNumber != null && EF.Functions.ILike(i.InvoiceNumber, pattern)) ||
                            (i.Customer != null && EF.Functions.ILike(i.Customer.Name, pattern)))
                .OrderByDescending(i => i.InvoiceDate)
                .Take(maxPerGroup)
                .ToListAsync();

            foreach (var inv in invoices)
            {
                resp.Results.Add(new GlobalSearchItemDto
                {
                    EntityType = "Invoice",
                    Id = inv.Id,
                    Title = inv.InvoiceNumber ?? $"INV-{inv.Id}",
                    Subtitle = $"{inv.Customer?.Name ?? "Customer"} · Total {inv.Total:N2} · Bal {inv.Balance:N2}",
                    Badge = inv.PaymentStatus.ToString(),
                    Route = "/dashboard/invoices"
                });
            }

            var projects = await context.Projects
                .Include(p => p.Customer)
                .AsNoTracking()
                .Where(p => EF.Functions.ILike(p.ProjectCode, pattern) ||
                            EF.Functions.ILike(p.Name, pattern) ||
                            (p.Customer != null && EF.Functions.ILike(p.Customer.Name, pattern)))
                .OrderByDescending(p => p.CreatedAt)
                .Take(maxPerGroup)
                .ToListAsync();

            foreach (var prj in projects)
            {
                resp.Results.Add(new GlobalSearchItemDto
                {
                    EntityType = "Project",
                    Id = prj.Id,
                    Title = $"{prj.ProjectCode} — {prj.Name}",
                    Subtitle = $"{prj.Customer?.Name ?? "Client"} · Budget {prj.OriginalBudget:N0}",
                    Badge = prj.Status.ToString(),
                    Route = $"/dashboard/projects/{prj.Id}"
                });
            }

            resp.TotalCount = resp.Results.Count;
            return resp;
        }

        // ═══════════════════════════════════════════════════════════════════════
        // UNIFIED 5-SUITE BI REPORTING ENGINE
        // ═══════════════════════════════════════════════════════════════════════

        public async Task<BiSuiteReportDto> GetSuiteReportAsync(string suite, BiReportFilter filter)
        {
            var end = filter.To ?? DateTime.UtcNow;
            var start = filter.From ?? end.AddDays(-90);
            string currency;
            using (var ccyCtx = _factory.CreateDbContext())
            {
                var ccySetting = await ccyCtx.SystemSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Key == "Org.Currency");
                currency = !string.IsNullOrWhiteSpace(ccySetting?.Value)
                    ? ccySetting.Value.Trim().ToUpperInvariant()
                    : TenantSettingsDefaults.GetDefault("Org.Currency", "ZMW");
            }

            return (suite ?? "production").ToLowerInvariant() switch
            {
                "equipment"  => await BuildEquipmentSuiteAsync(start, end, filter, currency),
                "workforce"  => await BuildWorkforceSuiteAsync(start, end, filter),
                "commercial" => await BuildCommercialSuiteAsync(start, end, filter, currency),
                "financial"  => await BuildFinancialSuiteAsync(start, end, filter, currency),
                _            => await BuildProductionSuiteAsync(start, end, filter),
            };
        }

        private async Task<BiSuiteReportDto> BuildProductionSuiteAsync(DateTime start, DateTime end, BiReportFilter f)
        {
            using var context = _factory.CreateDbContext();
            var now = DateTime.UtcNow;

            var q = context.JobCards
                .Include(j => j.Equipment)
                .Include(j => j.Customer)
                .Include(j => j.JobType)
                .Include(j => j.WorkshopBay)
                .Include(j => j.AssignedTechnician)
                .AsNoTracking()
                .Where(j => j.CreatedAt >= start && j.CreatedAt <= end);

            if (f.CustomerId.HasValue) q = q.Where(j => j.CustomerId == f.CustomerId);
            if (f.EquipmentId.HasValue) q = q.Where(j => j.EquipmentId == f.EquipmentId);
            if (!string.IsNullOrWhiteSpace(f.TechnicianId)) q = q.Where(j => j.AssignedTechnicianId == f.TechnicianId);
            if (f.JobCategory.HasValue) q = q.Where(j => j.JobType != null && (int)j.JobType.Category == f.JobCategory.Value);
            if (f.Status.HasValue) q = q.Where(j => (int)j.Status == f.Status.Value);

            var jobs = await q.OrderByDescending(j => j.CreatedAt).ToListAsync();

            int completed = jobs.Count(j => j.Status == JobStatus.Completed);
            int inProg = jobs.Count(j => j.Status == JobStatus.InProgress);
            int carried = jobs.Count(j => j.Status is JobStatus.Unscheduled or JobStatus.Scheduled or JobStatus.OnHold);
            int overdue = jobs.Count(j => j.Status is not (JobStatus.Completed or JobStatus.Cancelled) && j.ScheduledEndDate.HasValue && j.ScheduledEndDate < now);
            decimal backlogHrs = jobs.Where(j => j.Status is not (JobStatus.Completed or JobStatus.Cancelled)).Sum(j => j.EstimatedLaborHours);

            var withPlan = jobs.Where(j => j.Status == JobStatus.Completed && j.ScheduledEndDate.HasValue && j.ActualEndDate.HasValue).ToList();
            decimal onTimePct = withPlan.Any() ? Math.Round((decimal)withPlan.Count(j => j.ActualEndDate <= j.ScheduledEndDate) / withPlan.Count * 100m, 1) : 100m;

            var dto = new BiSuiteReportDto
            {
                Suite = "production",
                Title = "Workshop Production & Schedule Performance Report",
                FromDate = start,
                ToDate = end,
                Kpis = new()
                {
                    new BiKpiDto { Label = "Total Work Orders", Value = jobs.Count.ToString(), Subtext = $"{completed} completed · {inProg} active", Tone = "blue" },
                    new BiKpiDto { Label = "Carried Forward / Backlog", Value = carried.ToString(), Subtext = $"{backlogHrs:N1} est. backlog hrs", Tone = "amber" },
                    new BiKpiDto { Label = "Overdue Work Orders", Value = overdue.ToString(), Subtext = overdue > 0 ? "Action required" : "All on schedule", Tone = overdue > 0 ? "rose" : "green" },
                    new BiKpiDto { Label = "On-Time Completion", Value = $"{onTimePct}%", Subtext = $"{withPlan.Count} scheduled jobs closed", Tone = onTimePct >= 80 ? "green" : "amber" }
                },
                Columns = new() { "Job #", "Equipment", "Customer", "Category", "Bay", "Technician", "Status", "Stage", "Est Hrs", "Actual Cost" }
            };

            foreach (var j in jobs)
            {
                dto.Rows.Add(new Dictionary<string, object?>
                {
                    ["Job #"] = j.JobNumber,
                    ["Equipment"] = j.Equipment?.Name ?? "—",
                    ["Customer"] = j.Customer?.Name ?? "Internal",
                    ["Category"] = j.JobType?.Name ?? "—",
                    ["Bay"] = j.WorkshopBay?.Code ?? "—",
                    ["Technician"] = FormatUser(j.AssignedTechnician),
                    ["Status"] = j.Status.ToString(),
                    ["Stage"] = j.ProductionStage.ToString(),
                    ["Est Hrs"] = j.EstimatedLaborHours,
                    ["Actual Cost"] = Math.Round(j.TotalCost, 2)
                });
            }

            var byStatus = jobs.GroupBy(j => j.Status.ToString()).OrderByDescending(g => g.Count()).ToList();
            int total = Math.Max(1, jobs.Count);
            foreach (var g in byStatus)
            {
                dto.Breakdown.Add(new BiBreakdownBarDto
                {
                    Label = g.Key,
                    Value = g.Count(),
                    DisplayValue = $"{g.Count()} jobs",
                    Percent = Math.Round((decimal)g.Count() / total * 100m, 1)
                });
            }

            return dto;
        }

        private async Task<BiSuiteReportDto> BuildEquipmentSuiteAsync(DateTime start, DateTime end, BiReportFilter f, string ccy)
        {
            using var context = _factory.CreateDbContext();
            double periodHours = Math.Max(24.0, (end - start).TotalHours);

            var eqQuery = context.Equipment.Include(e => e.Customer).AsNoTracking().AsQueryable();
            if (f.CustomerId.HasValue) eqQuery = eqQuery.Where(e => e.CustomerId == f.CustomerId);
            if (f.EquipmentId.HasValue) eqQuery = eqQuery.Where(e => e.Id == f.EquipmentId);
            var assets = await eqQuery.OrderBy(e => e.Name).ToListAsync();
            var eqIds = assets.Select(a => a.Id).ToList();

            var jobs = await context.JobCards.Include(j => j.JobType).AsNoTracking()
                .Where(j => j.EquipmentId.HasValue && eqIds.Contains(j.EquipmentId.Value) && j.Status != JobStatus.Cancelled && j.CreatedAt >= start && j.CreatedAt <= end)
                .ToListAsync();

            var downtimes = await context.DowntimeEntries
                .Include(d => d.JobTask).ThenInclude(t => t!.JobCard)
                .AsNoTracking()
                .Where(d => d.StartTime >= start && d.StartTime <= end &&
                            ((d.EquipmentId.HasValue && eqIds.Contains(d.EquipmentId.Value)) ||
                             (d.JobTask != null && d.JobTask.JobCard != null && d.JobTask.JobCard.EquipmentId.HasValue && eqIds.Contains(d.JobTask.JobCard.EquipmentId.Value))))
                .ToListAsync();

            var compHistory = await context.ComponentHistoryRecords.AsNoTracking()
                .Where(h => eqIds.Contains(h.EquipmentId) && h.EventDate >= start && h.EventDate <= end)
                .ToListAsync();

            decimal totalSpend = 0m;
            double totalDtHrs = 0;
            int totalBreakdowns = 0;
            int totalCompEvents = compHistory.Count;

            var dto = new BiSuiteReportDto
            {
                Suite = "equipment",
                Title = "Fleet Reliability, Availability & Maintenance Spend Report",
                FromDate = start,
                ToDate = end,
                Columns = new() { "Fleet #", "Equipment", "Owner", "Operating Hrs", "Work Orders", "Breakdowns", "Downtime (h)", "Cal. Avail %", "Comp. Events", "Maint. Spend" }
            };

            foreach (var eq in assets)
            {
                var eqJobs = jobs.Where(j => j.EquipmentId == eq.Id).ToList();
                var breakdowns = eqJobs.Count(j => j.JobType != null && (j.JobType.Category == JobTypeCategory.BreakdownRepair || j.JobType.Category == JobTypeCategory.CorrectiveMaintenance));
                double dtHrs = Math.Round(downtimes
                    .Where(d => d.EquipmentId == eq.Id || d.JobTask?.JobCard?.EquipmentId == eq.Id)
                    .Sum(d => d.DurationMinutes) / 60.0, 1);
                double availPct = Math.Round(Math.Max(0, (periodHours - dtHrs) / periodHours * 100.0), 1);
                decimal spend = Math.Round(eqJobs.Sum(j => j.TotalCost), 2);
                int cEv = compHistory.Count(h => h.EquipmentId == eq.Id);

                totalSpend += spend;
                totalDtHrs += dtHrs;
                totalBreakdowns += breakdowns;

                dto.Rows.Add(new Dictionary<string, object?>
                {
                    ["Fleet #"] = eq.FleetNumber ?? $"EQ-{eq.Id}",
                    ["Equipment"] = eq.Name,
                    ["Owner"] = eq.Customer?.Name ?? "Internal Fleet",
                    ["Operating Hrs"] = eq.CurrentOperatingHours,
                    ["Work Orders"] = eqJobs.Count,
                    ["Breakdowns"] = breakdowns,
                    ["Downtime (h)"] = dtHrs,
                    ["Cal. Avail %"] = $"{availPct}%",
                    ["Comp. Events"] = cEv,
                    ["Maint. Spend"] = spend
                });

                if (spend > 0 || eqJobs.Count > 0)
                {
                    dto.Breakdown.Add(new BiBreakdownBarDto
                    {
                        Label = eq.Name,
                        Value = spend > 0 ? spend : eqJobs.Count,
                        DisplayValue = spend > 0 ? $"{ccy} {spend:N0}" : $"{eqJobs.Count} jobs"
                    });
                }
            }

            decimal maxBar = dto.Breakdown.Any() ? Math.Max(1m, dto.Breakdown.Max(b => b.Value)) : 1m;
            foreach (var b in dto.Breakdown) b.Percent = Math.Round(b.Value / maxBar * 100m, 1);
            dto.Breakdown = dto.Breakdown.OrderByDescending(b => b.Value).Take(8).ToList();

            dto.Kpis = new()
            {
                new BiKpiDto { Label = "Fleet Assets Analyzed", Value = assets.Count.ToString(), Subtext = $"{assets.Count(a => a.Status == EquipmentStatus.Operational)} operational", Tone = "blue" },
                new BiKpiDto { Label = "Breakdown Events", Value = totalBreakdowns.ToString(), Subtext = $"{totalDtHrs:N1}h recorded downtime", Tone = totalBreakdowns > 0 ? "amber" : "green" },
                new BiKpiDto { Label = "Component Events", Value = totalCompEvents.ToString(), Subtext = "Replacements & inspections", Tone = "blue" },
                new BiKpiDto { Label = "Maintenance Expenditure", Value = $"{ccy} {totalSpend:N2}", Subtext = "Derived from actual job costs", Tone = "rose" }
            };

            return dto;
        }

        private async Task<BiSuiteReportDto> BuildWorkforceSuiteAsync(DateTime start, DateTime end, BiReportFilter f)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = _tenantService.TenantId;

            var usersQ = context.Users.AsNoTracking().AsQueryable();
            if (tenantId.HasValue) usersQ = usersQ.Where(u => u.TenantId == tenantId);
            if (!string.IsNullOrWhiteSpace(f.TechnicianId)) usersQ = usersQ.Where(u => u.Id == f.TechnicianId);
            var users = await usersQ.OrderBy(u => u.FirstName).ToListAsync();

            var jobs = await context.JobCards.Include(j => j.JobTasks).AsNoTracking()
                .Where(j => j.Status != JobStatus.Cancelled && j.CreatedAt >= start && j.CreatedAt <= end)
                .ToListAsync();
            var skills = await context.TechnicianSkills.AsNoTracking().Where(s => s.IsActive).ToListAsync();
            var shifts = await context.WorkShiftSchedules.AsNoTracking().Where(s => s.IsActive).ToListAsync();

            double periodWorkDays = Math.Max(1, Math.Round((end - start).TotalDays * (5.0 / 7.0)));
            decimal totalEstHrs = 0m, totalActHrs = 0m;
            int totalCompleted = 0;

            var dto = new BiSuiteReportDto
            {
                Suite = "workforce",
                Title = "Workforce Utilization, Labour Hours & Skills Coverage Report",
                FromDate = start,
                ToDate = end,
                Columns = new() { "Technician", "Shift Cap/Day", "Skills", "Assigned Jobs", "Completed Jobs", "Est. Hours", "Actual Hours", "Labour Cost" }
            };

            foreach (var u in users)
            {
                var uJobs = jobs.Where(j => j.AssignedTechnicianId == u.Id).ToList();
                int comp = uJobs.Count(j => j.Status == JobStatus.Completed);
                decimal estH = Math.Round(uJobs.Sum(j => j.EstimatedLaborHours), 1);
                decimal actH = Math.Round(uJobs.Sum(j =>
                    j.JobTasks.Sum(t => t.ActualDurationMinutes) > 0
                        ? j.JobTasks.Sum(t => t.ActualDurationMinutes) / 60m
                        : (j.ActualStartDate.HasValue && j.ActualEndDate.HasValue && j.ActualEndDate > j.ActualStartDate
                            ? (decimal)(j.ActualEndDate.Value - j.ActualStartDate.Value).TotalHours : 0m)), 1);
                decimal laborCost = Math.Round(uJobs.Sum(j => j.LaborCost), 2);
                int skillCnt = skills.Count(s => s.TechnicianId == u.Id);
                decimal dailyCap = shifts.FirstOrDefault(s => s.TechnicianId == u.Id)?.DailyCapacityHours ?? 8.0m;

                totalEstHrs += estH;
                totalActHrs += actH;
                totalCompleted += comp;

                dto.Rows.Add(new Dictionary<string, object?>
                {
                    ["Technician"] = FormatUser(u),
                    ["Shift Cap/Day"] = $"{dailyCap}h",
                    ["Skills"] = skillCnt,
                    ["Assigned Jobs"] = uJobs.Count,
                    ["Completed Jobs"] = comp,
                    ["Est. Hours"] = estH,
                    ["Actual Hours"] = actH,
                    ["Labour Cost"] = laborCost
                });

                dto.Breakdown.Add(new BiBreakdownBarDto
                {
                    Label = FormatUser(u),
                    Value = estH > 0 ? estH : uJobs.Count,
                    DisplayValue = $"{uJobs.Count} jobs · {estH}h est / {actH}h act"
                });
            }

            decimal maxBar = dto.Breakdown.Any() ? Math.Max(1m, dto.Breakdown.Max(b => b.Value)) : 1m;
            foreach (var b in dto.Breakdown) b.Percent = Math.Round(b.Value / maxBar * 100m, 1);
            dto.Breakdown = dto.Breakdown.OrderByDescending(b => b.Value).ToList();

            dto.Kpis = new()
            {
                new BiKpiDto { Label = "Active Workforce", Value = users.Count.ToString(), Subtext = $"{skills.Count} recorded skill certs", Tone = "blue" },
                new BiKpiDto { Label = "Jobs Completed", Value = totalCompleted.ToString(), Subtext = $"Across ~{periodWorkDays:N0} working days", Tone = "green" },
                new BiKpiDto { Label = "Estimated Labour", Value = $"{totalEstHrs:N1}h", Subtext = "Planned technician load", Tone = "blue" },
                new BiKpiDto { Label = "Actual Logged Labour", Value = $"{totalActHrs:N1}h", Subtext = totalEstHrs > 0 ? $"{Math.Round(totalActHrs / totalEstHrs * 100m, 1)}% of estimate" : "No baseline", Tone = "amber" }
            };

            return dto;
        }

        private async Task<BiSuiteReportDto> BuildCommercialSuiteAsync(DateTime start, DateTime end, BiReportFilter f, string ccy)
        {
            using var context = _factory.CreateDbContext();
            var qQuery = context.Quotations
                .Include(q => q.Customer)
                .Include(q => q.JobCard)
                .AsNoTracking()
                .Where(q => q.QuoteDate >= start && q.QuoteDate <= end);

            if (f.CustomerId.HasValue) qQuery = qQuery.Where(q => q.CustomerId == f.CustomerId);
            var quotes = await qQuery.OrderByDescending(q => q.QuoteDate).ToListAsync();

            int totalQ = quotes.Count;
            int accepted = quotes.Count(q => q.Status == QuotationStatus.Accepted);
            int rejected = quotes.Count(q => q.Status == QuotationStatus.Rejected);
            int pending = quotes.Count(q => q.Status is QuotationStatus.Draft or QuotationStatus.Sent or QuotationStatus.PendingInternalApproval or QuotationStatus.Revised);
            decimal conversion = totalQ > 0 ? Math.Round((decimal)accepted / totalQ * 100m, 1) : 0m;
            decimal totalQuotedVal = Math.Round(quotes.Sum(q => q.Total), 2);
            decimal acceptedVal = Math.Round(quotes.Where(q => q.Status == QuotationStatus.Accepted).Sum(q => q.Total), 2);

            var dto = new BiSuiteReportDto
            {
                Suite = "commercial",
                Title = "Commercial Pipeline, Quotation Conversion & Customer Revenue Report",
                FromDate = start,
                ToDate = end,
                Kpis = new()
                {
                    new BiKpiDto { Label = "Quotations Issued", Value = totalQ.ToString(), Subtext = $"{pending} open · {rejected} rejected", Tone = "blue" },
                    new BiKpiDto { Label = "Conversion Rate", Value = $"{conversion}%", Subtext = $"{accepted} of {totalQ} accepted", Tone = conversion >= 50 ? "green" : "amber" },
                    new BiKpiDto { Label = "Total Quoted Value", Value = $"{ccy} {totalQuotedVal:N2}", Subtext = "Incl. VAT", Tone = "blue" },
                    new BiKpiDto { Label = "Accepted Value", Value = $"{ccy} {acceptedVal:N2}", Subtext = "Authorized for production", Tone = "green" }
                },
                Columns = new() { "Quote #", "Ver", "Job #", "Customer", "Quote Date", "Status", "Subtotal", "Discount", "Total" }
            };

            foreach (var q in quotes)
            {
                dto.Rows.Add(new Dictionary<string, object?>
                {
                    ["Quote #"] = q.QuotationNumber,
                    ["Ver"] = $"v{Math.Max(1, q.VersionNumber)}",
                    ["Job #"] = q.JobCard?.JobNumber ?? (q.JobCardId > 0 ? $"#{q.JobCardId}" : "Ad-Hoc"),
                    ["Customer"] = q.Customer?.Name ?? "—",
                    ["Quote Date"] = q.QuoteDate.ToString("yyyy-MM-dd"),
                    ["Status"] = q.Status.ToString(),
                    ["Subtotal"] = q.Subtotal,
                    ["Discount"] = q.DiscountAmount,
                    ["Total"] = q.Total
                });
            }

            var byCust = quotes.GroupBy(q => q.Customer?.Name ?? "Walk-In / Unassigned")
                .Select(g => new { Name = g.Key, Val = g.Sum(x => x.Total) })
                .OrderByDescending(x => x.Val)
                .Take(8)
                .ToList();
            decimal maxC = byCust.Any() ? Math.Max(1m, byCust.Max(x => x.Val)) : 1m;
            foreach (var c in byCust)
            {
                dto.Breakdown.Add(new BiBreakdownBarDto
                {
                    Label = c.Name,
                    Value = c.Val,
                    DisplayValue = $"{ccy} {c.Val:N0}",
                    Percent = Math.Round(c.Val / maxC * 100m, 1)
                });
            }

            return dto;
        }

        private async Task<BiSuiteReportDto> BuildFinancialSuiteAsync(DateTime start, DateTime end, BiReportFilter f, string ccy)
        {
            using var context = _factory.CreateDbContext();
            var invQuery = context.Invoices.Include(i => i.Customer).Include(i => i.JobCard).AsNoTracking()
                .Where(i => i.PaymentStatus != InvoicePaymentStatus.Cancelled && i.InvoiceDate >= start && i.InvoiceDate <= end);
            if (f.CustomerId.HasValue) invQuery = invQuery.Where(i => i.CustomerId == f.CustomerId);
            var invoices = await invQuery.OrderByDescending(i => i.InvoiceDate).ToListAsync();

            var credits = await context.CreditNotes.AsNoTracking()
                .Where(c => c.Status != CreditNoteStatus.Voided && c.IssueDate >= start && c.IssueDate <= end)
                .ToListAsync();
            var expenses = await context.Expenses.AsNoTracking()
                .Where(e => e.ExpenseDate >= start && e.ExpenseDate <= end)
                .ToListAsync();

            decimal grossRev = Math.Round(invoices.Sum(i => i.Total), 2);
            decimal totalCredits = Math.Round(credits.Sum(c => c.Total), 2);
            decimal netRev = Math.Max(0m, grossRev - totalCredits);
            decimal collected = Math.Round(invoices.Sum(i => i.AmountPaid), 2);
            decimal outstanding = Math.Round(invoices.Sum(i => i.Balance), 2);
            decimal totalExp = Math.Round(expenses.Sum(e => e.Amount), 2);

            var dto = new BiSuiteReportDto
            {
                Suite = "financial",
                Title = "Financial Billing, Receivables, Credits & Collection Report",
                FromDate = start,
                ToDate = end,
                Kpis = new()
                {
                    new BiKpiDto { Label = "Net Accrual Revenue", Value = $"{ccy} {netRev:N2}", Subtext = $"Gross {ccy} {grossRev:N2} · Credits -{ccy} {totalCredits:N2}", Tone = "blue" },
                    new BiKpiDto { Label = "Cash Collected", Value = $"{ccy} {collected:N2}", Subtext = netRev > 0 ? $"{Math.Round(collected / netRev * 100m, 1)}% collection rate" : "—", Tone = "green" },
                    new BiKpiDto { Label = "Open Receivables", Value = $"{ccy} {outstanding:N2}", Subtext = $"{invoices.Count(i => i.Balance > 0)} unpaid/partial invoices", Tone = outstanding > 0 ? "amber" : "green" },
                    new BiKpiDto { Label = "Recorded Expenses", Value = $"{ccy} {totalExp:N2}", Subtext = $"{expenses.Count} ad-hoc entries", Tone = "rose" }
                },
                Columns = new() { "Invoice #", "Type", "Customer", "Job #", "Issued", "Status", "Total", "Credits", "Paid", "Balance" }
            };

            foreach (var inv in invoices)
            {
                dto.Rows.Add(new Dictionary<string, object?>
                {
                    ["Invoice #"] = inv.InvoiceNumber ?? $"INV-{inv.Id}",
                    ["Type"] = inv.InvoiceType.ToString(),
                    ["Customer"] = inv.Customer?.Name ?? "—",
                    ["Job #"] = inv.JobCard?.JobNumber ?? (inv.JobCardId.HasValue ? $"#{inv.JobCardId}" : "Ad-Hoc"),
                    ["Issued"] = inv.InvoiceDate.ToString("yyyy-MM-dd"),
                    ["Status"] = inv.PaymentStatus.ToString(),
                    ["Total"] = inv.Total,
                    ["Credits"] = inv.CreditAppliedAmount,
                    ["Paid"] = inv.AmountPaid,
                    ["Balance"] = inv.Balance
                });
            }

            var buckets = new[]
            {
                ("Net Invoiced (Accrual)", netRev),
                ("Cash Collected", collected),
                ("Outstanding Receivables", outstanding),
                ("Credit Notes", totalCredits),
                ("Recorded Expenses", totalExp)
            };
            decimal maxB = Math.Max(1m, buckets.Max(b => b.Item2));
            foreach (var (lbl, val) in buckets)
            {
                dto.Breakdown.Add(new BiBreakdownBarDto
                {
                    Label = lbl,
                    Value = val,
                    DisplayValue = $"{ccy} {val:N2}",
                    Percent = Math.Round(val / maxB * 100m, 1)
                });
            }

            return dto;
        }

        public async Task<byte[]> ExportSuiteCsvAsync(string suite, BiReportFilter filter)
        {
            var report = await GetSuiteReportAsync(suite, filter);
            var sb = new StringBuilder();

            string Esc(object? val)
            {
                var s = val?.ToString() ?? "";
                if (s.Contains(',') || s.Contains('"') || s.Contains('\n') || s.Contains('\r'))
                    return $"\"{s.Replace("\"", "\"\"")}\"";
                return s;
            }

            sb.AppendLine(string.Join(",", report.Columns.Select(Esc)));
            foreach (var row in report.Rows)
            {
                sb.AppendLine(string.Join(",", report.Columns.Select(col => Esc(row.TryGetValue(col, out var v) ? v : ""))));
            }

            return Encoding.UTF8.GetBytes(sb.ToString());
        }
    }
}
