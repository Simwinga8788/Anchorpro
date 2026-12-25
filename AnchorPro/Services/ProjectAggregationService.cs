using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using AnchorPro.Data;
using AnchorPro.Data.Entities;
using AnchorPro.Data.Enums;
using AnchorPro.Data.Models;
using AnchorPro.Services.Interfaces;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;

namespace AnchorPro.Services
{
    /// <summary>
    /// Authoritative zero-duplication Project Financial, Committed/Accrued/Cash,
    /// Forecast-at-Completion (EAC), and Weighted Progress aggregation engine.
    /// Aggregates strictly from existing JobCards, JobTasks, JobCardParts, PurchaseOrders,
    /// VendorBills, Expenses, ProjectCostAllocations, Quotations, Invoices, InvoicePayments,
    /// CreditNotes, and LedgerEntries — never duplicating ledger entries.
    /// </summary>
    public class ProjectAggregationService : IProjectAggregationService
    {
        private readonly IDbContextFactory<ApplicationDbContext> _factory;
        private readonly ICurrentTenantService _tenantService;

        public ProjectAggregationService(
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

        private static string ResolveUserName(string? userId, Dictionary<string, ApplicationUser> usersById)
        {
            if (string.IsNullOrWhiteSpace(userId)) return "System";
            return usersById.TryGetValue(userId, out var u) ? FormatUser(u) : userId;
        }

        private async Task<(string Currency, decimal DefaultLaborRate)> LoadTenantFinancialDefaultsAsync(ApplicationDbContext context)
        {
            var settings = await context.SystemSettings.AsNoTracking()
                .Where(s => s.Key == "Org.Currency" || s.Key == "Fin.DefaultLaborBillingRate")
                .ToListAsync();

            var currency = settings.FirstOrDefault(s => s.Key == "Org.Currency")?.Value;
            if (string.IsNullOrWhiteSpace(currency)) currency = "ZMW";

            decimal defaultLaborRate = 400m;
            if (decimal.TryParse(settings.FirstOrDefault(s => s.Key == "Fin.DefaultLaborBillingRate")?.Value,
                    NumberStyles.Number, CultureInfo.InvariantCulture, out var lr) && lr > 0)
            {
                defaultLaborRate = lr;
            }
            return (currency.Trim().ToUpperInvariant(), defaultLaborRate);
        }

        private async Task<T> QueryAsync<T>(Func<ApplicationDbContext, Task<T>> query)
        {
            using var ctx = _factory.CreateDbContext();
            return await query(ctx);
        }

        public async Task<ProjectPortfolioResponseDto> GetPortfolioAsync(string? statusFilter = null, int? customerId = null, string? search = null)
        {
            // Wave 1: Load financial defaults and filtered projects in parallel
            var defaultsTask = QueryAsync(ctx => LoadTenantFinancialDefaultsAsync(ctx));
            var projectsTask = QueryAsync(ctx =>
            {
                var query = ctx.Projects
                    .Include(p => p.Customer)
                    .Include(p => p.Contract)
                    .Include(p => p.ProjectManager)
                    .AsNoTracking()
                    .AsQueryable();

                if (!string.IsNullOrWhiteSpace(statusFilter) && Enum.TryParse<ProjectStatus>(statusFilter, true, out var st))
                    query = query.Where(p => p.Status == st);
                if (customerId.HasValue)
                    query = query.Where(p => p.CustomerId == customerId.Value);

                return query.OrderByDescending(p => p.CreatedAt).ToListAsync();
            });

            await Task.WhenAll(defaultsTask, projectsTask);
            var (currency, defaultLaborRate) = defaultsTask.Result;
            var projects = projectsTask.Result;

            if (!string.IsNullOrWhiteSpace(search))
            {
                var q = search.Trim().ToLowerInvariant();
                projects = projects.Where(p =>
                    p.ProjectCode.ToLowerInvariant().Contains(q) ||
                    p.Name.ToLowerInvariant().Contains(q) ||
                    (p.Customer?.Name?.ToLowerInvariant().Contains(q) ?? false)).ToList();
            }

            if (projects.Count == 0)
            {
                return new ProjectPortfolioResponseDto { Currency = currency };
            }

            var pIds = projects.Select(p => p.Id).ToList();
            var tenantIds = projects.Where(p => p.TenantId.HasValue).Select(p => p.TenantId!.Value).Distinct().ToList();

            // Wave 2: Batch-load all project-keyed collections in parallel (replaces N*18 sequential queries!)
            var usersTask = QueryAsync(ctx => ctx.Users.AsNoTracking()
                .Where(u => tenantIds.Count == 0 || (u.TenantId.HasValue && tenantIds.Contains(u.TenantId.Value)))
                .ToListAsync());
            var phasesTask = QueryAsync(ctx => ctx.ProjectPhases.AsNoTracking()
                .Where(ph => pIds.Contains(ph.ProjectId))
                .OrderBy(ph => ph.Sequence).ThenBy(ph => ph.Id)
                .ToListAsync());
            var wpsTask = QueryAsync(ctx => ctx.WorkPackages.AsNoTracking()
                .Where(wp => pIds.Contains(wp.ProjectId))
                .OrderBy(wp => wp.ProjectPhaseId).ThenBy(wp => wp.Code)
                .ToListAsync());
            var crsTask = QueryAsync(ctx => ctx.ProjectChangeRequests.AsNoTracking()
                .Where(cr => pIds.Contains(cr.ProjectId))
                .ToListAsync());
            var holdsTask = QueryAsync(ctx => ctx.ProjectHoldEvents.AsNoTracking()
                .Where(h => pIds.Contains(h.ProjectId))
                .OrderByDescending(h => h.HeldAt)
                .ToListAsync());
            var risksTask = QueryAsync(ctx => ctx.ProjectRisksAndIssues.AsNoTracking()
                .Where(r => pIds.Contains(r.ProjectId))
                .ToListAsync());
            var jobsTask = QueryAsync(ctx => ctx.JobCards
                .Include(j => j.Equipment)
                .Include(j => j.AssignedTechnician)
                .Include(j => j.JobTasks).ThenInclude(t => t.AssignedTechnician)
                .Include(j => j.JobCardParts)
                .AsNoTracking()
                .Where(j => j.ProjectId.HasValue && pIds.Contains(j.ProjectId.Value) && j.Status != JobStatus.Cancelled)
                .ToListAsync());
            var splitsTask = QueryAsync(ctx => ctx.ProjectCostAllocations
                .Include(a => a.Expense)
                .AsNoTracking()
                .Where(a => pIds.Contains(a.ProjectId))
                .ToListAsync());

            await Task.WhenAll(usersTask, phasesTask, wpsTask, crsTask, holdsTask, risksTask, jobsTask, splitsTask);

            var allUsers = usersTask.Result;
            var phasesByProj = phasesTask.Result.ToLookup(x => x.ProjectId);
            var wpsByProj = wpsTask.Result.ToLookup(x => x.ProjectId);
            var crsByProj = crsTask.Result.ToLookup(x => x.ProjectId);
            var holdsByProj = holdsTask.Result.ToLookup(x => x.ProjectId);
            var risksByProj = risksTask.Result.ToLookup(x => x.ProjectId);
            var allJobs = jobsTask.Result;
            var jobsByProj = allJobs.ToLookup(j => j.ProjectId!.Value);
            var allJobIds = allJobs.Select(j => j.Id).ToHashSet();
            var splitsByProj = splitsTask.Result.ToLookup(a => a.ProjectId);

            // Wave 3: Batch-load POs, Expenses, and Invoices across all projects & linked jobs in parallel
            var posTask = QueryAsync(ctx => ctx.PurchaseOrders
                .Include(po => po.Supplier)
                .Include(po => po.Items)
                .AsNoTracking()
                .Where(po => po.Status != PurchaseOrderStatus.Cancelled &&
                             po.Status != PurchaseOrderStatus.Rejected &&
                             po.PoType != PurchaseOrderType.InventoryReplenishment &&
                             ((po.ProjectId.HasValue && pIds.Contains(po.ProjectId.Value)) ||
                              (po.JobCardId.HasValue && allJobIds.Contains(po.JobCardId.Value)) ||
                              po.Items.Any(i => i.ProjectId.HasValue && pIds.Contains(i.ProjectId.Value))))
                .ToListAsync());
            var expensesTask = QueryAsync(ctx => ctx.Expenses.AsNoTracking()
                .Where(e => (e.ProjectId.HasValue && pIds.Contains(e.ProjectId.Value)) ||
                            (e.JobCardId.HasValue && allJobIds.Contains(e.JobCardId.Value)))
                .ToListAsync());
            var invoicesTask = QueryAsync(ctx => ctx.Invoices
                .Include(i => i.Payments)
                .Include(i => i.CreditNotes)
                .AsNoTracking()
                .Where(i => i.PaymentStatus != InvoicePaymentStatus.Cancelled &&
                            ((i.ProjectId.HasValue && pIds.Contains(i.ProjectId.Value)) ||
                             (i.JobCardId.HasValue && allJobIds.Contains(i.JobCardId.Value))))
                .ToListAsync());

            await Task.WhenAll(posTask, expensesTask, invoicesTask);
            var allPos = posTask.Result;
            var allExpenses = expensesTask.Result;
            var allInvoices = invoicesTask.Result;

            // Assemble all portfolio items purely in memory (zero extra DB calls)
            var items = new List<ProjectListItemDto>(projects.Count);
            var now = DateTime.UtcNow;

            foreach (var p in projects)
            {
                var pJobs = jobsByProj[p.Id].ToList();
                var pJobIds = pJobs.Select(j => j.Id).ToHashSet();
                var pPos = allPos.Where(po =>
                    po.ProjectId == p.Id ||
                    (po.JobCardId.HasValue && pJobIds.Contains(po.JobCardId.Value)) ||
                    po.Items.Any(i => i.ProjectId == p.Id)).ToList();
                var pExps = allExpenses.Where(e =>
                    e.ProjectId == p.Id || (e.JobCardId.HasValue && pJobIds.Contains(e.JobCardId.Value))).ToList();
                var pInvs = allInvoices.Where(i =>
                    i.ProjectId == p.Id || (i.JobCardId.HasValue && pJobIds.Contains(i.JobCardId.Value))).ToList();

                var slice = new ProjectDataSlice
                {
                    Users = allUsers,
                    Phases = phasesByProj[p.Id].ToList(),
                    WorkPackages = wpsByProj[p.Id].ToList(),
                    Milestones = new List<ProjectMilestone>(),
                    Baselines = new List<ProjectBaseline>(),
                    ChangeRequests = crsByProj[p.Id].ToList(),
                    HoldEvents = holdsByProj[p.Id].ToList(),
                    RisksIssues = risksByProj[p.Id].ToList(),
                    Documents = new List<ProjectDocument>(),
                    Closeout = null,
                    JobCards = pJobs,
                    CandidatePos = pPos,
                    DirectAndJobExpenses = pExps,
                    SplitAllocations = splitsByProj[p.Id].ToList(),
                    Quotations = new List<Quotation>(),
                    Invoices = pInvs
                };

                var d = AssembleDossier(p, currency, defaultLaborRate, slice, 0m);
                bool isDelayed = p.Status is ProjectStatus.Active or ProjectStatus.Draft &&
                                 p.PlannedEndDate.HasValue && p.PlannedEndDate.Value.Date < now.Date;
                bool isOverBudget = d.Financials.RevisedBudget > 0 && d.Financials.TotalExposure > d.Financials.RevisedBudget;

                items.Add(new ProjectListItemDto
                {
                    Id = p.Id,
                    ProjectCode = p.ProjectCode,
                    Name = p.Name,
                    CustomerId = p.CustomerId,
                    CustomerName = p.Customer?.Name ?? "Unknown",
                    ContractId = p.ContractId,
                    ContractNumber = p.Contract?.ContractNumber,
                    ProjectManagerId = p.ProjectManagerId,
                    ProjectManagerName = p.ProjectManager != null ? FormatUser(p.ProjectManager) : null,
                    Status = p.Status,
                    ProgressMethod = p.ProgressMethod,
                    IsBaselined = p.IsBaselined,
                    CurrentBaselineNumber = p.CurrentBaselineNumber,
                    BaselineStartDate = p.BaselineStartDate,
                    BaselineEndDate = p.BaselineEndDate,
                    PlannedStartDate = p.PlannedStartDate,
                    PlannedEndDate = p.PlannedEndDate,
                    ActualStartDate = p.ActualStartDate,
                    ActualEndDate = p.ActualEndDate,
                    ScheduleVarianceDays = d.ScheduleVarianceDays,
                    OriginalBudget = d.Financials.OriginalBudget,
                    RevisedBudget = d.Financials.RevisedBudget,
                    ContractValue = d.Financials.ContractValue,
                    CommittedCost = d.Financials.TotalCommittedCost,
                    ActualCost = d.Financials.TotalActualCost,
                    TotalExposure = d.Financials.TotalExposure,
                    RemainingBudget = d.Financials.RemainingBudget,
                    ForecastAtCompletion = d.Financials.ForecastAtCompletion,
                    InvoicedRevenue = d.Financials.NetInvoicedRevenue,
                    CashReceived = d.Financials.CashReceived,
                    WeightedProgressPercent = d.Progress.WeightedProgressPercent,
                    PhaseCount = d.Phases.Count,
                    WorkPackageCount = d.WorkPackages.Count,
                    LinkedJobCardsCount = d.JobCards.Count,
                    OpenJobCardsCount = d.JobCards.Count(j => j.Status is not (JobStatus.Completed or JobStatus.Cancelled)),
                    OpenRisksIssuesCount = d.RisksAndIssues.Count(r => r.Status is not (RiskIssueStatus.Resolved or RiskIssueStatus.Closed)),
                    CumulativeHoldDays = d.CumulativeHoldDays,
                    IsCurrentlyOnHold = p.Status == ProjectStatus.OnHold || d.ActiveHold != null,
                    IsOverBudget = isOverBudget,
                    IsDelayed = isDelayed
                });
            }

            return new ProjectPortfolioResponseDto
            {
                Currency = currency,
                TotalProjects = items.Count,
                ActiveProjects = items.Count(i => i.Status == ProjectStatus.Active),
                OnHoldProjects = items.Count(i => i.Status == ProjectStatus.OnHold),
                CompletedOrClosedProjects = items.Count(i => i.Status is ProjectStatus.Completed or ProjectStatus.Closed),
                OverBudgetProjects = items.Count(i => i.IsOverBudget),
                DelayedProjects = items.Count(i => i.IsDelayed),
                TotalOriginalBudget = Math.Round(items.Sum(i => i.OriginalBudget), 2),
                TotalRevisedBudget = Math.Round(items.Sum(i => i.RevisedBudget), 2),
                TotalCommittedCost = Math.Round(items.Sum(i => i.CommittedCost), 2),
                TotalActualCost = Math.Round(items.Sum(i => i.ActualCost), 2),
                TotalExposure = Math.Round(items.Sum(i => i.TotalExposure), 2),
                TotalInvoicedRevenue = Math.Round(items.Sum(i => i.InvoicedRevenue), 2),
                TotalCashReceived = Math.Round(items.Sum(i => i.CashReceived), 2),
                Projects = items
            };
        }

        private sealed class ProjectDataSlice
        {
            public List<ApplicationUser> Users { get; set; } = new();
            public List<ProjectPhase> Phases { get; set; } = new();
            public List<WorkPackage> WorkPackages { get; set; } = new();
            public List<ProjectMilestone> Milestones { get; set; } = new();
            public List<ProjectBaseline> Baselines { get; set; } = new();
            public List<ProjectChangeRequest> ChangeRequests { get; set; } = new();
            public List<ProjectHoldEvent> HoldEvents { get; set; } = new();
            public List<ProjectRiskIssue> RisksIssues { get; set; } = new();
            public List<ProjectDocument> Documents { get; set; } = new();
            public ProjectCloseout? Closeout { get; set; }
            public List<JobCard> JobCards { get; set; } = new();
            public List<PurchaseOrder> CandidatePos { get; set; } = new();
            public List<Expense> DirectAndJobExpenses { get; set; } = new();
            public List<ProjectCostAllocation> SplitAllocations { get; set; } = new();
            public List<Quotation> Quotations { get; set; } = new();
            public List<Invoice> Invoices { get; set; } = new();
        }

        public async Task<List<ProjectLookupDto>> GetLookupAsync()
        {
            using var context = _factory.CreateDbContext();
            return await context.Projects
                .AsNoTracking()
                .OrderByDescending(p => p.CreatedAt)
                .Select(p => new ProjectLookupDto
                {
                    Id = p.Id,
                    ProjectCode = p.ProjectCode,
                    Name = p.Name,
                    CustomerId = p.CustomerId,
                    Status = p.Status,
                    WorkPackages = p.WorkPackages
                        .Where(w => w.Status != WorkPackageStatus.Cancelled)
                        .OrderBy(w => w.Code)
                        .Select(w => new WorkPackageLookupDto
                        {
                            Id = w.Id,
                            Code = w.Code,
                            Name = w.Name,
                            Status = w.Status
                        })
                        .ToList()
                })
                .ToListAsync();
        }

        public async Task<ProjectDossierDto> GetProjectDossierAsync(int projectId)
        {
            // Wave 1: Load project, defaults, phases, work packages, milestones, baselines, CRs, holds, RAID, docs, closeout, and job cards IN PARALLEL
            var defaultsTask = QueryAsync(ctx => LoadTenantFinancialDefaultsAsync(ctx));
            var projectTask = QueryAsync(ctx => ctx.Projects
                .Include(p => p.Customer)
                .Include(p => p.Contract)
                .Include(p => p.ProjectManager)
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == projectId));
            var phasesTask = QueryAsync(ctx => ctx.ProjectPhases.AsNoTracking()
                .Where(ph => ph.ProjectId == projectId)
                .OrderBy(ph => ph.Sequence).ThenBy(ph => ph.Id)
                .ToListAsync());
            var wpsTask = QueryAsync(ctx => ctx.WorkPackages.AsNoTracking()
                .Where(wp => wp.ProjectId == projectId)
                .OrderBy(wp => wp.ProjectPhaseId).ThenBy(wp => wp.Code)
                .ToListAsync());
            var milestonesTask = QueryAsync(ctx => ctx.ProjectMilestones
                .Include(m => m.LinkedInvoice)
                .AsNoTracking()
                .Where(m => m.ProjectId == projectId)
                .OrderBy(m => m.Sequence).ThenBy(m => m.PlannedDate)
                .ToListAsync());
            var baselinesTask = QueryAsync(ctx => ctx.ProjectBaselines
                .Include(b => b.ChangeRequest)
                .AsNoTracking()
                .Where(b => b.ProjectId == projectId)
                .OrderBy(b => b.BaselineNumber)
                .ToListAsync());
            var crsTask = QueryAsync(ctx => ctx.ProjectChangeRequests
                .Include(cr => cr.LinkedQuotation)
                .AsNoTracking()
                .Where(cr => cr.ProjectId == projectId)
                .OrderByDescending(cr => cr.CreatedAt)
                .ToListAsync());
            var holdsTask = QueryAsync(ctx => ctx.ProjectHoldEvents.AsNoTracking()
                .Where(h => h.ProjectId == projectId)
                .OrderByDescending(h => h.HeldAt)
                .ToListAsync());
            var risksTask = QueryAsync(ctx => ctx.ProjectRisksAndIssues.AsNoTracking()
                .Where(r => r.ProjectId == projectId)
                .OrderByDescending(r => r.CreatedAt)
                .ToListAsync());
            var docsTask = QueryAsync(ctx => ctx.ProjectDocuments.AsNoTracking()
                .Where(d => d.ProjectId == projectId)
                .OrderByDescending(d => d.CreatedAt)
                .ToListAsync());
            var closeoutTask = QueryAsync(ctx => ctx.ProjectCloseouts.AsNoTracking()
                .FirstOrDefaultAsync(c => c.ProjectId == projectId));
            var jobsTask = QueryAsync(ctx => ctx.JobCards
                .Include(j => j.Equipment)
                .Include(j => j.AssignedTechnician)
                .Include(j => j.JobTasks).ThenInclude(t => t.AssignedTechnician)
                .Include(j => j.JobCardParts)
                .AsNoTracking()
                .Where(j => j.ProjectId == projectId && j.Status != JobStatus.Cancelled)
                .OrderByDescending(j => j.CreatedAt)
                .ToListAsync());

            await Task.WhenAll(
                defaultsTask, projectTask, phasesTask, wpsTask, milestonesTask,
                baselinesTask, crsTask, holdsTask, risksTask, docsTask, closeoutTask, jobsTask);

            var project = projectTask.Result;
            if (project == null)
                throw new KeyNotFoundException($"Project #{projectId} not found.");

            var (currency, defaultLaborRate) = defaultsTask.Result;
            var jobCards = jobsTask.Result;
            var jobIds = jobCards.Select(j => j.Id).ToHashSet();

            // Wave 2: Load Users, POs, Expenses, Split Allocations, Quotations, and Invoices IN PARALLEL
            var usersTask = QueryAsync(ctx => ctx.Users.AsNoTracking()
                .Where(u => !project.TenantId.HasValue || u.TenantId == project.TenantId)
                .ToListAsync());
            var posTask = QueryAsync(ctx => ctx.PurchaseOrders
                .Include(po => po.Supplier)
                .Include(po => po.Items)
                .AsNoTracking()
                .Where(po => po.Status != PurchaseOrderStatus.Cancelled &&
                             po.Status != PurchaseOrderStatus.Rejected &&
                             po.PoType != PurchaseOrderType.InventoryReplenishment &&
                             (po.ProjectId == project.Id ||
                              (po.JobCardId.HasValue && jobIds.Contains(po.JobCardId.Value)) ||
                              po.Items.Any(i => i.ProjectId == project.Id)))
                .ToListAsync());
            var expensesTask = QueryAsync(ctx => ctx.Expenses.AsNoTracking()
                .Where(e => e.ProjectId == project.Id || (e.JobCardId.HasValue && jobIds.Contains(e.JobCardId.Value)))
                .OrderByDescending(e => e.ExpenseDate)
                .ToListAsync());
            var splitsTask = QueryAsync(ctx => ctx.ProjectCostAllocations
                .Include(a => a.Expense)
                .AsNoTracking()
                .Where(a => a.ProjectId == project.Id)
                .OrderByDescending(a => a.CreatedAt)
                .ToListAsync());
            var quotesTask = QueryAsync(ctx => ctx.Quotations.AsNoTracking()
                .Where(q => q.ProjectId == project.Id || (q.JobCardId.HasValue && jobIds.Contains(q.JobCardId.Value)))
                .OrderByDescending(q => q.QuoteDate)
                .ToListAsync());
            var invoicesTask = QueryAsync(ctx => ctx.Invoices
                .Include(i => i.Payments)
                .Include(i => i.CreditNotes)
                .AsNoTracking()
                .Where(i => i.PaymentStatus != InvoicePaymentStatus.Cancelled &&
                            (i.ProjectId == project.Id || (i.JobCardId.HasValue && jobIds.Contains(i.JobCardId.Value))))
                .OrderByDescending(i => i.InvoiceDate)
                .ToListAsync());

            await Task.WhenAll(usersTask, posTask, expensesTask, splitsTask, quotesTask, invoicesTask);

            var slice = new ProjectDataSlice
            {
                Users = usersTask.Result,
                Phases = phasesTask.Result,
                WorkPackages = wpsTask.Result,
                Milestones = milestonesTask.Result,
                Baselines = baselinesTask.Result,
                ChangeRequests = crsTask.Result,
                HoldEvents = holdsTask.Result,
                RisksIssues = risksTask.Result,
                Documents = docsTask.Result,
                Closeout = closeoutTask.Result,
                JobCards = jobCards,
                CandidatePos = posTask.Result,
                DirectAndJobExpenses = expensesTask.Result,
                SplitAllocations = splitsTask.Result,
                Quotations = quotesTask.Result,
                Invoices = invoicesTask.Result
            };

            // Wave 3: Compute Cash Disbursed from VendorBills & LedgerEntries only if needed
            decimal cashDisbursed = await ComputeCashDisbursedAsync(project.Id, slice);
            return AssembleDossier(project, currency, defaultLaborRate, slice, cashDisbursed);
        }

        private async Task<decimal> ComputeCashDisbursedAsync(int projectId, ProjectDataSlice slice)
        {
            var jobsById = slice.JobCards.ToDictionary(j => j.Id, j => j);
            var projectPoIds = new HashSet<int>();
            var poProjectShare = new Dictionary<int, decimal>();
            var seenPoItemIds = new HashSet<int>();

            foreach (var po in slice.CandidatePos)
            {
                decimal poTotalVal = po.Items.Sum(i => i.QuantityOrdered * i.UnitCost);
                decimal projectLineVal = 0m;
                foreach (var item in po.Items)
                {
                    if (!seenPoItemIds.Add(item.Id)) continue;
                    int? effProjId = item.ProjectId
                        ?? po.ProjectId
                        ?? (po.JobCardId.HasValue && jobsById.TryGetValue(po.JobCardId.Value, out var jc) ? jc.ProjectId : null);
                    if (effProjId != projectId) continue;
                    projectPoIds.Add(po.Id);
                    projectLineVal += item.QuantityOrdered * item.UnitCost;
                }
                if (projectLineVal > 0m)
                    poProjectShare[po.Id] = poTotalVal > 0m ? Math.Min(1m, projectLineVal / poTotalVal) : 1m;
            }

            var directExpIds = slice.DirectAndJobExpenses.Select(e => e.Id).ToHashSet();
            var splitExpShares = new Dictionary<int, decimal>();
            foreach (var a in slice.SplitAllocations)
            {
                if (a.Expense == null || directExpIds.Contains(a.ExpenseId)) continue;
                decimal share = a.Expense.Amount > 0m ? Math.Min(1m, a.AllocatedAmount / a.Expense.Amount) : 0m;
                splitExpShares[a.ExpenseId] = splitExpShares.GetValueOrDefault(a.ExpenseId) + share;
            }

            var allTrackedExpIds = directExpIds.Union(splitExpShares.Keys).ToHashSet();
            if (!projectPoIds.Any() && !allTrackedExpIds.Any()) return 0m;

            using var context = _factory.CreateDbContext();
            var vbShareById = new Dictionary<int, decimal>();
            if (projectPoIds.Any())
            {
                var vbs = await context.VendorBills.AsNoTracking()
                    .Where(b => b.PurchaseOrderId.HasValue && projectPoIds.Contains(b.PurchaseOrderId.Value))
                    .Select(b => new { b.Id, PoId = b.PurchaseOrderId!.Value })
                    .ToListAsync();
                foreach (var vb in vbs)
                    vbShareById[vb.Id] = poProjectShare.GetValueOrDefault(vb.PoId, 1m);
            }

            var vbIds = vbShareById.Keys.ToHashSet();
            if (!vbIds.Any() && !allTrackedExpIds.Any()) return 0m;

            var ledgerOut = await context.LedgerEntries.AsNoTracking()
                .Where(l => l.Type == LedgerTransactionType.Expense &&
                            ((l.VendorBillId.HasValue && vbIds.Contains(l.VendorBillId.Value)) ||
                             (l.ExpenseId.HasValue && allTrackedExpIds.Contains(l.ExpenseId.Value))))
                .ToListAsync();

            decimal cashDisbursed = 0m;
            foreach (var l in ledgerOut)
            {
                if (l.VendorBillId.HasValue && vbShareById.TryGetValue(l.VendorBillId.Value, out var share))
                    cashDisbursed += Math.Round(l.Amount * share, 2);
                else if (l.ExpenseId.HasValue)
                {
                    if (directExpIds.Contains(l.ExpenseId.Value))
                        cashDisbursed += l.Amount;
                    else if (splitExpShares.TryGetValue(l.ExpenseId.Value, out var eShare))
                        cashDisbursed += Math.Round(l.Amount * eShare, 2);
                }
            }
            return Math.Round(cashDisbursed, 2);
        }

        private ProjectDossierDto AssembleDossier(
            Project project,
            string currency,
            decimal defaultLaborRate,
            ProjectDataSlice slice,
            decimal cashDisbursed)
        {
            decimal fallbackCostRate = Math.Round(defaultLaborRate * 0.5m, 2);

            var usersById = slice.Users.ToDictionary(u => u.Id, u => u);
            var phases = slice.Phases;
            var phasesById = phases.ToDictionary(ph => ph.Id, ph => ph);
            var workPackages = slice.WorkPackages;
            var wpsById = workPackages.ToDictionary(wp => wp.Id, wp => wp);
            var milestones = slice.Milestones;
            var milestonesById = milestones.ToDictionary(m => m.Id, m => m);
            var baselines = slice.Baselines;
            var changeRequests = slice.ChangeRequests;
            var holdEvents = slice.HoldEvents;
            var risksIssues = slice.RisksIssues;
            var documents = slice.Documents;
            var closeout = slice.Closeout;
            var jobCards = slice.JobCards;
            var jobIds = jobCards.Select(j => j.Id).ToHashSet();
            var jobsById = jobCards.ToDictionary(j => j.Id, j => j);

            // ── Authoritative PO Items (deduplicated strictly by PurchaseOrderItem.Id, excluding InventoryReplenishment) ──
            var candidatePos = slice.CandidatePos;

            var attributedPoLines = new List<(PurchaseOrder Po, PurchaseOrderItem Item, int? EffectiveWpId, decimal Committed, decimal Accrued)>();
            var seenPoItemIds = new HashSet<int>();
            var projectPoIds = new HashSet<int>();
            var poProjectShare = new Dictionary<int, decimal>();

            foreach (var po in candidatePos)
            {
                decimal poTotalVal = po.Items.Sum(i => i.QuantityOrdered * i.UnitCost);
                decimal projectLineVal = 0m;

                foreach (var item in po.Items)
                {
                    if (!seenPoItemIds.Add(item.Id)) continue;

                    // Precedence: Item.ProjectId -> PO.ProjectId -> PO.JobCard.ProjectId
                    int? effProjId = item.ProjectId
                        ?? po.ProjectId
                        ?? (po.JobCardId.HasValue && jobsById.TryGetValue(po.JobCardId.Value, out var jc) ? jc.ProjectId : null);

                    if (effProjId != project.Id) continue;

                    int? effWpId = item.WorkPackageId
                        ?? po.WorkPackageId
                        ?? (po.JobCardId.HasValue && jobsById.TryGetValue(po.JobCardId.Value, out var jc2) ? jc2.WorkPackageId : null);

                    int remainingQty = Math.Max(0, item.QuantityOrdered - item.QuantityReceived);
                    decimal committed = po.Status is PurchaseOrderStatus.Approved or PurchaseOrderStatus.PartiallyReceived
                        ? Math.Round(remainingQty * item.UnitCost, 2)
                        : 0m;
                    decimal accrued = po.Status is PurchaseOrderStatus.PartiallyReceived or PurchaseOrderStatus.Received
                        ? Math.Round(item.QuantityReceived * item.UnitCost, 2)
                        : 0m;

                    attributedPoLines.Add((po, item, effWpId, committed, accrued));
                    projectPoIds.Add(po.Id);
                    projectLineVal += item.QuantityOrdered * item.UnitCost;
                }

                if (projectLineVal > 0m)
                {
                    poProjectShare[po.Id] = poTotalVal > 0m ? Math.Min(1m, projectLineVal / poTotalVal) : 1m;
                }
            }

            // ── Authoritative Expenses & Split Allocations (strictly zero double-counting) ──
            var directAndJobExpenses = slice.DirectAndJobExpenses;
            var splitAllocations = slice.SplitAllocations;

            var expenseItems = new List<ProjectExpenseItemDto>();
            var directExpIds = new HashSet<int>();
            decimal actualDirectExpenses = 0m;
            decimal actualAllocatedExpenses = 0m;

            foreach (var e in directAndJobExpenses)
            {
                if (!directExpIds.Add(e.Id)) continue;
                int? wpId = e.WorkPackageId
                    ?? (e.JobCardId.HasValue && jobsById.TryGetValue(e.JobCardId.Value, out var jc) ? jc.WorkPackageId : null);
                actualDirectExpenses += e.Amount;
                expenseItems.Add(new ProjectExpenseItemDto
                {
                    ExpenseId = e.Id,
                    AttributionType = e.JobCardId.HasValue ? "JobLinked" : "Direct",
                    ExpenseDate = e.ExpenseDate,
                    Category = e.Category.ToString(),
                    Description = e.Description,
                    WorkPackageId = wpId,
                    WorkPackageCode = wpId.HasValue && wpsById.TryGetValue(wpId.Value, out var wp) ? wp.Code : null,
                    JobCardId = e.JobCardId,
                    JobNumber = e.JobCardId.HasValue && jobsById.TryGetValue(e.JobCardId.Value, out var jn) ? jn.JobNumber : null,
                    FullExpenseAmount = e.Amount,
                    AttributedAmount = e.Amount,
                    AllocationPercent = 100m
                });
            }

            var splitExpShares = new Dictionary<int, decimal>();
            foreach (var a in splitAllocations)
            {
                if (a.Expense == null || directExpIds.Contains(a.ExpenseId)) continue; // Hard guard against double-counting
                actualAllocatedExpenses += a.AllocatedAmount;
                splitExpShares[a.ExpenseId] = splitExpShares.GetValueOrDefault(a.ExpenseId, 0m) + (a.AllocationPercent / 100m);
                expenseItems.Add(new ProjectExpenseItemDto
                {
                    ExpenseId = a.ExpenseId,
                    AllocationId = a.Id,
                    AttributionType = "SplitAllocation",
                    ExpenseDate = a.Expense.ExpenseDate,
                    Category = a.Expense.Category.ToString(),
                    Description = a.Expense.Description,
                    WorkPackageId = a.WorkPackageId,
                    WorkPackageCode = a.WorkPackageId.HasValue && wpsById.TryGetValue(a.WorkPackageId.Value, out var wp) ? wp.Code : null,
                    FullExpenseAmount = a.Expense.Amount,
                    AttributedAmount = a.AllocatedAmount,
                    AllocationPercent = a.AllocationPercent
                });
            }

            // ── Job-Level Live Labour + Stock Parts (Issued vs Reserved) ──
            bool usesEstimatedLaborRate = false;
            decimal totalActualLabour = 0m;
            decimal totalActualMaterials = 0m;
            decimal totalCommittedReservedStock = 0m;
            decimal totalLoggedHours = 0m;

            // Per-WorkPackage accumulator
            var wpCommitted = new Dictionary<int, decimal>();
            var wpLabour = new Dictionary<int, decimal>();
            var wpMaterials = new Dictionary<int, decimal>();
            var wpSubcontract = new Dictionary<int, decimal>();
            var wpExpenses = new Dictionary<int, decimal>();
            var wpLoggedHrs = new Dictionary<int, decimal>();
            var wpJobsMap = new Dictionary<int, List<JobCard>>();

            var jobDtos = new List<ProjectJobCardLinkDto>();
            foreach (var j in jobCards)
            {
                decimal loggedMins = j.JobTasks.Sum(t => t.ActualDurationMinutes);
                decimal loggedHrs = Math.Round(loggedMins / 60m, 2);
                totalLoggedHours += loggedHrs;

                decimal jobLabour;
                if (j.Status == JobStatus.Completed)
                {
                    jobLabour = j.LaborCost;
                }
                else
                {
                    jobLabour = 0m;
                    foreach (var t in j.JobTasks)
                    {
                        if (t.ActualDurationMinutes <= 0) continue;
                        decimal rate = t.AssignedTechnician?.HourlyRate > 0 ? t.AssignedTechnician.HourlyRate
                            : j.AssignedTechnician?.HourlyRate > 0 ? j.AssignedTechnician.HourlyRate
                            : fallbackCostRate;
                        if (!(t.AssignedTechnician?.HourlyRate > 0 || j.AssignedTechnician?.HourlyRate > 0))
                            usesEstimatedLaborRate = true;
                        jobLabour += Math.Round((t.ActualDurationMinutes / 60m) * rate, 2);
                    }
                }

                decimal jobIssuedParts = j.JobCardParts
                    .Where(p => p.IsIssued)
                    .Sum(p => Math.Round(Math.Max(0, p.QuantityUsed - p.QuantityReturned) * p.UnitCostSnapshot, 2));

                decimal jobReservedParts = j.JobCardParts
                    .Where(p => !p.IsIssued && p.QuantityReserved > 0)
                    .Sum(p => Math.Round(p.QuantityReserved * p.UnitCostSnapshot, 2));

                decimal jobPoCommitted = attributedPoLines.Where(l => l.Po.JobCardId == j.Id).Sum(l => l.Committed);
                decimal jobPoAccrued = attributedPoLines.Where(l => l.Po.JobCardId == j.Id).Sum(l => l.Accrued);
                decimal jobLinkedExps = directAndJobExpenses.Where(e => e.JobCardId == j.Id).Sum(e => e.Amount);

                totalActualLabour += jobLabour;
                totalActualMaterials += jobIssuedParts;
                totalCommittedReservedStock += jobReservedParts;

                if (j.WorkPackageId.HasValue)
                {
                    int wpid = j.WorkPackageId.Value;
                    wpLabour[wpid] = wpLabour.GetValueOrDefault(wpid) + jobLabour;
                    wpMaterials[wpid] = wpMaterials.GetValueOrDefault(wpid) + jobIssuedParts;
                    wpCommitted[wpid] = wpCommitted.GetValueOrDefault(wpid) + jobReservedParts;
                    wpLoggedHrs[wpid] = wpLoggedHrs.GetValueOrDefault(wpid) + loggedHrs;
                    if (!wpJobsMap.ContainsKey(wpid)) wpJobsMap[wpid] = new List<JobCard>();
                    wpJobsMap[wpid].Add(j);
                }

                jobDtos.Add(new ProjectJobCardLinkDto
                {
                    Id = j.Id,
                    JobNumber = j.JobNumber ?? $"#{j.Id}",
                    Description = j.Description,
                    WorkPackageId = j.WorkPackageId,
                    WorkPackageCode = j.WorkPackageId.HasValue && wpsById.TryGetValue(j.WorkPackageId.Value, out var wp) ? wp.Code : null,
                    EquipmentId = j.EquipmentId,
                    EquipmentName = j.Equipment?.Name,
                    Status = j.Status,
                    Priority = j.Priority,
                    ScheduledStartDate = j.ScheduledStartDate,
                    ScheduledEndDate = j.ScheduledEndDate,
                    EstimatedLaborHours = j.EstimatedLaborHours,
                    LoggedHours = loggedHrs,
                    AccruedCost = Math.Round(jobLabour + jobIssuedParts + jobPoAccrued + jobLinkedExps, 2),
                    CommittedCost = Math.Round(jobReservedParts + jobPoCommitted, 2),
                    CompletedTasks = j.JobTasks.Count(t => t.IsCompleted || t.TaskStatus == JobTaskStatus.Completed),
                    TotalTasks = j.JobTasks.Count
                });
            }

            // Accumulate PO & Expenses into WorkPackages
            decimal totalCommittedPo = 0m;
            decimal totalActualDirectPo = 0m;
            decimal totalActualSubcontractPo = 0m;

            foreach (var line in attributedPoLines)
            {
                totalCommittedPo += line.Committed;
                if (line.Po.PoType == PurchaseOrderType.Subcontracting)
                    totalActualSubcontractPo += line.Accrued;
                else
                    totalActualDirectPo += line.Accrued;

                if (line.EffectiveWpId.HasValue)
                {
                    int wpid = line.EffectiveWpId.Value;
                    wpCommitted[wpid] = wpCommitted.GetValueOrDefault(wpid) + line.Committed;
                    if (line.Po.PoType == PurchaseOrderType.Subcontracting)
                        wpSubcontract[wpid] = wpSubcontract.GetValueOrDefault(wpid) + line.Accrued;
                    else
                        wpMaterials[wpid] = wpMaterials.GetValueOrDefault(wpid) + line.Accrued;
                }
            }

            foreach (var ex in expenseItems)
            {
                if (ex.WorkPackageId.HasValue)
                {
                    wpExpenses[ex.WorkPackageId.Value] = wpExpenses.GetValueOrDefault(ex.WorkPackageId.Value) + ex.AttributedAmount;
                }
            }

            // ── Authoritative Quotations, Invoices, Payments & Credit Notes (preloaded in slice) ──
            var quotations = slice.Quotations;
            var invoices = slice.Invoices;

            decimal grossInvoiced = invoices.Sum(i => Math.Max(0m, i.Subtotal - i.DiscountAmount));
            decimal creditNotesTotal = invoices.SelectMany(i => i.CreditNotes)
                .Where(c => c.Status != CreditNoteStatus.Voided)
                .Sum(c => c.Subtotal);
            decimal netInvoiced = Math.Max(0m, grossInvoiced - creditNotesTotal);
            decimal cashReceived = invoices.SelectMany(i => i.Payments).Sum(p => p.Amount);
            decimal outstandingReceivables = invoices.Sum(i => i.Balance);

            // ── Budget & Approved Change Requests ──
            decimal approvedCrDelta = changeRequests
                .Where(cr => cr.Status == ChangeRequestStatus.Approved)
                .Sum(cr => cr.TotalCostImpact);
            decimal wpOriginalSum = workPackages.Where(w => w.Status != WorkPackageStatus.Cancelled).Sum(w => w.OriginalTotalBudget);
            decimal originalBudget = project.IsBaselined || project.OriginalBudget > 0 ? project.OriginalBudget : wpOriginalSum;
            decimal revisedBudget = Math.Round(originalBudget + approvedCrDelta, 2);

            decimal totalCommitted = Math.Round(totalCommittedPo + totalCommittedReservedStock, 2);
            decimal totalActual = Math.Round(
                totalActualLabour + totalActualMaterials + totalActualDirectPo +
                totalActualSubcontractPo + actualDirectExpenses + actualAllocatedExpenses, 2);
            decimal totalExposure = Math.Round(totalActual + totalCommitted, 2);
            decimal remainingBudget = Math.Round(revisedBudget - totalExposure, 2);

            // ── Weighted Progress Calculation (Zero Naive Averages) ──
            var progressWarnings = new List<string>();
            var activeWps = workPackages.Where(w => w.Status != WorkPackageStatus.Cancelled).ToList();
            var wpDtos = new List<WorkPackageSummaryDto>();

            decimal totalWeightNumerator = 0m;
            decimal totalWeightDenominator = 0m;
            decimal totalPlannedHours = 0m;
            decimal totalEarnedHours = 0m;
            decimal totalEarnedValue = 0m;

            foreach (var wp in workPackages)
            {
                var wpJobs = wpJobsMap.GetValueOrDefault(wp.Id, new List<JobCard>());
                decimal wpProg;
                string basis;

                if (wp.Status == WorkPackageStatus.Completed)
                {
                    wpProg = 100m;
                    basis = "Completed";
                }
                else if (wp.Status == WorkPackageStatus.Cancelled)
                {
                    wpProg = 0m;
                    basis = "Cancelled";
                }
                else
                {
                    var allTasks = wpJobs.SelectMany(j => j.JobTasks).ToList();
                    decimal estTaskMins = allTasks.Sum(t => t.EstimatedDurationMinutes);
                    if (estTaskMins > 0)
                    {
                        decimal compTaskMins = allTasks.Where(t => t.IsCompleted || t.TaskStatus == JobTaskStatus.Completed)
                            .Sum(t => t.EstimatedDurationMinutes);
                        wpProg = Math.Round(compTaskMins / estTaskMins * 100m, 1);
                        basis = "Weighted Task Hours";
                    }
                    else if (wpJobs.Sum(j => j.EstimatedLaborHours) > 0)
                    {
                        decimal totalEstJobHrs = wpJobs.Sum(j => j.EstimatedLaborHours);
                        decimal compEstJobHrs = wpJobs.Where(j => j.Status == JobStatus.Completed).Sum(j => j.EstimatedLaborHours);
                        wpProg = Math.Round(compEstJobHrs / totalEstJobHrs * 100m, 1);
                        basis = "Weighted Job Hours";
                    }
                    else if (wp.ManualPercentComplete.HasValue)
                    {
                        wpProg = Math.Clamp(wp.ManualPercentComplete.Value, 0m, 100m);
                        basis = "Manual Estimate";
                    }
                    else
                    {
                        wpProg = 0m;
                        basis = "Unmeasured";
                    }
                }

                decimal actLab = Math.Round(wpLabour.GetValueOrDefault(wp.Id), 2);
                decimal actMat = Math.Round(wpMaterials.GetValueOrDefault(wp.Id), 2);
                decimal actSub = Math.Round(wpSubcontract.GetValueOrDefault(wp.Id), 2);
                decimal actExp = Math.Round(wpExpenses.GetValueOrDefault(wp.Id), 2);
                decimal actTot = Math.Round(actLab + actMat + actSub + actExp, 2);
                decimal comm = Math.Round(wpCommitted.GetValueOrDefault(wp.Id), 2);

                if (wp.Status != WorkPackageStatus.Cancelled)
                {
                    totalPlannedHours += wp.PlannedHours;
                    totalEarnedHours += Math.Round(wp.PlannedHours * (wpProg / 100m), 2);
                    totalEarnedValue += Math.Round(wp.RevisedTotalBudget * (wpProg / 100m), 2);

                    decimal weight = project.ProgressMethod switch
                    {
                        ProjectProgressMethod.BudgetCostWeighted => wp.RevisedTotalBudget,
                        ProjectProgressMethod.ManualPackageWeight => wp.WeightPercent ?? 0m,
                        _ => wp.PlannedHours
                    };

                    if (weight <= 0m)
                    {
                        progressWarnings.Add($"Work Package {wp.Code} ({wp.Name}) has zero weight under {project.ProgressMethod}; excluded from weighted progress denominator.");
                    }
                    else
                    {
                        totalWeightNumerator += weight * wpProg;
                        totalWeightDenominator += weight;
                    }
                }

                phasesById.TryGetValue(wp.ProjectPhaseId, out var ph);
                wpDtos.Add(new WorkPackageSummaryDto
                {
                    Id = wp.Id,
                    ProjectId = wp.ProjectId,
                    ProjectPhaseId = wp.ProjectPhaseId,
                    PhaseCode = ph?.Code ?? "—",
                    PhaseName = ph?.Name ?? "—",
                    ParentWorkPackageId = wp.ParentWorkPackageId,
                    ParentWorkPackageCode = wp.ParentWorkPackageId.HasValue && wpsById.TryGetValue(wp.ParentWorkPackageId.Value, out var pwp) ? pwp.Code : null,
                    Code = wp.Code,
                    Name = wp.Name,
                    Description = wp.Description,
                    DeliverableSummary = wp.DeliverableSummary,
                    OwnerId = wp.OwnerId,
                    OwnerName = wp.OwnerId != null ? ResolveUserName(wp.OwnerId, usersById) : null,
                    DependsOnWorkPackageId = wp.DependsOnWorkPackageId,
                    DependsOnWorkPackageCode = wp.DependsOnWorkPackageId.HasValue && wpsById.TryGetValue(wp.DependsOnWorkPackageId.Value, out var dwp) ? dwp.Code : null,
                    PlannedHours = wp.PlannedHours,
                    ActualLoggedHours = Math.Round(wpLoggedHrs.GetValueOrDefault(wp.Id), 2),
                    WeightPercent = wp.WeightPercent,
                    OriginalBudgetLabour = wp.OriginalBudgetLabour,
                    OriginalBudgetMaterials = wp.OriginalBudgetMaterials,
                    OriginalBudgetSubcontracting = wp.OriginalBudgetSubcontracting,
                    OriginalBudgetExpenses = wp.OriginalBudgetExpenses,
                    OriginalTotalBudget = wp.OriginalTotalBudget,
                    RevisedBudgetLabour = wp.RevisedBudgetLabour,
                    RevisedBudgetMaterials = wp.RevisedBudgetMaterials,
                    RevisedBudgetSubcontracting = wp.RevisedBudgetSubcontracting,
                    RevisedBudgetExpenses = wp.RevisedBudgetExpenses,
                    RevisedTotalBudget = wp.RevisedTotalBudget,
                    CommittedCost = comm,
                    ActualLabourCost = actLab,
                    ActualMaterialsCost = actMat,
                    ActualSubcontractingCost = actSub,
                    ActualExpensesCost = actExp,
                    ActualTotalCost = actTot,
                    RemainingBudget = Math.Round(wp.RevisedTotalBudget - (actTot + comm), 2),
                    BaselineStartDate = wp.BaselineStartDate,
                    BaselineEndDate = wp.BaselineEndDate,
                    PlannedStartDate = wp.PlannedStartDate,
                    PlannedEndDate = wp.PlannedEndDate,
                    ActualStartDate = wp.ActualStartDate,
                    ActualEndDate = wp.ActualEndDate,
                    ManualPercentComplete = wp.ManualPercentComplete,
                    CalculatedProgressPercent = wpProg,
                    ProgressBasis = basis,
                    Status = wp.Status,
                    LinkedJobCardsCount = wpJobs.Count
                });
            }

            if (project.ProgressMethod == ProjectProgressMethod.ManualPackageWeight && activeWps.Any())
            {
                decimal weightSum = activeWps.Sum(w => w.WeightPercent ?? 0m);
                if (Math.Abs(weightSum - 100m) > 0.5m)
                    progressWarnings.Add($"Manual package weights currently sum to {weightSum:0.##}% (expected 100%).");
            }
            if (!activeWps.Any())
                progressWarnings.Add("No active work packages defined yet.");

            decimal weightedProgress = totalWeightDenominator > 0m
                ? Math.Round(totalWeightNumerator / totalWeightDenominator, 1)
                : (project.Status is ProjectStatus.Completed or ProjectStatus.Closed ? 100m : 0m);

            // Earned Value & Forecast at Completion (EAC / ETC)
            decimal earnedValue = totalEarnedValue > 0m
                ? Math.Round(totalEarnedValue, 2)
                : Math.Round(revisedBudget * (weightedProgress / 100m), 2);
            decimal? cpi = (totalActual > 0m && earnedValue > 0m) ? Math.Round(earnedValue / totalActual, 2) : null;

            decimal etc;
            decimal eac;
            string forecastMethod;
            if (project.ManualEstimateToComplete.HasValue)
            {
                etc = Math.Round(Math.Max(0m, project.ManualEstimateToComplete.Value), 2);
                eac = Math.Round(totalActual + totalCommitted + etc, 2);
                forecastMethod = "PM Bottom-Up Forecast";
            }
            else if (weightedProgress >= 10m && cpi.HasValue && cpi.Value > 0.2m && revisedBudget > 0m)
            {
                decimal cpiEac = Math.Round(revisedBudget / cpi.Value, 2);
                eac = Math.Max(totalExposure, cpiEac);
                etc = Math.Round(Math.Max(0m, eac - totalExposure), 2);
                forecastMethod = $"CPI-Adjusted (CPI {cpi.Value:0.00})";
            }
            else
            {
                decimal budgetRem = Math.Max(0m, revisedBudget - earnedValue);
                etc = Math.Round(Math.Max(0m, budgetRem - totalCommitted), 2);
                eac = Math.Round(totalActual + totalCommitted + etc, 2);
                forecastMethod = "Budget-Remaining Baseline";
            }
            decimal vac = Math.Round(revisedBudget - eac, 2);

            decimal commercialBasis = netInvoiced > 0m ? netInvoiced : project.ContractValue;
            decimal accrualMargin = Math.Round(commercialBasis - totalActual, 2);
            decimal accrualMarginPct = commercialBasis > 0m ? Math.Round(accrualMargin / commercialBasis * 100m, 1) : 0m;

            // Phase summaries
            var phaseDtos = phases.Select(ph =>
            {
                var phWps = wpDtos.Where(w => w.ProjectPhaseId == ph.Id && w.Status != WorkPackageStatus.Cancelled).ToList();
                decimal phDenom = phWps.Sum(w => project.ProgressMethod == ProjectProgressMethod.BudgetCostWeighted ? w.RevisedTotalBudget : (w.PlannedHours > 0 ? w.PlannedHours : 1m));
                decimal phProg = phDenom > 0
                    ? Math.Round(phWps.Sum(w => (project.ProgressMethod == ProjectProgressMethod.BudgetCostWeighted ? w.RevisedTotalBudget : (w.PlannedHours > 0 ? w.PlannedHours : 1m)) * w.CalculatedProgressPercent) / phDenom, 1)
                    : (ph.Status == ProjectPhaseStatus.Completed ? 100m : 0m);
                return new ProjectPhaseDto
                {
                    Id = ph.Id,
                    ProjectId = ph.ProjectId,
                    Code = ph.Code,
                    Name = ph.Name,
                    Description = ph.Description,
                    Sequence = ph.Sequence,
                    DependsOnPhaseId = ph.DependsOnPhaseId,
                    DependsOnPhaseCode = ph.DependsOnPhaseId.HasValue && phasesById.TryGetValue(ph.DependsOnPhaseId.Value, out var dp) ? dp.Code : null,
                    BaselineStartDate = ph.BaselineStartDate,
                    BaselineEndDate = ph.BaselineEndDate,
                    PlannedStartDate = ph.PlannedStartDate,
                    PlannedEndDate = ph.PlannedEndDate,
                    ActualStartDate = ph.ActualStartDate,
                    ActualEndDate = ph.ActualEndDate,
                    OriginalBudget = ph.OriginalBudget > 0 ? ph.OriginalBudget : phWps.Sum(w => w.OriginalTotalBudget),
                    RevisedBudget = ph.RevisedBudget > 0 ? ph.RevisedBudget : phWps.Sum(w => w.RevisedTotalBudget),
                    CommittedCost = Math.Round(phWps.Sum(w => w.CommittedCost), 2),
                    ActualCost = Math.Round(phWps.Sum(w => w.ActualTotalCost), 2),
                    WeightedProgressPercent = phProg,
                    WeightPercent = ph.WeightPercent,
                    Status = ph.Status
                };
            }).ToList();

            // Hold history & duration
            var nowUtc = DateTime.UtcNow;
            var holdDtos = holdEvents.Select(h => new ProjectHoldEventDto
            {
                Id = h.Id,
                InitiatedBy = h.InitiatedBy,
                Reason = h.Reason,
                HeldAt = h.HeldAt,
                HeldByName = ResolveUserName(h.HeldById, usersById),
                CascadeJobCardsHeld = h.CascadeJobCardsHeld,
                ResumedAt = h.ResumedAt,
                ResumedByName = h.ResumedById != null ? ResolveUserName(h.ResumedById, usersById) : null,
                ResumeNotes = h.ResumeNotes,
                ScheduleShiftDaysApplied = h.ScheduleShiftDaysApplied,
                DurationDays = Math.Max(0, (int)Math.Ceiling(((h.ResumedAt ?? nowUtc) - h.HeldAt).TotalDays))
            }).ToList();

            int? scheduleVarDays = null;
            if (project.BaselineEndDate.HasValue && (project.ActualEndDate.HasValue || project.PlannedEndDate.HasValue))
            {
                var compareEnd = project.ActualEndDate ?? project.PlannedEndDate!.Value;
                scheduleVarDays = (int)Math.Round((compareEnd.Date - project.BaselineEndDate.Value.Date).TotalDays);
            }

            // Closeout Readiness Evaluation
            int openWps = activeWps.Count(w => w.Status != WorkPackageStatus.Completed);
            int openJobs = jobCards.Count(j => j.Status != JobStatus.Completed);
            int openCritIssues = risksIssues.Count(r => r.RecordType == RiskIssueType.Issue &&
                r.Impact >= RiskImpact.High && r.Status is not (RiskIssueStatus.Resolved or RiskIssueStatus.Closed));
            int approvedHandoverDocs = documents.Count(d => d.Category == ProjectDocumentCategory.HandoverPack && d.ApprovalStatus == ProjectDocumentApprovalStatus.Approved);
            var blockers = new List<string>();
            if (openWps > 0) blockers.Add($"{openWps} work package(s) still open.");
            if (openJobs > 0) blockers.Add($"{openJobs} linked job card(s) not yet completed.");
            if (totalCommitted > 0m) blockers.Add($"Open PO/stock commitments of {currency} {totalCommitted:N2} remain unreconciled.");
            if (openCritIssues > 0) blockers.Add($"{openCritIssues} high/critical project issue(s) unresolved.");

            return new ProjectDossierDto
            {
                Currency = currency,
                Id = project.Id,
                ProjectCode = project.ProjectCode,
                Name = project.Name,
                Description = project.Description,
                ScopeStatement = project.ScopeStatement,
                CustomerId = project.CustomerId,
                CustomerName = project.Customer?.Name ?? "Unknown",
                ContractId = project.ContractId,
                ContractTitle = project.Contract?.Title,
                ContractNumber = project.Contract?.ContractNumber,
                ProjectManagerId = project.ProjectManagerId,
                ProjectManagerName = project.ProjectManager != null ? FormatUser(project.ProjectManager) : null,
                Status = project.Status,
                ProgressMethod = project.ProgressMethod,
                IsBaselined = project.IsBaselined,
                CurrentBaselineNumber = project.CurrentBaselineNumber,
                BaselineStartDate = project.BaselineStartDate,
                BaselineEndDate = project.BaselineEndDate,
                PlannedStartDate = project.PlannedStartDate,
                PlannedEndDate = project.PlannedEndDate,
                ActualStartDate = project.ActualStartDate,
                ActualEndDate = project.ActualEndDate,
                ScheduleVarianceDays = scheduleVarDays,
                CumulativeHoldDays = holdDtos.Sum(h => h.DurationDays),
                ActiveHold = holdDtos.FirstOrDefault(h => h.ResumedAt == null),
                ManualEstimateToComplete = project.ManualEstimateToComplete,
                EtcOverrideNotes = project.EtcOverrideNotes,
                Financials = new ProjectFinancialSummaryDto
                {
                    OriginalBudget = Math.Round(originalBudget, 2),
                    ApprovedChangeOrderBudgetDelta = Math.Round(approvedCrDelta, 2),
                    RevisedBudget = revisedBudget,
                    ContractValue = Math.Round(project.ContractValue, 2),
                    CommittedPoCost = Math.Round(totalCommittedPo, 2),
                    CommittedReservedStockCost = Math.Round(totalCommittedReservedStock, 2),
                    TotalCommittedCost = totalCommitted,
                    ActualLabourCost = Math.Round(totalActualLabour, 2),
                    ActualMaterialsCost = Math.Round(totalActualMaterials, 2),
                    ActualDirectPurchaseCost = Math.Round(totalActualDirectPo, 2),
                    ActualSubcontractingCost = Math.Round(totalActualSubcontractPo, 2),
                    ActualDirectExpensesCost = Math.Round(actualDirectExpenses, 2),
                    ActualAllocatedExpensesCost = Math.Round(actualAllocatedExpenses, 2),
                    TotalActualCost = totalActual,
                    UsesEstimatedOpenJobLabourRate = usesEstimatedLaborRate,
                    TotalExposure = totalExposure,
                    RemainingBudget = remainingBudget,
                    BudgetUtilizationPercent = revisedBudget > 0m ? Math.Round(totalExposure / revisedBudget * 100m, 1) : 0m,
                    EarnedValue = earnedValue,
                    CostPerformanceIndex = cpi,
                    EstimateToComplete = etc,
                    ForecastAtCompletion = eac,
                    VarianceAtCompletion = vac,
                    ForecastMethod = forecastMethod,
                    GrossInvoicedRevenue = Math.Round(grossInvoiced, 2),
                    CreditNotesIssued = Math.Round(creditNotesTotal, 2),
                    NetInvoicedRevenue = Math.Round(netInvoiced, 2),
                    CashReceived = Math.Round(cashReceived, 2),
                    OutstandingReceivables = Math.Round(outstandingReceivables, 2),
                    CashDisbursed = Math.Round(cashDisbursed, 2),
                    NetCashPosition = Math.Round(cashReceived - cashDisbursed, 2),
                    AccrualGrossMargin = accrualMargin,
                    AccrualGrossMarginPercent = accrualMarginPct
                },
                Progress = new ProjectProgressSummaryDto
                {
                    Method = project.ProgressMethod,
                    MethodLabel = project.ProgressMethod switch
                    {
                        ProjectProgressMethod.BudgetCostWeighted => "Budget-Cost Weighted (Earned Value)",
                        ProjectProgressMethod.ManualPackageWeight => "Manual Package Weighting",
                        _ => "Planned-Hours Weighted"
                    },
                    WeightedProgressPercent = weightedProgress,
                    TotalPlannedHours = Math.Round(totalPlannedHours, 2),
                    EarnedHours = Math.Round(totalEarnedHours, 2),
                    ActualLoggedHours = Math.Round(totalLoggedHours, 2),
                    CompletedWorkPackages = activeWps.Count(w => w.Status == WorkPackageStatus.Completed),
                    ActiveWorkPackages = activeWps.Count,
                    CompletedMilestones = milestones.Count(m => m.Status == MilestoneStatus.Achieved),
                    TotalMilestones = milestones.Count,
                    DataQualityWarnings = progressWarnings
                },
                Phases = phaseDtos,
                WorkPackages = wpDtos,
                Milestones = milestones.Select(m => new ProjectMilestoneDto
                {
                    Id = m.Id,
                    ProjectId = m.ProjectId,
                    ProjectPhaseId = m.ProjectPhaseId,
                    PhaseCode = m.ProjectPhaseId.HasValue && phasesById.TryGetValue(m.ProjectPhaseId.Value, out var ph) ? ph.Code : null,
                    WorkPackageId = m.WorkPackageId,
                    WorkPackageCode = m.WorkPackageId.HasValue && wpsById.TryGetValue(m.WorkPackageId.Value, out var wp) ? wp.Code : null,
                    MilestoneCode = m.MilestoneCode,
                    Name = m.Name,
                    DeliverableDescription = m.DeliverableDescription,
                    Sequence = m.Sequence,
                    BaselineDate = m.BaselineDate,
                    PlannedDate = m.PlannedDate,
                    ActualDate = m.ActualDate,
                    VarianceDays = m.BaselineDate.HasValue
                        ? (int)Math.Round(((m.ActualDate ?? m.PlannedDate).Date - m.BaselineDate.Value.Date).TotalDays)
                        : null,
                    Status = m.Status,
                    IsBillable = m.IsBillable,
                    BillingAmount = m.BillingAmount,
                    BillingPercent = m.BillingPercent,
                    LinkedInvoiceId = m.LinkedInvoiceId,
                    LinkedInvoiceNumber = m.LinkedInvoice?.InvoiceNumber,
                    VerifiedByName = m.VerifiedById != null ? ResolveUserName(m.VerifiedById, usersById) : null,
                    VerifiedAt = m.VerifiedAt,
                    AcceptanceNotes = m.AcceptanceNotes
                }).ToList(),
                Baselines = baselines.Select(b => new ProjectBaselineDto
                {
                    Id = b.Id,
                    BaselineNumber = b.BaselineNumber,
                    Name = b.Name,
                    Reason = b.Reason,
                    ChangeRequestId = b.ChangeRequestId,
                    ChangeNumber = b.ChangeRequest?.ChangeNumber,
                    ApprovedByName = ResolveUserName(b.ApprovedById, usersById),
                    ApprovedAt = b.ApprovedAt,
                    TotalBudget = b.TotalBudget,
                    TotalPlannedHours = b.TotalPlannedHours,
                    PlannedStartDate = b.PlannedStartDate,
                    PlannedEndDate = b.PlannedEndDate
                }).ToList(),
                ChangeRequests = changeRequests.Select(cr => new ProjectChangeRequestDto
                {
                    Id = cr.Id,
                    ProjectId = cr.ProjectId,
                    WorkPackageId = cr.WorkPackageId,
                    WorkPackageCode = cr.WorkPackageId.HasValue && wpsById.TryGetValue(cr.WorkPackageId.Value, out var wp) ? wp.Code : null,
                    ChangeNumber = cr.ChangeNumber,
                    Title = cr.Title,
                    Description = cr.Description,
                    ChangeType = cr.ChangeType,
                    LabourBudgetDelta = cr.LabourBudgetDelta,
                    MaterialsBudgetDelta = cr.MaterialsBudgetDelta,
                    SubcontractingBudgetDelta = cr.SubcontractingBudgetDelta,
                    ExpensesBudgetDelta = cr.ExpensesBudgetDelta,
                    TotalCostImpact = cr.TotalCostImpact,
                    ScheduleImpactDays = cr.ScheduleImpactDays,
                    RevenueImpact = cr.RevenueImpact,
                    LinkedQuotationId = cr.LinkedQuotationId,
                    LinkedQuotationNumber = cr.LinkedQuotation?.QuotationNumber,
                    Status = cr.Status,
                    RequestedById = cr.RequestedById,
                    RequestedByName = ResolveUserName(cr.RequestedById, usersById),
                    ApprovedByName = cr.ApprovedById != null ? ResolveUserName(cr.ApprovedById, usersById) : null,
                    ApprovedAt = cr.ApprovedAt,
                    ClientReference = cr.ClientReference,
                    ApprovalNotes = cr.ApprovalNotes,
                    CreatesNewBaseline = cr.CreatesNewBaseline,
                    CreatedAt = cr.CreatedAt
                }).ToList(),
                HoldEvents = holdDtos,
                RisksAndIssues = risksIssues.Select(r => new ProjectRiskIssueDto
                {
                    Id = r.Id,
                    WorkPackageId = r.WorkPackageId,
                    WorkPackageCode = r.WorkPackageId.HasValue && wpsById.TryGetValue(r.WorkPackageId.Value, out var wp) ? wp.Code : null,
                    Code = r.Code,
                    RecordType = r.RecordType,
                    Title = r.Title,
                    Description = r.Description,
                    Probability = r.Probability,
                    Impact = r.Impact,
                    SeverityScore = r.SeverityScore,
                    MitigationPlan = r.MitigationPlan,
                    OwnerId = r.OwnerId,
                    OwnerName = r.OwnerId != null ? ResolveUserName(r.OwnerId, usersById) : null,
                    DueDate = r.DueDate,
                    Status = r.Status,
                    CostExposureEstimate = r.CostExposureEstimate,
                    ScheduleExposureDays = r.ScheduleExposureDays,
                    CreatedAt = r.CreatedAt
                }).ToList(),
                Documents = documents.Select(d => new ProjectDocumentDto
                {
                    Id = d.Id,
                    ProjectPhaseId = d.ProjectPhaseId,
                    WorkPackageId = d.WorkPackageId,
                    MilestoneId = d.MilestoneId,
                    ChangeRequestId = d.ChangeRequestId,
                    Category = d.Category,
                    DocumentCode = d.DocumentCode,
                    Title = d.Title,
                    VersionNumber = d.VersionNumber,
                    SupersedesDocumentId = d.SupersedesDocumentId,
                    FileName = d.FileName,
                    FilePath = d.FilePath,
                    ContentType = d.ContentType,
                    FileSizeBytes = d.FileSizeBytes,
                    ApprovalStatus = d.ApprovalStatus,
                    ApprovedByName = d.ApprovedById != null ? ResolveUserName(d.ApprovedById, usersById) : null,
                    ApprovedAt = d.ApprovedAt,
                    CreatedAt = d.CreatedAt
                }).ToList(),
                Closeout = closeout == null ? null : new ProjectCloseoutDto
                {
                    Id = closeout.Id,
                    AllWorkPackagesClosed = closeout.AllWorkPackagesClosed,
                    AllJobCardsClosedOrDispositioned = closeout.AllJobCardsClosedOrDispositioned,
                    OpenCommitmentsReconciled = closeout.OpenCommitmentsReconciled,
                    CriticalIssuesResolved = closeout.CriticalIssuesResolved,
                    FinalInvoicingCompleted = closeout.FinalInvoicingCompleted,
                    HandoverDocumentsDelivered = closeout.HandoverDocumentsDelivered,
                    PunchListNotes = closeout.PunchListNotes,
                    LessonsLearned = closeout.LessonsLearned,
                    WarrantyStartDate = closeout.WarrantyStartDate,
                    WarrantyEndDate = closeout.WarrantyEndDate,
                    ClientSignOffName = closeout.ClientSignOffName,
                    ClientSignOffDate = closeout.ClientSignOffDate,
                    InternalApprovedByName = closeout.InternalApprovedById != null ? ResolveUserName(closeout.InternalApprovedById, usersById) : null,
                    ClosedAt = closeout.ClosedAt
                },
                CloseoutReadiness = new ProjectCloseoutReadinessDto
                {
                    OpenWorkPackagesCount = openWps,
                    OpenJobCardsCount = openJobs,
                    OpenCommittedAmount = totalCommitted,
                    OpenCriticalIssuesCount = openCritIssues,
                    ApprovedHandoverDocsCount = approvedHandoverDocs,
                    OutstandingReceivables = Math.Round(outstandingReceivables, 2),
                    ReadyForCloseout = blockers.Count == 0,
                    BlockingItems = blockers
                },
                JobCards = jobDtos,
                ProcurementLines = attributedPoLines.Select(l => new ProjectProcurementLineDto
                {
                    PurchaseOrderId = l.Po.Id,
                    PoNumber = l.Po.PoNumber,
                    SupplierName = l.Po.Supplier?.Name ?? "Unknown Supplier",
                    PoType = l.Po.PoType.ToString(),
                    Status = l.Po.Status.ToString(),
                    OrderDate = l.Po.OrderDate,
                    WorkPackageId = l.EffectiveWpId,
                    WorkPackageCode = l.EffectiveWpId.HasValue && wpsById.TryGetValue(l.EffectiveWpId.Value, out var wp) ? wp.Code : null,
                    JobCardId = l.Po.JobCardId,
                    JobNumber = l.Po.JobCardId.HasValue && jobsById.TryGetValue(l.Po.JobCardId.Value, out var jn) ? jn.JobNumber : null,
                    Description = l.Item.Description,
                    QuantityOrdered = l.Item.QuantityOrdered,
                    QuantityReceived = l.Item.QuantityReceived,
                    UnitCost = l.Item.UnitCost,
                    CommittedAmount = l.Committed,
                    AccruedAmount = l.Accrued
                }).ToList(),
                Expenses = expenseItems,
                Invoices = invoices.Select(i => new ProjectInvoiceSummaryDto
                {
                    Id = i.Id,
                    InvoiceNumber = i.InvoiceNumber ?? $"INV-{i.Id}",
                    InvoiceType = i.InvoiceType.ToString(),
                    InvoiceDate = i.InvoiceDate,
                    DueDate = i.DueDate,
                    Subtotal = i.Subtotal,
                    Total = i.Total,
                    AmountPaid = i.AmountPaid,
                    CreditApplied = i.CreditAppliedAmount,
                    Balance = i.Balance,
                    PaymentStatus = i.PaymentStatus.ToString(),
                    ProjectMilestoneId = i.ProjectMilestoneId,
                    MilestoneCode = i.ProjectMilestoneId.HasValue && milestonesById.TryGetValue(i.ProjectMilestoneId.Value, out var ms) ? ms.MilestoneCode : null,
                    JobCardId = i.JobCardId,
                    JobNumber = i.JobCardId.HasValue && jobsById.TryGetValue(i.JobCardId.Value, out var jn) ? jn.JobNumber : null
                }).ToList(),
                Quotations = quotations.Select(q => new ProjectQuotationSummaryDto
                {
                    Id = q.Id,
                    QuotationNumber = q.QuotationNumber,
                    VersionNumber = Math.Max(1, q.VersionNumber),
                    QuoteDate = q.QuoteDate,
                    ExpiryDate = q.ExpiryDate,
                    Subtotal = q.Subtotal,
                    Total = q.Total,
                    Status = q.Status.ToString(),
                    JobCardId = q.JobCardId,
                    JobNumber = q.JobCardId.HasValue && jobsById.TryGetValue(q.JobCardId.Value, out var jn) ? jn.JobNumber : null
                }).ToList()
            };
        }

        public async Task<byte[]> ExportProjectCsvAsync(int projectId)
        {
            var d = await GetProjectDossierAsync(projectId);
            var sb = new StringBuilder();
            string Esc(string? s) => $"\"{(s ?? "").Replace("\"", "\"\"")}\"";

            sb.AppendLine($"Project Code,{Esc(d.ProjectCode)},Project Name,{Esc(d.Name)},Currency,{d.Currency}");
            sb.AppendLine($"Customer,{Esc(d.CustomerName)},Status,{d.Status},Weighted Progress,{d.Progress.WeightedProgressPercent}%");
            sb.AppendLine($"Original Budget,{d.Financials.OriginalBudget:F2},Revised Budget,{d.Financials.RevisedBudget:F2},Committed,{d.Financials.TotalCommittedCost:F2},Actual/Accrued,{d.Financials.TotalActualCost:F2},EAC,{d.Financials.ForecastAtCompletion:F2}");
            sb.AppendLine($"Net Invoiced Revenue,{d.Financials.NetInvoicedRevenue:F2},Cash Received,{d.Financials.CashReceived:F2},Cash Disbursed,{d.Financials.CashDisbursed:F2},Net Cash Position,{d.Financials.NetCashPosition:F2}");
            sb.AppendLine();
            sb.AppendLine($"WP Code,Phase,Work Package,Status,Planned Hours,Logged Hours,Progress %,Original Budget ({d.Currency}),Revised Budget ({d.Currency}),Committed ({d.Currency}),Actual Labour ({d.Currency}),Actual Materials/Direct ({d.Currency}),Actual Subcontract ({d.Currency}),Actual Expenses ({d.Currency}),Total Actual ({d.Currency}),Remaining ({d.Currency})");
            foreach (var wp in d.WorkPackages)
            {
                sb.AppendLine(string.Join(",",
                    Esc(wp.Code), Esc(wp.PhaseCode), Esc(wp.Name), wp.Status,
                    wp.PlannedHours.ToString("F2", CultureInfo.InvariantCulture),
                    wp.ActualLoggedHours.ToString("F2", CultureInfo.InvariantCulture),
                    wp.CalculatedProgressPercent.ToString("F1", CultureInfo.InvariantCulture),
                    wp.OriginalTotalBudget.ToString("F2", CultureInfo.InvariantCulture),
                    wp.RevisedTotalBudget.ToString("F2", CultureInfo.InvariantCulture),
                    wp.CommittedCost.ToString("F2", CultureInfo.InvariantCulture),
                    wp.ActualLabourCost.ToString("F2", CultureInfo.InvariantCulture),
                    wp.ActualMaterialsCost.ToString("F2", CultureInfo.InvariantCulture),
                    wp.ActualSubcontractingCost.ToString("F2", CultureInfo.InvariantCulture),
                    wp.ActualExpensesCost.ToString("F2", CultureInfo.InvariantCulture),
                    wp.ActualTotalCost.ToString("F2", CultureInfo.InvariantCulture),
                    wp.RemainingBudget.ToString("F2", CultureInfo.InvariantCulture)));
            }
            return Encoding.UTF8.GetBytes(sb.ToString());
        }

        public async Task<byte[]> ExportProjectExcelAsync(int projectId)
        {
            var d = await GetProjectDossierAsync(projectId);
            var fin = d.Financials;
            var cur = d.Currency;
            var moneyFmt = $"\"{cur} \"#,##0.00";

            using var wb = new XLWorkbook();
            var navy = XLColor.FromHtml("#0F172A");
            var slateHeader = XLColor.FromHtml("#1E293B");
            var subHeaderBg = XLColor.FromHtml("#E2E8F0");
            var zebraBg = XLColor.FromHtml("#F8FAFC");
            var totalBg = XLColor.FromHtml("#EFF6FF");
            var borderColor = XLColor.FromHtml("#CBD5E1");

            void StyleHeaderRow(IXLWorksheet ws, int row, int colCount)
            {
                var rng = ws.Range(row, 1, row, colCount);
                rng.Style.Fill.BackgroundColor = slateHeader;
                rng.Style.Font.FontColor = XLColor.White;
                rng.Style.Font.Bold = true;
                rng.Style.Font.FontSize = 10.5;
                rng.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                rng.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                rng.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
                rng.Style.Border.OutsideBorderColor = slateHeader;
                ws.Row(row).Height = 24;
            }

            void StyleBanner(IXLWorksheet ws, string title, string subtitle, int spanCols)
            {
                ws.Range(1, 1, 1, spanCols).Merge().Value = title;
                ws.Range(1, 1, 1, spanCols).Style.Fill.BackgroundColor = navy;
                ws.Range(1, 1, 1, spanCols).Style.Font.FontColor = XLColor.White;
                ws.Range(1, 1, 1, spanCols).Style.Font.Bold = true;
                ws.Range(1, 1, 1, spanCols).Style.Font.FontSize = 14;
                ws.Range(1, 1, 1, spanCols).Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                ws.Row(1).Height = 30;

                ws.Range(2, 1, 2, spanCols).Merge().Value = subtitle;
                ws.Range(2, 1, 2, spanCols).Style.Fill.BackgroundColor = subHeaderBg;
                ws.Range(2, 1, 2, spanCols).Style.Font.FontColor = XLColor.FromHtml("#334155");
                ws.Range(2, 1, 2, spanCols).Style.Font.FontSize = 10;
                ws.Range(2, 1, 2, spanCols).Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                ws.Row(2).Height = 20;
            }

            void AutoFitWithPadding(IXLWorksheet ws, int colCount, double minWidth = 14)
            {
                ws.Columns(1, colCount).AdjustToContents();
                for (int c = 1; c <= colCount; c++)
                {
                    var col = ws.Column(c);
                    col.Width = Math.Max(minWidth, Math.Min(48, col.Width + 4));
                }
            }

            // ── SHEET 1: EXECUTIVE SUMMARY ──────────────────────────────────────
            var s1 = wb.Worksheets.Add("Executive Summary");
            StyleBanner(
                s1,
                $"ANCHOR PRO — PROJECT COST CONTROL REPORT ({d.ProjectCode})",
                $"{d.Name}  |  Client: {d.CustomerName}  |  Status: {d.Status}  |  Generated: {DateTime.UtcNow:dd MMM yyyy HH:mm} UTC",
                4);

            int r = 4;
            void AddSection(string heading)
            {
                s1.Range(r, 1, r, 4).Merge().Value = heading;
                s1.Range(r, 1, r, 4).Style.Fill.BackgroundColor = slateHeader;
                s1.Range(r, 1, r, 4).Style.Font.FontColor = XLColor.White;
                s1.Range(r, 1, r, 4).Style.Font.Bold = true;
                s1.Row(r).Height = 22;
                r++;
            }

            void AddKvRow(string k1, object v1, string k2, object v2, bool v1Money = false, bool v2Money = false, bool bold = false)
            {
                s1.Cell(r, 1).Value = k1;
                s1.Cell(r, 1).Style.Font.Bold = true;
                s1.Cell(r, 1).Style.Fill.BackgroundColor = zebraBg;
                s1.Cell(r, 2).Value = XLCellValue.FromObject(v1);
                if (v1Money) s1.Cell(r, 2).Style.NumberFormat.Format = moneyFmt;

                s1.Cell(r, 3).Value = k2;
                s1.Cell(r, 3).Style.Font.Bold = true;
                s1.Cell(r, 3).Style.Fill.BackgroundColor = zebraBg;
                s1.Cell(r, 4).Value = XLCellValue.FromObject(v2);
                if (v2Money) s1.Cell(r, 4).Style.NumberFormat.Format = moneyFmt;

                if (bold)
                {
                    s1.Cell(r, 2).Style.Font.Bold = true;
                    s1.Cell(r, 4).Style.Font.Bold = true;
                    s1.Range(r, 1, r, 4).Style.Fill.BackgroundColor = totalBg;
                }
                s1.Range(r, 1, r, 4).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                s1.Range(r, 1, r, 4).Style.Border.InsideBorder = XLBorderStyleValues.Thin;
                s1.Range(r, 1, r, 4).Style.Border.OutsideBorderColor = borderColor;
                s1.Range(r, 1, r, 4).Style.Border.InsideBorderColor = borderColor;
                s1.Row(r).Height = 20;
                r++;
            }

            AddSection("1. Project Profile & Schedule");
            AddKvRow("Project Code", d.ProjectCode, "Project Name", d.Name);
            AddKvRow("Client", d.CustomerName, "Project Manager", d.ProjectManagerName ?? "Unassigned");
            AddKvRow("Status", d.Status.ToString(), "Active Baseline", d.IsBaselined ? $"Baseline {d.CurrentBaselineNumber}" : "Draft (Unbaselined)");
            AddKvRow("Baseline Dates", $"{d.BaselineStartDate?.ToString("dd MMM yyyy") ?? "—"} to {d.BaselineEndDate?.ToString("dd MMM yyyy") ?? "—"}",
                     "Current Planned", $"{d.PlannedStartDate?.ToString("dd MMM yyyy") ?? "—"} to {d.PlannedEndDate?.ToString("dd MMM yyyy") ?? "—"}");
            AddKvRow("Schedule Variance", d.ScheduleVarianceDays.HasValue ? $"{(d.ScheduleVarianceDays >= 0 ? "+" : "")}{d.ScheduleVarianceDays} days" : "On baseline",
                     "Weighted Progress", $"{d.Progress.WeightedProgressPercent:F1}% ({d.Progress.MethodLabel})");
            r++;

            AddSection($"2. Budget, Commitments & Cost Control ({cur})");
            AddKvRow("Original Budget (BL-0)", fin.OriginalBudget, "Approved Change Orders", fin.ApprovedChangeOrderBudgetDelta, true, true);
            AddKvRow("Revised Cost Budget", fin.RevisedBudget, "Committed (Open POs + Stock)", fin.TotalCommittedCost, true, true, true);
            AddKvRow("Actual Labour", fin.ActualLabourCost, "Actual Inventory Materials", fin.ActualMaterialsCost, true, true);
            AddKvRow("Actual Direct Purchases", fin.ActualDirectPurchaseCost, "Actual Subcontracting", fin.ActualSubcontractingCost, true, true);
            AddKvRow("Direct & Job Expenses", fin.ActualDirectExpensesCost, "Shared Split Allocations", fin.ActualAllocatedExpensesCost, true, true);
            AddKvRow("Total Actual / Accrued Spend", fin.TotalActualCost, "Total Exposure (Act + Comm)", fin.TotalExposure, true, true, true);
            AddKvRow("Remaining Budget", fin.RemainingBudget, "Forecast at Completion (EAC)", fin.ForecastAtCompletion, true, true, true);
            r++;

            AddSection($"3. Commercial Revenue & Cash Position ({cur})");
            AddKvRow("Contract Value", fin.ContractValue, "Gross Invoiced (Ex-Tax)", fin.GrossInvoicedRevenue, true, true);
            AddKvRow("Credit Notes Issued", fin.CreditNotesIssued, "Net Invoiced Revenue", fin.NetInvoicedRevenue, true, true, true);
            AddKvRow("Cash Received (Payments)", fin.CashReceived, "Outstanding Receivables (AR)", fin.OutstandingReceivables, true, true);
            AddKvRow("Cash Disbursed (Outflow)", fin.CashDisbursed, "Net Cash Position", fin.NetCashPosition, true, true, true);
            AddKvRow("Accrual Gross Margin", fin.AccrualGrossMargin, "Accrual Gross Margin %", $"{fin.AccrualGrossMarginPercent:F1}%", true, false, true);

            AutoFitWithPadding(s1, 4, 24);

            // ── SHEET 2: WORK PACKAGES (WBS) ────────────────────────────────────
            var s2 = wb.Worksheets.Add("Work Packages (WBS)");
            StyleBanner(s2, $"WORK PACKAGE COST CONTROL MATRIX — {d.ProjectCode}", $"All monetary columns in {cur}", 14);
            var wpHeaders = new[]
            {
                "WBS Code", "Phase", "Work Package", "Status", "Planned Hrs", "Logged Hrs", "Progress %",
                "Original Budget", "Revised Budget", "Committed", "Actual Labour", "Actual Mat/PO", "Actual Sub/Exp", "Remaining Budget"
            };
            for (int c = 0; c < wpHeaders.Length; c++) s2.Cell(4, c + 1).Value = wpHeaders[c];
            StyleHeaderRow(s2, 4, wpHeaders.Length);

            int wr = 5;
            foreach (var wp in d.WorkPackages)
            {
                s2.Cell(wr, 1).Value = wp.Code;
                s2.Cell(wr, 2).Value = wp.PhaseCode;
                s2.Cell(wr, 3).Value = wp.Name;
                s2.Cell(wr, 4).Value = wp.Status.ToString();
                s2.Cell(wr, 5).Value = wp.PlannedHours;
                s2.Cell(wr, 6).Value = wp.ActualLoggedHours;
                s2.Cell(wr, 7).Value = wp.CalculatedProgressPercent / 100m;
                s2.Cell(wr, 7).Style.NumberFormat.Format = "0.0%";
                s2.Cell(wr, 8).Value = wp.OriginalTotalBudget;
                s2.Cell(wr, 9).Value = wp.RevisedTotalBudget;
                s2.Cell(wr, 10).Value = wp.CommittedCost;
                s2.Cell(wr, 11).Value = wp.ActualLabourCost;
                s2.Cell(wr, 12).Value = wp.ActualMaterialsCost;
                s2.Cell(wr, 13).Value = wp.ActualSubcontractingCost + wp.ActualExpensesCost;
                s2.Cell(wr, 14).Value = wp.RemainingBudget;

                for (int mc = 8; mc <= 14; mc++) s2.Cell(wr, mc).Style.NumberFormat.Format = moneyFmt;
                if (wr % 2 == 0) s2.Range(wr, 1, wr, 14).Style.Fill.BackgroundColor = zebraBg;
                s2.Range(wr, 1, wr, 14).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                s2.Range(wr, 1, wr, 14).Style.Border.InsideBorder = XLBorderStyleValues.Thin;
                s2.Range(wr, 1, wr, 14).Style.Border.OutsideBorderColor = borderColor;
                s2.Range(wr, 1, wr, 14).Style.Border.InsideBorderColor = borderColor;
                wr++;
            }

            // Totals row
            s2.Cell(wr, 1).Value = "TOTAL";
            s2.Cell(wr, 5).Value = d.WorkPackages.Sum(w => w.PlannedHours);
            s2.Cell(wr, 6).Value = d.WorkPackages.Sum(w => w.ActualLoggedHours);
            s2.Cell(wr, 7).Value = d.Progress.WeightedProgressPercent / 100m;
            s2.Cell(wr, 7).Style.NumberFormat.Format = "0.0%";
            s2.Cell(wr, 8).Value = d.WorkPackages.Sum(w => w.OriginalTotalBudget);
            s2.Cell(wr, 9).Value = d.WorkPackages.Sum(w => w.RevisedTotalBudget);
            s2.Cell(wr, 10).Value = d.WorkPackages.Sum(w => w.CommittedCost);
            s2.Cell(wr, 11).Value = d.WorkPackages.Sum(w => w.ActualLabourCost);
            s2.Cell(wr, 12).Value = d.WorkPackages.Sum(w => w.ActualMaterialsCost);
            s2.Cell(wr, 13).Value = d.WorkPackages.Sum(w => w.ActualSubcontractingCost + w.ActualExpensesCost);
            s2.Cell(wr, 14).Value = d.WorkPackages.Sum(w => w.RemainingBudget);
            for (int mc = 8; mc <= 14; mc++) s2.Cell(wr, mc).Style.NumberFormat.Format = moneyFmt;
            s2.Range(wr, 1, wr, 14).Style.Font.Bold = true;
            s2.Range(wr, 1, wr, 14).Style.Fill.BackgroundColor = totalBg;
            s2.Row(wr).Height = 22;
            s2.SheetView.FreezeRows(4);
            AutoFitWithPadding(s2, 14, 14);

            // ── SHEET 3: PROCUREMENT & EXPENSES ─────────────────────────────────
            var s3 = wb.Worksheets.Add("Procurement & Expenses");
            StyleBanner(s3, $"PROCUREMENT COMMITMENTS & PROJECT EXPENSES — {d.ProjectCode}", $"Authoritative PO lines & Expense allocations ({cur})", 8);

            var poHeaders = new[] { "PO #", "Supplier", "Status", "Work Package", "Description", "Qty Rec / Ord", "Committed", "Accrued" };
            for (int c = 0; c < poHeaders.Length; c++) s3.Cell(4, c + 1).Value = poHeaders[c];
            StyleHeaderRow(s3, 4, 8);

            int pr = 5;
            foreach (var l in d.ProcurementLines)
            {
                s3.Cell(pr, 1).Value = l.PoNumber;
                s3.Cell(pr, 2).Value = l.SupplierName;
                s3.Cell(pr, 3).Value = l.Status;
                s3.Cell(pr, 4).Value = l.WorkPackageCode ?? "—";
                s3.Cell(pr, 5).Value = l.Description;
                s3.Cell(pr, 6).Value = $"{l.QuantityReceived} / {l.QuantityOrdered}";
                s3.Cell(pr, 7).Value = l.CommittedAmount;
                s3.Cell(pr, 8).Value = l.AccruedAmount;
                s3.Cell(pr, 7).Style.NumberFormat.Format = moneyFmt;
                s3.Cell(pr, 8).Style.NumberFormat.Format = moneyFmt;
                if (pr % 2 == 0) s3.Range(pr, 1, pr, 8).Style.Fill.BackgroundColor = zebraBg;
                pr++;
            }
            s3.Cell(pr, 1).Value = "PO SUBTOTAL";
            s3.Cell(pr, 7).Value = d.ProcurementLines.Sum(l => l.CommittedAmount);
            s3.Cell(pr, 8).Value = d.ProcurementLines.Sum(l => l.AccruedAmount);
            s3.Cell(pr, 7).Style.NumberFormat.Format = moneyFmt;
            s3.Cell(pr, 8).Style.NumberFormat.Format = moneyFmt;
            s3.Range(pr, 1, pr, 8).Style.Font.Bold = true;
            s3.Range(pr, 1, pr, 8).Style.Fill.BackgroundColor = totalBg;
            pr += 2;

            var expHeaders = new[] { "Date", "Attribution", "Category", "Work Package", "Description", "Share %", "Full Expense", "Attributed Amount" };
            for (int c = 0; c < expHeaders.Length; c++) s3.Cell(pr, c + 1).Value = expHeaders[c];
            StyleHeaderRow(s3, pr, 8);
            pr++;
            foreach (var e in d.Expenses)
            {
                s3.Cell(pr, 1).Value = e.ExpenseDate.ToString("dd MMM yyyy");
                s3.Cell(pr, 2).Value = e.AttributionType;
                s3.Cell(pr, 3).Value = e.Category;
                s3.Cell(pr, 4).Value = e.WorkPackageCode ?? "—";
                s3.Cell(pr, 5).Value = e.Description;
                s3.Cell(pr, 6).Value = e.AllocationPercent / 100m;
                s3.Cell(pr, 6).Style.NumberFormat.Format = "0.0%";
                s3.Cell(pr, 7).Value = e.FullExpenseAmount;
                s3.Cell(pr, 8).Value = e.AttributedAmount;
                s3.Cell(pr, 7).Style.NumberFormat.Format = moneyFmt;
                s3.Cell(pr, 8).Style.NumberFormat.Format = moneyFmt;
                pr++;
            }
            s3.Cell(pr, 1).Value = "EXPENSE SUBTOTAL";
            s3.Cell(pr, 8).Value = d.Expenses.Sum(e => e.AttributedAmount);
            s3.Cell(pr, 8).Style.NumberFormat.Format = moneyFmt;
            s3.Range(pr, 1, pr, 8).Style.Font.Bold = true;
            s3.Range(pr, 1, pr, 8).Style.Fill.BackgroundColor = totalBg;
            AutoFitWithPadding(s3, 8, 15);

            // ── SHEET 4: MILESTONES, CHANGES & BILLING ──────────────────────────
            var s4 = wb.Worksheets.Add("Milestones & Changes");
            StyleBanner(s4, $"MILESTONES, CHANGE REQUESTS & INVOICES — {d.ProjectCode}", $"Commercial governance & billing record ({cur})", 7);

            var msHeaders = new[] { "Code", "Milestone", "Planned Date", "Actual Date", "Status", "Billable Amount", "Invoice #" };
            for (int c = 0; c < msHeaders.Length; c++) s4.Cell(4, c + 1).Value = msHeaders[c];
            StyleHeaderRow(s4, 4, 7);
            int gr = 5;
            foreach (var m in d.Milestones)
            {
                s4.Cell(gr, 1).Value = m.MilestoneCode;
                s4.Cell(gr, 2).Value = m.Name;
                s4.Cell(gr, 3).Value = m.PlannedDate.ToString("dd MMM yyyy");
                s4.Cell(gr, 4).Value = m.ActualDate?.ToString("dd MMM yyyy") ?? "—";
                s4.Cell(gr, 5).Value = m.Status.ToString();
                s4.Cell(gr, 6).Value = m.BillingAmount ?? 0m;
                s4.Cell(gr, 6).Style.NumberFormat.Format = moneyFmt;
                s4.Cell(gr, 7).Value = m.LinkedInvoiceNumber ?? "—";
                gr++;
            }
            gr += 2;

            var crHeaders = new[] { "CR #", "Title", "Type", "Status", "Cost Impact", "Revenue Impact", "Schedule Days" };
            for (int c = 0; c < crHeaders.Length; c++) s4.Cell(gr, c + 1).Value = crHeaders[c];
            StyleHeaderRow(s4, gr, 7);
            gr++;
            foreach (var cr in d.ChangeRequests)
            {
                s4.Cell(gr, 1).Value = cr.ChangeNumber;
                s4.Cell(gr, 2).Value = cr.Title;
                s4.Cell(gr, 3).Value = cr.ChangeType.ToString();
                s4.Cell(gr, 4).Value = cr.Status.ToString();
                s4.Cell(gr, 5).Value = cr.TotalCostImpact;
                s4.Cell(gr, 6).Value = cr.RevenueImpact;
                s4.Cell(gr, 7).Value = cr.ScheduleImpactDays;
                s4.Cell(gr, 5).Style.NumberFormat.Format = moneyFmt;
                s4.Cell(gr, 6).Style.NumberFormat.Format = moneyFmt;
                gr++;
            }
            AutoFitWithPadding(s4, 7, 16);

            using var msStream = new MemoryStream();
            wb.SaveAs(msStream);
            return msStream.ToArray();
        }
    }
}
