using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using AnchorPro.Data;
using AnchorPro.Data.Entities;
using AnchorPro.Data.Enums;
using AnchorPro.Data.Models;
using AnchorPro.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace AnchorPro.Services
{
    public class ProjectService : IProjectService
    {
        private readonly IDbContextFactory<ApplicationDbContext> _factory;
        private readonly ICurrentTenantService _tenantService;
        private readonly IProjectAggregationService _aggregation;

        public ProjectService(
            IDbContextFactory<ApplicationDbContext> factory,
            ICurrentTenantService tenantService,
            IProjectAggregationService aggregation)
        {
            _factory = factory;
            _tenantService = tenantService;
            _aggregation = aggregation;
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

        private static void Audit(ApplicationDbContext context, int? tenantId, string action, string userId, string? oldVal, string? newVal)
        {
            context.SystemAuditLogs.Add(new SystemAuditLog
            {
                TenantId = tenantId,
                Module = "Projects",
                Action = action,
                ChangedBy = userId,
                OldValue = oldVal,
                NewValue = newVal,
                Timestamp = DateTime.UtcNow
            });
        }

        public async Task<ProjectDossierDto> CreateProjectAsync(CreateProjectRequest req, string userId)
        {
            if (string.IsNullOrWhiteSpace(req.Name))
                throw new ArgumentException("Project name is required.");
            if (req.OriginalBudget < 0 || req.ContractValue < 0)
                throw new ArgumentException("Budget and contract value cannot be negative.");

            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);

            var customer = await context.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == req.CustomerId);
            if (customer == null || !IsTenantAuthorized(customer.TenantId, tenantId))
                throw new KeyNotFoundException("Customer not found in your organisation.");

            if (req.ContractId.HasValue)
            {
                var contract = await context.Contracts.AsNoTracking().FirstOrDefaultAsync(c => c.Id == req.ContractId.Value);
                if (contract == null || !IsTenantAuthorized(contract.TenantId, tenantId))
                    throw new KeyNotFoundException("Contract not found in your organisation.");
            }

            if (!string.IsNullOrWhiteSpace(req.ProjectManagerId))
            {
                var pm = await context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == req.ProjectManagerId);
                if (pm == null || !IsTenantAuthorized(pm.TenantId, tenantId))
                    throw new KeyNotFoundException("Project Manager user not found in your organisation.");
            }

            var code = req.ProjectCode?.Trim().ToUpperInvariant();
            if (string.IsNullOrWhiteSpace(code))
            {
                var count = await context.Projects.CountAsync(p => p.TenantId == tenantId);
                code = $"PRJ-{DateTime.UtcNow.Year}-{(count + 1):D4}";
            }

            bool duplicate = await context.Projects.AnyAsync(p => p.TenantId == tenantId && p.ProjectCode == code);
            if (duplicate)
                throw new ConflictDomainException($"Project code '{code}' already exists in your organisation.");

            var now = DateTime.UtcNow;
            var project = new Project
            {
                TenantId = tenantId,
                ProjectCode = code,
                Name = req.Name.Trim(),
                Description = req.Description?.Trim(),
                ScopeStatement = req.ScopeStatement?.Trim(),
                CustomerId = req.CustomerId,
                ContractId = req.ContractId,
                ProjectManagerId = req.ProjectManagerId,
                Status = ProjectStatus.Draft,
                ProgressMethod = req.ProgressMethod,
                PlannedStartDate = req.PlannedStartDate.HasValue ? DateTime.SpecifyKind(req.PlannedStartDate.Value, DateTimeKind.Utc) : null,
                PlannedEndDate = req.PlannedEndDate.HasValue ? DateTime.SpecifyKind(req.PlannedEndDate.Value, DateTimeKind.Utc) : null,
                ActualStartDate = req.ActualStartDate.HasValue ? DateTime.SpecifyKind(req.ActualStartDate.Value, DateTimeKind.Utc) : null,
                OriginalBudget = Math.Round(req.OriginalBudget, 2),
                ContractValue = Math.Round(req.ContractValue, 2),
                IsBaselined = false,
                CurrentBaselineNumber = 0,
                CreatedAt = now,
                CreatedBy = userId
            };

            context.Projects.Add(project);
            await context.SaveChangesAsync();

            Audit(context, tenantId, $"ProjectCreated_{project.Id}", userId, null, $"{project.ProjectCode}: {project.Name} (Budget {project.OriginalBudget:F2})");
            await context.SaveChangesAsync();

            return await _aggregation.GetProjectDossierAsync(project.Id);
        }

        public async Task<ProjectDossierDto> UpdateProjectAsync(int projectId, UpdateProjectRequest req, string userId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);

            var project = await context.Projects.FirstOrDefaultAsync(p => p.Id == projectId);
            if (project == null || !IsTenantAuthorized(project.TenantId, tenantId))
                throw new KeyNotFoundException($"Project #{projectId} not found.");
            if (project.Status == ProjectStatus.Closed)
                throw new ConflictDomainException("Closed projects cannot be edited.");

            if (req.OriginalBudget.HasValue && req.OriginalBudget.Value != project.OriginalBudget)
            {
                if (project.IsBaselined)
                    throw new ConflictDomainException("Original baseline budget is frozen and cannot be overwritten. Submit a Project Change Request instead.");
                if (req.OriginalBudget.Value < 0)
                    throw new ArgumentException("Budget cannot be negative.");
                project.OriginalBudget = Math.Round(req.OriginalBudget.Value, 2);
            }

            if (req.ContractId.HasValue)
            {
                var c = await context.Contracts.AsNoTracking().FirstOrDefaultAsync(x => x.Id == req.ContractId.Value);
                if (c == null || !IsTenantAuthorized(c.TenantId, tenantId))
                    throw new KeyNotFoundException("Contract not found.");
            }

            project.Name = string.IsNullOrWhiteSpace(req.Name) ? project.Name : req.Name.Trim();
            project.Description = req.Description?.Trim();
            project.ScopeStatement = req.ScopeStatement?.Trim();
            project.ContractId = req.ContractId;
            project.ProjectManagerId = req.ProjectManagerId;
            project.ProgressMethod = req.ProgressMethod;
            project.PlannedStartDate = req.PlannedStartDate.HasValue ? DateTime.SpecifyKind(req.PlannedStartDate.Value, DateTimeKind.Utc) : null;
            project.PlannedEndDate = req.PlannedEndDate.HasValue ? DateTime.SpecifyKind(req.PlannedEndDate.Value, DateTimeKind.Utc) : null;
            if (req.ActualStartDate.HasValue)
                project.ActualStartDate = DateTime.SpecifyKind(req.ActualStartDate.Value, DateTimeKind.Utc);
            if (req.ActualEndDate.HasValue)
                project.ActualEndDate = DateTime.SpecifyKind(req.ActualEndDate.Value, DateTimeKind.Utc);
            if (req.ContractValue.HasValue && req.ContractValue.Value >= 0)
                project.ContractValue = Math.Round(req.ContractValue.Value, 2);
            if (req.Status.HasValue && req.Status.Value is not (ProjectStatus.OnHold or ProjectStatus.Closed))
            {
                if (req.Status.Value == ProjectStatus.Active && !project.ActualStartDate.HasValue)
                    project.ActualStartDate = DateTime.UtcNow;
                if (req.Status.Value == ProjectStatus.Completed && !project.ActualEndDate.HasValue)
                    project.ActualEndDate = DateTime.UtcNow;
                project.Status = req.Status.Value;
            }
            project.UpdatedAt = DateTime.UtcNow;
            project.UpdatedBy = userId;

            Audit(context, project.TenantId, $"ProjectUpdated_{project.Id}", userId, null, $"Updated {project.ProjectCode} ({project.Status})");
            await context.SaveChangesAsync();
            return await _aggregation.GetProjectDossierAsync(project.Id);
        }

        public async Task<ProjectDossierDto> BaselineProjectAsync(int projectId, BaselineProjectRequest req, string userId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);

            var project = await context.Projects
                .Include(p => p.Phases)
                .Include(p => p.WorkPackages)
                .Include(p => p.Milestones)
                .Include(p => p.Baselines)
                .FirstOrDefaultAsync(p => p.Id == projectId);

            if (project == null || !IsTenantAuthorized(project.TenantId, tenantId))
                throw new KeyNotFoundException($"Project #{projectId} not found.");
            if (project.IsBaselined)
                throw new ConflictDomainException("Original Baseline (Baseline 0) is already locked and cannot be overwritten. Use an approved Change Request to create Baseline 1+.");

            var now = DateTime.UtcNow;
            var activeWps = project.WorkPackages.Where(w => w.Status != WorkPackageStatus.Cancelled).ToList();
            decimal wpTotal = activeWps.Sum(w => w.OriginalTotalBudget);
            if (wpTotal > 0m)
            {
                project.OriginalBudget = Math.Round(wpTotal, 2);
            }

            // Lock Baseline 0 dates & original budgets across Project, Phases, WorkPackages & Milestones
            project.BaselineStartDate = project.PlannedStartDate ?? now.Date;
            project.BaselineEndDate = project.PlannedEndDate;
            project.PlannedStartDate ??= project.BaselineStartDate;

            foreach (var ph in project.Phases)
            {
                var phWps = activeWps.Where(w => w.ProjectPhaseId == ph.Id).ToList();
                if (phWps.Any()) ph.OriginalBudget = Math.Round(phWps.Sum(w => w.OriginalTotalBudget), 2);
                ph.RevisedBudget = ph.OriginalBudget;
                ph.BaselineStartDate = ph.PlannedStartDate;
                ph.BaselineEndDate = ph.PlannedEndDate;
            }

            foreach (var wp in activeWps)
            {
                wp.RevisedBudgetLabour = wp.OriginalBudgetLabour;
                wp.RevisedBudgetMaterials = wp.OriginalBudgetMaterials;
                wp.RevisedBudgetSubcontracting = wp.OriginalBudgetSubcontracting;
                wp.RevisedBudgetExpenses = wp.OriginalBudgetExpenses;
                wp.BaselineStartDate = wp.PlannedStartDate;
                wp.BaselineEndDate = wp.PlannedEndDate;
            }

            foreach (var ms in project.Milestones)
            {
                ms.BaselineDate = ms.PlannedDate;
            }

            var snapshotObj = new
            {
                ProjectCode = project.ProjectCode,
                OriginalBudget = project.OriginalBudget,
                BaselineStartDate = project.BaselineStartDate,
                BaselineEndDate = project.BaselineEndDate,
                Phases = project.Phases.Select(ph => new { ph.Id, ph.Code, ph.Name, ph.OriginalBudget, ph.PlannedStartDate, ph.PlannedEndDate }),
                WorkPackages = activeWps.Select(w => new
                {
                    w.Id, w.Code, w.Name, w.ProjectPhaseId, w.PlannedHours,
                    w.OriginalBudgetLabour, w.OriginalBudgetMaterials, w.OriginalBudgetSubcontracting, w.OriginalBudgetExpenses,
                    w.PlannedStartDate, w.PlannedEndDate
                }),
                Milestones = project.Milestones.Select(m => new { m.Id, m.MilestoneCode, m.Name, m.PlannedDate, m.BillingAmount })
            };

            context.ProjectBaselines.Add(new ProjectBaseline
            {
                TenantId = project.TenantId,
                ProjectId = project.Id,
                BaselineNumber = 0,
                Name = string.IsNullOrWhiteSpace(req.Name) ? "Baseline 0 — Original Approved Plan" : req.Name.Trim(),
                Reason = string.IsNullOrWhiteSpace(req.Reason) ? "Initial approved scope, budget, and schedule baseline." : req.Reason.Trim(),
                ApprovedById = userId,
                ApprovedAt = now,
                TotalBudget = project.OriginalBudget,
                TotalPlannedHours = activeWps.Sum(w => w.PlannedHours),
                PlannedStartDate = project.BaselineStartDate,
                PlannedEndDate = project.BaselineEndDate,
                SnapshotJson = JsonSerializer.Serialize(snapshotObj),
                CreatedAt = now,
                CreatedBy = userId
            });

            project.IsBaselined = true;
            project.CurrentBaselineNumber = 0;
            if (project.Status == ProjectStatus.Draft)
            {
                project.Status = ProjectStatus.Active;
                project.ActualStartDate ??= now;
            }
            project.UpdatedAt = now;
            project.UpdatedBy = userId;

            Audit(context, project.TenantId, $"ProjectBaselined_{project.Id}", userId, "Draft", $"Baseline 0 locked: Budget={project.OriginalBudget:F2}");
            await context.SaveChangesAsync();
            return await _aggregation.GetProjectDossierAsync(project.Id);
        }

        public async Task<ProjectDossierDto> UpdateEtcForecastAsync(int projectId, UpdateEtcForecastRequest req, string userId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);

            var project = await context.Projects.FirstOrDefaultAsync(p => p.Id == projectId);
            if (project == null || !IsTenantAuthorized(project.TenantId, tenantId))
                throw new KeyNotFoundException($"Project #{projectId} not found.");
            if (req.ManualEstimateToComplete.HasValue && req.ManualEstimateToComplete.Value < 0)
                throw new ArgumentException("Manual Estimate-To-Complete cannot be negative.");

            var oldVal = project.ManualEstimateToComplete?.ToString("F2") ?? "Formula";
            project.ManualEstimateToComplete = req.ManualEstimateToComplete.HasValue ? Math.Round(req.ManualEstimateToComplete.Value, 2) : null;
            project.EtcOverrideNotes = req.EtcOverrideNotes?.Trim();
            project.UpdatedAt = DateTime.UtcNow;
            project.UpdatedBy = userId;

            Audit(context, project.TenantId, $"ProjectEtcUpdated_{project.Id}", userId, oldVal, project.ManualEstimateToComplete?.ToString("F2") ?? "Formula");
            await context.SaveChangesAsync();
            return await _aggregation.GetProjectDossierAsync(project.Id);
        }

        public async Task<ProjectPhaseDto> CreatePhaseAsync(int projectId, UpsertProjectPhaseRequest req, string userId)
        {
            if (string.IsNullOrWhiteSpace(req.Name)) throw new ArgumentException("Phase name is required.");
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);

            var project = await context.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == projectId);
            if (project == null || !IsTenantAuthorized(project.TenantId, tenantId))
                throw new KeyNotFoundException($"Project #{projectId} not found.");

            var code = string.IsNullOrWhiteSpace(req.Code)
                ? $"PH-{await context.ProjectPhases.CountAsync(x => x.ProjectId == projectId) + 1:D2}"
                : req.Code.Trim().ToUpperInvariant();

            if (await context.ProjectPhases.AnyAsync(x => x.ProjectId == projectId && x.Code == code))
                throw new ConflictDomainException($"Phase code '{code}' already exists on this project.");

            if (req.DependsOnPhaseId.HasValue)
            {
                var dep = await context.ProjectPhases.AsNoTracking().FirstOrDefaultAsync(x => x.Id == req.DependsOnPhaseId.Value && x.ProjectId == projectId);
                if (dep == null) throw new ArgumentException("Predecessor phase must belong to the same project.");
            }

            var phase = new ProjectPhase
            {
                TenantId = project.TenantId,
                ProjectId = projectId,
                Code = code,
                Name = req.Name.Trim(),
                Description = req.Description?.Trim(),
                Sequence = req.Sequence,
                DependsOnPhaseId = req.DependsOnPhaseId,
                PlannedStartDate = req.PlannedStartDate,
                PlannedEndDate = req.PlannedEndDate,
                ActualStartDate = req.ActualStartDate,
                ActualEndDate = req.ActualEndDate,
                OriginalBudget = Math.Round(Math.Max(0m, req.OriginalBudget), 2),
                RevisedBudget = Math.Round(Math.Max(0m, req.OriginalBudget), 2),
                WeightPercent = req.WeightPercent,
                Status = req.Status,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId
            };
            context.ProjectPhases.Add(phase);
            await context.SaveChangesAsync();

            var dossier = await _aggregation.GetProjectDossierAsync(projectId);
            return dossier.Phases.First(p => p.Id == phase.Id);
        }

        public async Task<ProjectPhaseDto> UpdatePhaseAsync(int phaseId, UpsertProjectPhaseRequest req, string userId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);

            var phase = await context.ProjectPhases.Include(x => x.Project).FirstOrDefaultAsync(x => x.Id == phaseId);
            if (phase == null || !IsTenantAuthorized(phase.TenantId, tenantId))
                throw new KeyNotFoundException($"Phase #{phaseId} not found.");
            if (req.DependsOnPhaseId == phase.Id)
                throw new ArgumentException("A phase cannot depend on itself.");

            phase.Name = string.IsNullOrWhiteSpace(req.Name) ? phase.Name : req.Name.Trim();
            phase.Description = req.Description?.Trim();
            phase.Sequence = req.Sequence;
            phase.DependsOnPhaseId = req.DependsOnPhaseId;
            phase.PlannedStartDate = req.PlannedStartDate;
            phase.PlannedEndDate = req.PlannedEndDate;
            phase.ActualStartDate = req.ActualStartDate;
            phase.ActualEndDate = req.ActualEndDate;
            phase.WeightPercent = req.WeightPercent;
            phase.Status = req.Status;
            if (phase.Project != null && !phase.Project.IsBaselined)
            {
                phase.OriginalBudget = Math.Round(Math.Max(0m, req.OriginalBudget), 2);
                phase.RevisedBudget = phase.OriginalBudget;
            }
            phase.UpdatedAt = DateTime.UtcNow;
            phase.UpdatedBy = userId;
            await context.SaveChangesAsync();

            var dossier = await _aggregation.GetProjectDossierAsync(phase.ProjectId);
            return dossier.Phases.First(p => p.Id == phase.Id);
        }

        public async Task<WorkPackageSummaryDto> CreateWorkPackageAsync(int projectId, UpsertWorkPackageRequest req, string userId)
        {
            if (string.IsNullOrWhiteSpace(req.Name)) throw new ArgumentException("Work package name is required.");
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);

            var project = await context.Projects.FirstOrDefaultAsync(p => p.Id == projectId);
            if (project == null || !IsTenantAuthorized(project.TenantId, tenantId))
                throw new KeyNotFoundException($"Project #{projectId} not found.");

            var phase = await context.ProjectPhases.AsNoTracking().FirstOrDefaultAsync(ph => ph.Id == req.ProjectPhaseId && ph.ProjectId == projectId);
            if (phase == null) throw new ArgumentException("Phase does not belong to this project.");

            if (req.ParentWorkPackageId.HasValue)
            {
                var parent = await context.WorkPackages.AsNoTracking().FirstOrDefaultAsync(w => w.Id == req.ParentWorkPackageId.Value && w.ProjectId == projectId);
                if (parent == null) throw new ArgumentException("Parent work package does not belong to this project.");
            }
            if (req.DependsOnWorkPackageId.HasValue)
            {
                var dep = await context.WorkPackages.AsNoTracking().FirstOrDefaultAsync(w => w.Id == req.DependsOnWorkPackageId.Value && w.ProjectId == projectId);
                if (dep == null) throw new ArgumentException("Predecessor work package does not belong to this project.");
            }

            var code = string.IsNullOrWhiteSpace(req.Code)
                ? $"WP-{phase.Sequence}.{await context.WorkPackages.CountAsync(w => w.ProjectPhaseId == phase.Id) + 1}"
                : req.Code.Trim().ToUpperInvariant();

            if (await context.WorkPackages.AnyAsync(w => w.ProjectId == projectId && w.Code == code))
                throw new ConflictDomainException($"Work package code '{code}' already exists on this project.");

            decimal lab = Math.Round(Math.Max(0m, req.BudgetLabour), 2);
            decimal mat = Math.Round(Math.Max(0m, req.BudgetMaterials), 2);
            decimal sub = Math.Round(Math.Max(0m, req.BudgetSubcontracting), 2);
            decimal exp = Math.Round(Math.Max(0m, req.BudgetExpenses), 2);

            // If project already baselined, new WP starts with 0 original budget (budget must be added via Change Request!)
            var wp = new WorkPackage
            {
                TenantId = project.TenantId,
                ProjectId = projectId,
                ProjectPhaseId = req.ProjectPhaseId,
                ParentWorkPackageId = req.ParentWorkPackageId,
                Code = code,
                Name = req.Name.Trim(),
                Description = req.Description?.Trim(),
                DeliverableSummary = req.DeliverableSummary?.Trim(),
                OwnerId = req.OwnerId,
                DependsOnWorkPackageId = req.DependsOnWorkPackageId,
                PlannedHours = Math.Round(Math.Max(0m, req.PlannedHours), 2),
                WeightPercent = req.WeightPercent,
                OriginalBudgetLabour = project.IsBaselined ? 0m : lab,
                OriginalBudgetMaterials = project.IsBaselined ? 0m : mat,
                OriginalBudgetSubcontracting = project.IsBaselined ? 0m : sub,
                OriginalBudgetExpenses = project.IsBaselined ? 0m : exp,
                RevisedBudgetLabour = project.IsBaselined ? 0m : lab,
                RevisedBudgetMaterials = project.IsBaselined ? 0m : mat,
                RevisedBudgetSubcontracting = project.IsBaselined ? 0m : sub,
                RevisedBudgetExpenses = project.IsBaselined ? 0m : exp,
                PlannedStartDate = req.PlannedStartDate,
                PlannedEndDate = req.PlannedEndDate,
                ActualStartDate = req.ActualStartDate,
                ActualEndDate = req.ActualEndDate,
                ManualPercentComplete = req.ManualPercentComplete,
                Status = req.Status,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId
            };
            context.WorkPackages.Add(wp);
            await context.SaveChangesAsync();

            var dossier = await _aggregation.GetProjectDossierAsync(projectId);
            return dossier.WorkPackages.First(w => w.Id == wp.Id);
        }

        public async Task<WorkPackageSummaryDto> UpdateWorkPackageAsync(int workPackageId, UpsertWorkPackageRequest req, string userId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);

            var wp = await context.WorkPackages.Include(w => w.Project).FirstOrDefaultAsync(w => w.Id == workPackageId);
            if (wp == null || !IsTenantAuthorized(wp.TenantId, tenantId))
                throw new KeyNotFoundException($"Work package #{workPackageId} not found.");
            if (req.ParentWorkPackageId == wp.Id)
                throw new ArgumentException("Work package cannot be its own parent.");
            if (req.DependsOnWorkPackageId == wp.Id)
                throw new ArgumentException("Work package cannot depend on itself.");

            // Cycle check on parent hierarchy
            if (req.ParentWorkPackageId.HasValue)
            {
                var allWps = await context.WorkPackages.AsNoTracking()
                    .Where(x => x.ProjectId == wp.ProjectId)
                    .ToDictionaryAsync(x => x.Id, x => x.ParentWorkPackageId);
                int? cursor = req.ParentWorkPackageId;
                var visited = new HashSet<int> { wp.Id };
                while (cursor.HasValue)
                {
                    if (!visited.Add(cursor.Value))
                        throw new ConflictDomainException("Circular parent work package hierarchy detected.");
                    allWps.TryGetValue(cursor.Value, out cursor);
                }
            }

            wp.ProjectPhaseId = req.ProjectPhaseId;
            wp.ParentWorkPackageId = req.ParentWorkPackageId;
            wp.Name = string.IsNullOrWhiteSpace(req.Name) ? wp.Name : req.Name.Trim();
            wp.Description = req.Description?.Trim();
            wp.DeliverableSummary = req.DeliverableSummary?.Trim();
            wp.OwnerId = req.OwnerId;
            wp.DependsOnWorkPackageId = req.DependsOnWorkPackageId;
            wp.PlannedHours = Math.Round(Math.Max(0m, req.PlannedHours), 2);
            wp.WeightPercent = req.WeightPercent;
            wp.PlannedStartDate = req.PlannedStartDate;
            wp.PlannedEndDate = req.PlannedEndDate;
            wp.ActualStartDate = req.ActualStartDate;
            wp.ActualEndDate = req.ActualEndDate;
            wp.ManualPercentComplete = req.ManualPercentComplete;
            wp.Status = req.Status;
            if (wp.Status == WorkPackageStatus.InProgress && !wp.ActualStartDate.HasValue) wp.ActualStartDate = DateTime.UtcNow;
            if (wp.Status == WorkPackageStatus.Completed && !wp.ActualEndDate.HasValue) wp.ActualEndDate = DateTime.UtcNow;

            if (wp.Project != null && !wp.Project.IsBaselined)
            {
                wp.OriginalBudgetLabour = wp.RevisedBudgetLabour = Math.Round(Math.Max(0m, req.BudgetLabour), 2);
                wp.OriginalBudgetMaterials = wp.RevisedBudgetMaterials = Math.Round(Math.Max(0m, req.BudgetMaterials), 2);
                wp.OriginalBudgetSubcontracting = wp.RevisedBudgetSubcontracting = Math.Round(Math.Max(0m, req.BudgetSubcontracting), 2);
                wp.OriginalBudgetExpenses = wp.RevisedBudgetExpenses = Math.Round(Math.Max(0m, req.BudgetExpenses), 2);
            }

            wp.UpdatedAt = DateTime.UtcNow;
            wp.UpdatedBy = userId;
            await context.SaveChangesAsync();

            var dossier = await _aggregation.GetProjectDossierAsync(wp.ProjectId);
            return dossier.WorkPackages.First(w => w.Id == wp.Id);
        }

        public async Task<ProjectMilestoneDto> CreateMilestoneAsync(int projectId, UpsertMilestoneRequest req, string userId)
        {
            if (string.IsNullOrWhiteSpace(req.Name)) throw new ArgumentException("Milestone name is required.");
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);

            var project = await context.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == projectId);
            if (project == null || !IsTenantAuthorized(project.TenantId, tenantId))
                throw new KeyNotFoundException($"Project #{projectId} not found.");

            var code = string.IsNullOrWhiteSpace(req.MilestoneCode)
                ? $"MS-{await context.ProjectMilestones.CountAsync(m => m.ProjectId == projectId) + 1:D2}"
                : req.MilestoneCode.Trim().ToUpperInvariant();

            if (await context.ProjectMilestones.AnyAsync(m => m.ProjectId == projectId && m.MilestoneCode == code))
                throw new ConflictDomainException($"Milestone code '{code}' already exists on this project.");

            var ms = new ProjectMilestone
            {
                TenantId = project.TenantId,
                ProjectId = projectId,
                ProjectPhaseId = req.ProjectPhaseId,
                WorkPackageId = req.WorkPackageId,
                MilestoneCode = code,
                Name = req.Name.Trim(),
                DeliverableDescription = req.DeliverableDescription?.Trim(),
                Sequence = req.Sequence,
                BaselineDate = project.IsBaselined ? null : req.PlannedDate,
                PlannedDate = req.PlannedDate,
                Status = req.Status,
                IsBillable = req.IsBillable,
                BillingAmount = req.BillingAmount,
                BillingPercent = req.BillingPercent,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId
            };
            context.ProjectMilestones.Add(ms);
            await context.SaveChangesAsync();

            var dossier = await _aggregation.GetProjectDossierAsync(projectId);
            return dossier.Milestones.First(m => m.Id == ms.Id);
        }

        public async Task<ProjectMilestoneDto> UpdateMilestoneAsync(int milestoneId, UpsertMilestoneRequest req, string userId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);

            var ms = await context.ProjectMilestones.FirstOrDefaultAsync(m => m.Id == milestoneId);
            if (ms == null || !IsTenantAuthorized(ms.TenantId, tenantId))
                throw new KeyNotFoundException($"Milestone #{milestoneId} not found.");

            ms.ProjectPhaseId = req.ProjectPhaseId;
            ms.WorkPackageId = req.WorkPackageId;
            ms.Name = string.IsNullOrWhiteSpace(req.Name) ? ms.Name : req.Name.Trim();
            ms.DeliverableDescription = req.DeliverableDescription?.Trim();
            ms.Sequence = req.Sequence;
            ms.PlannedDate = req.PlannedDate;
            ms.IsBillable = req.IsBillable;
            ms.BillingAmount = req.BillingAmount;
            ms.BillingPercent = req.BillingPercent;
            ms.Status = req.Status;
            ms.UpdatedAt = DateTime.UtcNow;
            ms.UpdatedBy = userId;
            await context.SaveChangesAsync();

            var dossier = await _aggregation.GetProjectDossierAsync(ms.ProjectId);
            return dossier.Milestones.First(m => m.Id == ms.Id);
        }

        public async Task<ProjectMilestoneDto> VerifyMilestoneAsync(int milestoneId, VerifyMilestoneRequest req, string userId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);

            var ms = await context.ProjectMilestones.FirstOrDefaultAsync(m => m.Id == milestoneId);
            if (ms == null || !IsTenantAuthorized(ms.TenantId, tenantId))
                throw new KeyNotFoundException($"Milestone #{milestoneId} not found.");

            var now = DateTime.UtcNow;
            ms.Status = MilestoneStatus.Achieved;
            ms.ActualDate = req.ActualDate ?? now;
            ms.VerifiedById = userId;
            ms.VerifiedAt = now;
            ms.AcceptanceNotes = req.AcceptanceNotes?.Trim();
            ms.UpdatedAt = now;
            ms.UpdatedBy = userId;

            Audit(context, ms.TenantId, $"MilestoneVerified_{ms.Id}", userId, null, $"{ms.MilestoneCode}: {ms.Name} verified");
            await context.SaveChangesAsync();

            var dossier = await _aggregation.GetProjectDossierAsync(ms.ProjectId);
            return dossier.Milestones.First(m => m.Id == ms.Id);
        }

        public async Task<ProjectInvoiceSummaryDto> GenerateMilestoneInvoiceAsync(int milestoneId, GenerateMilestoneInvoiceRequest req, string userId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);

            var ms = await context.ProjectMilestones
                .Include(m => m.Project)
                .FirstOrDefaultAsync(m => m.Id == milestoneId);

            if (ms == null || ms.Project == null || !IsTenantAuthorized(ms.TenantId, tenantId))
                throw new KeyNotFoundException($"Milestone #{milestoneId} not found.");
            if (!ms.IsBillable)
                throw new ConflictDomainException("This milestone is not marked as billable.");
            if (ms.LinkedInvoiceId.HasValue)
                throw new ConflictDomainException("An invoice has already been generated for this milestone.");

            decimal subtotal = req.CustomSubtotal
                ?? ms.BillingAmount
                ?? (ms.BillingPercent.HasValue && ms.Project.ContractValue > 0
                    ? Math.Round(ms.Project.ContractValue * (ms.BillingPercent.Value / 100m), 2)
                    : 0m);

            if (subtotal <= 0m)
                throw new ArgumentException("Milestone billing amount must be greater than zero.");

            var settings = await context.SystemSettings.AsNoTracking()
                .Where(s => s.TenantId == ms.TenantId)
                .ToDictionaryAsync(s => s.Key, s => s.Value);

            var invPrefix = settings.TryGetValue("Org.InvoiceNumberPrefix", out var pfx) && !string.IsNullOrWhiteSpace(pfx) ? pfx.Trim() : "INV";
            decimal taxRate = TenantSettingsDefaults.GetDecimal(settings, "Fin.DefaultTaxRate");
            int termsDays = TenantSettingsDefaults.GetInt(settings, "Fin.DefaultPaymentTermsDays");
            if (termsDays <= 0) termsDays = 30;

            decimal taxAmount = Math.Round(subtotal * (taxRate / 100m), 2);
            decimal total = Math.Round(subtotal + taxAmount, 2);
            var now = DateTime.UtcNow;
            var invCount = await context.Invoices.CountAsync(i => i.TenantId == ms.TenantId);
            var invNumber = $"{invPrefix}-{now.Year}-{(invCount + 1):D4}";

            var invoice = new Invoice
            {
                TenantId = ms.TenantId,
                InvoiceNumber = invNumber,
                InvoiceType = InvoiceType.Progress,
                ProjectId = ms.ProjectId,
                ProjectMilestoneId = ms.Id,
                CustomerId = ms.Project.CustomerId,
                ContractId = ms.Project.ContractId,
                InvoiceDate = now,
                DueDate = now.AddDays(termsDays),
                Notes = string.IsNullOrWhiteSpace(req.Notes)
                    ? $"Project {ms.Project.ProjectCode} — Milestone {ms.MilestoneCode}: {ms.Name}"
                    : req.Notes.Trim(),
                Subtotal = subtotal,
                DiscountAmount = 0m,
                TaxRate = taxRate,
                TaxAmount = taxAmount,
                Total = total,
                AmountPaid = 0m,
                CreditAppliedAmount = 0m,
                Balance = total,
                PaymentStatus = InvoicePaymentStatus.Unpaid,
                CreatedAt = now,
                CreatedBy = userId
            };
            invoice.LineItems.Add(new InvoiceLineItem
            {
                TenantId = ms.TenantId,
                Description = $"{ms.Project.ProjectCode} · {ms.MilestoneCode} — {ms.Name}",
                Category = QuotationLineCategory.Other,
                Quantity = 1m,
                UnitPrice = subtotal,
                LineTotal = subtotal,
                SortOrder = 1,
                CreatedAt = now,
                CreatedBy = userId
            });

            context.Invoices.Add(invoice);
            await context.SaveChangesAsync();

            ms.LinkedInvoiceId = invoice.Id;
            ms.UpdatedAt = now;
            ms.UpdatedBy = userId;
            Audit(context, ms.TenantId, $"MilestoneInvoiceGenerated_{ms.Id}", userId, null, $"{invoice.InvoiceNumber} ({total:F2})");
            await context.SaveChangesAsync();

            return new ProjectInvoiceSummaryDto
            {
                Id = invoice.Id,
                InvoiceNumber = invoice.InvoiceNumber ?? invNumber,
                InvoiceType = invoice.InvoiceType.ToString(),
                InvoiceDate = invoice.InvoiceDate,
                DueDate = invoice.DueDate,
                Subtotal = invoice.Subtotal,
                Total = invoice.Total,
                AmountPaid = invoice.AmountPaid,
                CreditApplied = invoice.CreditAppliedAmount,
                Balance = invoice.Balance,
                PaymentStatus = invoice.PaymentStatus.ToString(),
                ProjectMilestoneId = ms.Id,
                MilestoneCode = ms.MilestoneCode
            };
        }

        public async Task<ProjectChangeRequestDto> CreateChangeRequestAsync(int projectId, CreateChangeRequestDto req, string userId)
        {
            if (string.IsNullOrWhiteSpace(req.Title)) throw new ArgumentException("Change request title is required.");
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);

            var project = await context.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == projectId);
            if (project == null || !IsTenantAuthorized(project.TenantId, tenantId))
                throw new KeyNotFoundException($"Project #{projectId} not found.");

            if (req.WorkPackageId.HasValue)
            {
                var wp = await context.WorkPackages.AsNoTracking().FirstOrDefaultAsync(w => w.Id == req.WorkPackageId.Value && w.ProjectId == projectId);
                if (wp == null) throw new ArgumentException("Work package does not belong to this project.");
            }

            var crNum = string.IsNullOrWhiteSpace(req.ChangeNumber)
                ? $"CR-{await context.ProjectChangeRequests.CountAsync(c => c.ProjectId == projectId) + 1:D3}"
                : req.ChangeNumber.Trim().ToUpperInvariant();

            decimal totalImpact = Math.Round(req.LabourBudgetDelta + req.MaterialsBudgetDelta + req.SubcontractingBudgetDelta + req.ExpensesBudgetDelta, 2);

            var cr = new ProjectChangeRequest
            {
                TenantId = project.TenantId,
                ProjectId = projectId,
                WorkPackageId = req.WorkPackageId,
                ChangeNumber = crNum,
                Title = req.Title.Trim(),
                Description = req.Description?.Trim(),
                ChangeType = req.ChangeType,
                LabourBudgetDelta = Math.Round(req.LabourBudgetDelta, 2),
                MaterialsBudgetDelta = Math.Round(req.MaterialsBudgetDelta, 2),
                SubcontractingBudgetDelta = Math.Round(req.SubcontractingBudgetDelta, 2),
                ExpensesBudgetDelta = Math.Round(req.ExpensesBudgetDelta, 2),
                TotalCostImpact = totalImpact,
                ScheduleImpactDays = req.ScheduleImpactDays,
                RevenueImpact = Math.Round(req.RevenueImpact, 2),
                LinkedQuotationId = req.LinkedQuotationId,
                Status = ChangeRequestStatus.Draft,
                RequestedById = userId,
                ClientReference = req.ClientReference?.Trim(),
                CreatesNewBaseline = req.CreatesNewBaseline,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId
            };
            context.ProjectChangeRequests.Add(cr);
            await context.SaveChangesAsync();

            var dossier = await _aggregation.GetProjectDossierAsync(projectId);
            return dossier.ChangeRequests.First(c => c.Id == cr.Id);
        }

        public async Task<ProjectChangeRequestDto> SubmitChangeRequestAsync(int changeRequestId, string userId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);

            var cr = await context.ProjectChangeRequests.FirstOrDefaultAsync(c => c.Id == changeRequestId);
            if (cr == null || !IsTenantAuthorized(cr.TenantId, tenantId))
                throw new KeyNotFoundException($"Change request #{changeRequestId} not found.");
            if (cr.Status != ChangeRequestStatus.Draft)
                throw new ConflictDomainException("Only draft change requests can be submitted for approval.");

            cr.Status = ChangeRequestStatus.PendingApproval;
            cr.UpdatedAt = DateTime.UtcNow;
            cr.UpdatedBy = userId;
            await context.SaveChangesAsync();

            var dossier = await _aggregation.GetProjectDossierAsync(cr.ProjectId);
            return dossier.ChangeRequests.First(c => c.Id == cr.Id);
        }

        public async Task<ProjectChangeRequestDto> ApproveChangeRequestAsync(int changeRequestId, DecideChangeRequestDto req, string userId, bool callerIsAdmin)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);

            var cr = await context.ProjectChangeRequests.FirstOrDefaultAsync(c => c.Id == changeRequestId);
            if (cr == null || !IsTenantAuthorized(cr.TenantId, tenantId))
                throw new KeyNotFoundException($"Change request #{changeRequestId} not found.");
            if (cr.Status is not (ChangeRequestStatus.PendingApproval or ChangeRequestStatus.Draft))
                throw new ConflictDomainException($"Change request is already {cr.Status}.");
            if (cr.RequestedById == userId && !callerIsAdmin)
                throw new ConflictDomainException("Segregation of duties: requester cannot self-approve a change request.");

            var project = await context.Projects
                .Include(p => p.Phases)
                .Include(p => p.WorkPackages)
                .Include(p => p.Milestones)
                .FirstOrDefaultAsync(p => p.Id == cr.ProjectId);
            if (project == null) throw new KeyNotFoundException("Project not found.");

            var now = DateTime.UtcNow;
            cr.Status = ChangeRequestStatus.Approved;
            cr.ApprovedById = userId;
            cr.ApprovedAt = now;
            cr.ApprovalNotes = req.Notes?.Trim();
            cr.UpdatedAt = now;
            cr.UpdatedBy = userId;

            // Apply approved budget deltas to target WorkPackage & Phase (OriginalBudget stays immutable!)
            if (cr.WorkPackageId.HasValue)
            {
                var wp = project.WorkPackages.FirstOrDefault(w => w.Id == cr.WorkPackageId.Value);
                if (wp != null)
                {
                    wp.RevisedBudgetLabour = Math.Round(wp.RevisedBudgetLabour + cr.LabourBudgetDelta, 2);
                    wp.RevisedBudgetMaterials = Math.Round(wp.RevisedBudgetMaterials + cr.MaterialsBudgetDelta, 2);
                    wp.RevisedBudgetSubcontracting = Math.Round(wp.RevisedBudgetSubcontracting + cr.SubcontractingBudgetDelta, 2);
                    wp.RevisedBudgetExpenses = Math.Round(wp.RevisedBudgetExpenses + cr.ExpensesBudgetDelta, 2);
                    if (cr.ScheduleImpactDays != 0 && wp.PlannedEndDate.HasValue)
                        wp.PlannedEndDate = wp.PlannedEndDate.Value.AddDays(cr.ScheduleImpactDays);
                    wp.UpdatedAt = now;
                    wp.UpdatedBy = userId;

                    var phase = project.Phases.FirstOrDefault(ph => ph.Id == wp.ProjectPhaseId);
                    if (phase != null)
                    {
                        phase.RevisedBudget = Math.Round(phase.RevisedBudget + cr.TotalCostImpact, 2);
                        if (cr.ScheduleImpactDays != 0 && phase.PlannedEndDate.HasValue)
                            phase.PlannedEndDate = phase.PlannedEndDate.Value.AddDays(cr.ScheduleImpactDays);
                    }
                }
            }

            if (cr.ScheduleImpactDays != 0 && project.PlannedEndDate.HasValue)
                project.PlannedEndDate = project.PlannedEndDate.Value.AddDays(cr.ScheduleImpactDays);

            if (cr.RevenueImpact != 0m)
                project.ContractValue = Math.Round(project.ContractValue + cr.RevenueImpact, 2);

            // Optionally snapshot an immutable new Baseline 1..N (Baseline 0 NEVER overwritten!)
            if (cr.CreatesNewBaseline && project.IsBaselined)
            {
                var nextNum = await context.ProjectBaselines
                    .Where(b => b.ProjectId == project.Id)
                    .Select(b => (int?)b.BaselineNumber)
                    .MaxAsync() ?? 0;
                nextNum += 1;

                var approvedDeltaSum = await context.ProjectChangeRequests
                    .Where(x => x.ProjectId == project.Id && x.Status == ChangeRequestStatus.Approved && x.Id != cr.Id)
                    .SumAsync(x => x.TotalCostImpact) + cr.TotalCostImpact;
                decimal newTotalBudget = Math.Round(project.OriginalBudget + approvedDeltaSum, 2);

                var activeWps = project.WorkPackages.Where(w => w.Status != WorkPackageStatus.Cancelled).ToList();
                var snap = new
                {
                    BaselineNumber = nextNum,
                    TriggerChangeRequest = cr.ChangeNumber,
                    RevisedBudget = newTotalBudget,
                    PlannedStartDate = project.PlannedStartDate,
                    PlannedEndDate = project.PlannedEndDate,
                    WorkPackages = activeWps.Select(w => new
                    {
                        w.Id, w.Code, w.Name, w.PlannedHours,
                        w.RevisedBudgetLabour, w.RevisedBudgetMaterials, w.RevisedBudgetSubcontracting, w.RevisedBudgetExpenses,
                        w.PlannedStartDate, w.PlannedEndDate
                    })
                };

                context.ProjectBaselines.Add(new ProjectBaseline
                {
                    TenantId = project.TenantId,
                    ProjectId = project.Id,
                    BaselineNumber = nextNum,
                    Name = $"Baseline {nextNum} — Post {cr.ChangeNumber}",
                    Reason = cr.Title,
                    ChangeRequestId = cr.Id,
                    ApprovedById = userId,
                    ApprovedAt = now,
                    TotalBudget = newTotalBudget,
                    TotalPlannedHours = activeWps.Sum(w => w.PlannedHours),
                    PlannedStartDate = project.PlannedStartDate,
                    PlannedEndDate = project.PlannedEndDate,
                    SnapshotJson = JsonSerializer.Serialize(snap),
                    CreatedAt = now,
                    CreatedBy = userId
                });
                project.CurrentBaselineNumber = nextNum;
            }

            Audit(context, project.TenantId, $"ChangeRequestApproved_{cr.Id}", userId, "PendingApproval",
                $"{cr.ChangeNumber} approved (CostDelta={cr.TotalCostImpact:F2}, Days={cr.ScheduleImpactDays}, SelfAdmin={(cr.RequestedById == userId)})");
            await context.SaveChangesAsync();

            var dossier = await _aggregation.GetProjectDossierAsync(cr.ProjectId);
            return dossier.ChangeRequests.First(c => c.Id == cr.Id);
        }

        public async Task<ProjectChangeRequestDto> RejectChangeRequestAsync(int changeRequestId, DecideChangeRequestDto req, string userId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);

            var cr = await context.ProjectChangeRequests.FirstOrDefaultAsync(c => c.Id == changeRequestId);
            if (cr == null || !IsTenantAuthorized(cr.TenantId, tenantId))
                throw new KeyNotFoundException($"Change request #{changeRequestId} not found.");
            if (cr.Status == ChangeRequestStatus.Approved)
                throw new ConflictDomainException("Approved change requests cannot be rejected.");

            cr.Status = ChangeRequestStatus.Rejected;
            cr.ApprovedById = userId;
            cr.ApprovedAt = DateTime.UtcNow;
            cr.ApprovalNotes = req.Notes?.Trim();
            cr.UpdatedAt = DateTime.UtcNow;
            cr.UpdatedBy = userId;
            Audit(context, cr.TenantId, $"ChangeRequestRejected_{cr.Id}", userId, null, $"{cr.ChangeNumber}: {req.Notes}");
            await context.SaveChangesAsync();

            var dossier = await _aggregation.GetProjectDossierAsync(cr.ProjectId);
            return dossier.ChangeRequests.First(c => c.Id == cr.Id);
        }

        public async Task<ProjectHoldEventDto> HoldProjectAsync(int projectId, HoldProjectRequest req, string userId)
        {
            if (string.IsNullOrWhiteSpace(req.Reason)) throw new ArgumentException("Hold reason is required.");
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);

            var project = await context.Projects.FirstOrDefaultAsync(p => p.Id == projectId);
            if (project == null || !IsTenantAuthorized(project.TenantId, tenantId))
                throw new KeyNotFoundException($"Project #{projectId} not found.");
            if (project.Status == ProjectStatus.OnHold)
                throw new ConflictDomainException("Project is already on hold.");
            if (project.Status is ProjectStatus.Closed or ProjectStatus.Cancelled)
                throw new ConflictDomainException($"Cannot place a {project.Status} project on hold.");

            var now = DateTime.UtcNow;
            int cascaded = 0;
            if (req.CascadeHoldActiveJobCards)
            {
                var activeJobs = await context.JobCards
                    .Where(j => j.ProjectId == projectId && (j.Status == JobStatus.Scheduled || j.Status == JobStatus.InProgress))
                    .ToListAsync();
                foreach (var j in activeJobs)
                {
                    var oldSt = j.Status;
                    j.Status = JobStatus.OnHold;
                    j.UpdatedAt = now;
                    j.UpdatedBy = userId;
                    cascaded++;
                    context.SystemAuditLogs.Add(new SystemAuditLog
                    {
                        TenantId = j.TenantId,
                        Module = "JobCards",
                        Action = $"JobStatusChange_{j.Id}",
                        ChangedBy = userId,
                        OldValue = oldSt.ToString(),
                        NewValue = $"OnHold (Project {project.ProjectCode} Hold)",
                        Timestamp = now
                    });
                }
            }

            var hold = new ProjectHoldEvent
            {
                TenantId = project.TenantId,
                ProjectId = projectId,
                InitiatedBy = req.InitiatedBy,
                Reason = req.Reason.Trim(),
                HeldAt = now,
                HeldById = userId,
                CascadeJobCardsHeld = cascaded,
                CreatedAt = now,
                CreatedBy = userId
            };
            context.ProjectHoldEvents.Add(hold);

            var oldProjStatus = project.Status;
            project.Status = ProjectStatus.OnHold;
            project.UpdatedAt = now;
            project.UpdatedBy = userId;
            Audit(context, project.TenantId, $"ProjectHeld_{project.Id}", userId, oldProjStatus.ToString(), $"OnHold ({req.InitiatedBy}): {req.Reason.Trim()}");
            await context.SaveChangesAsync();

            var dossier = await _aggregation.GetProjectDossierAsync(projectId);
            return dossier.HoldEvents.First(h => h.Id == hold.Id);
        }

        public async Task<ProjectHoldEventDto> ResumeProjectAsync(int projectId, ResumeProjectRequest req, string userId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);

            var project = await context.Projects
                .Include(p => p.Phases)
                .Include(p => p.WorkPackages)
                .Include(p => p.Milestones)
                .FirstOrDefaultAsync(p => p.Id == projectId);
            if (project == null || !IsTenantAuthorized(project.TenantId, tenantId))
                throw new KeyNotFoundException($"Project #{projectId} not found.");

            var activeHold = await context.ProjectHoldEvents
                .FirstOrDefaultAsync(h => h.ProjectId == projectId && h.ResumedAt == null);
            if (activeHold == null)
                throw new ConflictDomainException("Project does not have an active hold record to resume.");

            var now = DateTime.UtcNow;
            int holdDays = Math.Max(0, (int)Math.Ceiling((now - activeHold.HeldAt).TotalDays));
            int shiftDays = req.CustomShiftDays ?? (req.ShiftPlannedScheduleByHoldDays ? holdDays : 0);

            activeHold.ResumedAt = now;
            activeHold.ResumedById = userId;
            activeHold.ResumeNotes = req.ResumeNotes?.Trim();
            activeHold.ScheduleShiftDaysApplied = shiftDays;
            activeHold.UpdatedAt = now;
            activeHold.UpdatedBy = userId;

            // Shift working Planned dates ONLY — immutable Baseline dates are NEVER touched!
            if (shiftDays > 0)
            {
                if (project.PlannedEndDate.HasValue) project.PlannedEndDate = project.PlannedEndDate.Value.AddDays(shiftDays);
                foreach (var ph in project.Phases.Where(p => p.Status is not (ProjectPhaseStatus.Completed or ProjectPhaseStatus.Cancelled)))
                {
                    if (ph.PlannedEndDate.HasValue) ph.PlannedEndDate = ph.PlannedEndDate.Value.AddDays(shiftDays);
                }
                foreach (var wp in project.WorkPackages.Where(w => w.Status is not (WorkPackageStatus.Completed or WorkPackageStatus.Cancelled)))
                {
                    if (wp.PlannedEndDate.HasValue) wp.PlannedEndDate = wp.PlannedEndDate.Value.AddDays(shiftDays);
                }
                foreach (var ms in project.Milestones.Where(m => m.Status is MilestoneStatus.Pending or MilestoneStatus.ReadyForVerification))
                {
                    ms.PlannedDate = ms.PlannedDate.AddDays(shiftDays);
                }
            }

            if (req.ResumeHeldJobCards)
            {
                var heldJobs = await context.JobCards
                    .Where(j => j.ProjectId == projectId && j.Status == JobStatus.OnHold)
                    .ToListAsync();
                foreach (var j in heldJobs)
                {
                    j.Status = JobStatus.Scheduled;
                    if (shiftDays > 0 && j.ScheduledEndDate.HasValue)
                    {
                        var oldEnd = j.ScheduledEndDate;
                        j.ScheduledEndDate = j.ScheduledEndDate.Value.AddDays(shiftDays);
                        context.ScheduleRevisions.Add(new ScheduleRevision
                        {
                            TenantId = j.TenantId,
                            JobCardId = j.Id,
                            PreviousStart = j.ScheduledStartDate,
                            PreviousEnd = oldEnd,
                            NewStart = j.ScheduledStartDate,
                            NewEnd = j.ScheduledEndDate,
                            Reason = $"Project {project.ProjectCode} resumed after {holdDays}d hold (+{shiftDays}d shift)",
                            RevisedBy = userId,
                            RevisedAt = now,
                            CreatedAt = now,
                            CreatedBy = userId
                        });
                    }
                    j.UpdatedAt = now;
                    j.UpdatedBy = userId;
                }
            }

            project.Status = ProjectStatus.Active;
            project.UpdatedAt = now;
            project.UpdatedBy = userId;
            Audit(context, project.TenantId, $"ProjectResumed_{project.Id}", userId, "OnHold", $"Active (Hold={holdDays}d, Shifted={shiftDays}d)");
            await context.SaveChangesAsync();

            var dossier = await _aggregation.GetProjectDossierAsync(projectId);
            return dossier.HoldEvents.First(h => h.Id == activeHold.Id);
        }

        public async Task<ProjectRiskIssueDto> CreateRiskIssueAsync(int projectId, UpsertRiskIssueRequest req, string userId)
        {
            if (string.IsNullOrWhiteSpace(req.Title)) throw new ArgumentException("Title is required.");
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);

            var project = await context.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == projectId);
            if (project == null || !IsTenantAuthorized(project.TenantId, tenantId))
                throw new KeyNotFoundException($"Project #{projectId} not found.");

            var pfx = req.RecordType == RiskIssueType.Issue ? "ISS" : "RSK";
            var code = string.IsNullOrWhiteSpace(req.Code)
                ? $"{pfx}-{await context.ProjectRisksAndIssues.CountAsync(r => r.ProjectId == projectId) + 1:D3}"
                : req.Code.Trim().ToUpperInvariant();

            var rec = new ProjectRiskIssue
            {
                TenantId = project.TenantId,
                ProjectId = projectId,
                WorkPackageId = req.WorkPackageId,
                Code = code,
                RecordType = req.RecordType,
                Title = req.Title.Trim(),
                Description = req.Description?.Trim(),
                Probability = req.Probability,
                Impact = req.Impact,
                MitigationPlan = req.MitigationPlan?.Trim(),
                OwnerId = req.OwnerId,
                DueDate = req.DueDate,
                Status = req.Status,
                CostExposureEstimate = req.CostExposureEstimate,
                ScheduleExposureDays = req.ScheduleExposureDays,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId
            };
            context.ProjectRisksAndIssues.Add(rec);
            await context.SaveChangesAsync();

            var dossier = await _aggregation.GetProjectDossierAsync(projectId);
            return dossier.RisksAndIssues.First(r => r.Id == rec.Id);
        }

        public async Task<ProjectRiskIssueDto> UpdateRiskIssueAsync(int riskIssueId, UpsertRiskIssueRequest req, string userId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);

            var rec = await context.ProjectRisksAndIssues.FirstOrDefaultAsync(r => r.Id == riskIssueId);
            if (rec == null || !IsTenantAuthorized(rec.TenantId, tenantId))
                throw new KeyNotFoundException($"Risk/Issue #{riskIssueId} not found.");

            rec.WorkPackageId = req.WorkPackageId;
            rec.Title = string.IsNullOrWhiteSpace(req.Title) ? rec.Title : req.Title.Trim();
            rec.Description = req.Description?.Trim();
            rec.Probability = req.Probability;
            rec.Impact = req.Impact;
            rec.MitigationPlan = req.MitigationPlan?.Trim();
            rec.OwnerId = req.OwnerId;
            rec.DueDate = req.DueDate;
            rec.Status = req.Status;
            rec.CostExposureEstimate = req.CostExposureEstimate;
            rec.ScheduleExposureDays = req.ScheduleExposureDays;
            rec.UpdatedAt = DateTime.UtcNow;
            rec.UpdatedBy = userId;
            await context.SaveChangesAsync();

            var dossier = await _aggregation.GetProjectDossierAsync(rec.ProjectId);
            return dossier.RisksAndIssues.First(r => r.Id == rec.Id);
        }

        public async Task<ProjectDocumentDto> CreateDocumentAsync(int projectId, CreateProjectDocumentRequest req, string userId)
        {
            if (string.IsNullOrWhiteSpace(req.Title) || string.IsNullOrWhiteSpace(req.FileName))
                throw new ArgumentException("Document title and file name are required.");

            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);

            var project = await context.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == projectId);
            if (project == null || !IsTenantAuthorized(project.TenantId, tenantId))
                throw new KeyNotFoundException($"Project #{projectId} not found.");

            int version = 1;
            if (req.SupersedesDocumentId.HasValue)
            {
                var prev = await context.ProjectDocuments.FirstOrDefaultAsync(d => d.Id == req.SupersedesDocumentId.Value && d.ProjectId == projectId);
                if (prev != null)
                {
                    version = prev.VersionNumber + 1;
                    prev.ApprovalStatus = ProjectDocumentApprovalStatus.Superseded;
                }
            }

            var doc = new ProjectDocument
            {
                TenantId = project.TenantId,
                ProjectId = projectId,
                ProjectPhaseId = req.ProjectPhaseId,
                WorkPackageId = req.WorkPackageId,
                MilestoneId = req.MilestoneId,
                ChangeRequestId = req.ChangeRequestId,
                Category = req.Category,
                DocumentCode = req.DocumentCode?.Trim(),
                Title = req.Title.Trim(),
                VersionNumber = version,
                SupersedesDocumentId = req.SupersedesDocumentId,
                FileName = req.FileName.Trim(),
                FilePath = string.IsNullOrWhiteSpace(req.FilePath) ? $"/uploads/projects/{projectId}/{req.FileName.Trim()}" : req.FilePath.Trim(),
                ContentType = req.ContentType,
                FileSizeBytes = req.FileSizeBytes,
                ApprovalStatus = ProjectDocumentApprovalStatus.Submitted,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId
            };
            context.ProjectDocuments.Add(doc);
            await context.SaveChangesAsync();

            var dossier = await _aggregation.GetProjectDossierAsync(projectId);
            return dossier.Documents.First(d => d.Id == doc.Id);
        }

        public async Task<ProjectDocumentDto> ApproveDocumentAsync(int documentId, string userId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);

            var doc = await context.ProjectDocuments.FirstOrDefaultAsync(d => d.Id == documentId);
            if (doc == null || !IsTenantAuthorized(doc.TenantId, tenantId))
                throw new KeyNotFoundException($"Document #{documentId} not found.");

            doc.ApprovalStatus = ProjectDocumentApprovalStatus.Approved;
            doc.ApprovedById = userId;
            doc.ApprovedAt = DateTime.UtcNow;
            doc.UpdatedAt = DateTime.UtcNow;
            doc.UpdatedBy = userId;
            Audit(context, doc.TenantId, $"ProjectDocumentApproved_{doc.Id}", userId, null, $"{doc.Title} v{doc.VersionNumber}");
            await context.SaveChangesAsync();

            var dossier = await _aggregation.GetProjectDossierAsync(doc.ProjectId);
            return dossier.Documents.First(d => d.Id == doc.Id);
        }

        public async Task<ProjectExpenseItemDto> CreateCostAllocationAsync(int projectId, CreateCostAllocationRequest req, string userId)
        {
            if (req.AllocatedAmount <= 0 || req.AllocationPercent <= 0 || req.AllocationPercent > 100)
                throw new ArgumentException("Allocated amount and percentage (0–100%) must be positive.");

            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);

            var project = await context.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == projectId);
            if (project == null || !IsTenantAuthorized(project.TenantId, tenantId))
                throw new KeyNotFoundException($"Project #{projectId} not found.");

            var expense = await context.Expenses.Include(e => e.ProjectAllocations).FirstOrDefaultAsync(e => e.Id == req.ExpenseId);
            if (expense == null || !IsTenantAuthorized(expense.TenantId, tenantId))
                throw new KeyNotFoundException($"Expense #{req.ExpenseId} not found.");

            // Strict zero-double-counting invariant: split allocations ONLY for unlinked shared expenses!
            if (expense.JobCardId.HasValue || expense.ProjectId.HasValue)
                throw new ConflictDomainException("Cannot split-allocate an expense that is already directly attributed to a Job Card or Project.");

            decimal alreadyAllocated = expense.ProjectAllocations.Sum(a => a.AllocatedAmount);
            if (alreadyAllocated + req.AllocatedAmount > expense.Amount + 0.01m)
                throw new ConflictDomainException($"Allocation exceeds unallocated expense balance ({expense.Amount - alreadyAllocated:F2} remaining).");

            var alloc = new ProjectCostAllocation
            {
                TenantId = project.TenantId,
                ExpenseId = req.ExpenseId,
                ProjectId = projectId,
                WorkPackageId = req.WorkPackageId,
                AllocatedAmount = Math.Round(req.AllocatedAmount, 2),
                AllocationPercent = Math.Round(req.AllocationPercent, 2),
                Notes = req.Notes?.Trim(),
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId
            };
            context.ProjectCostAllocations.Add(alloc);
            await context.SaveChangesAsync();

            var dossier = await _aggregation.GetProjectDossierAsync(projectId);
            return dossier.Expenses.First(e => e.AllocationId == alloc.Id);
        }

        public async Task DeleteCostAllocationAsync(int allocationId, string userId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);

            var alloc = await context.ProjectCostAllocations.FirstOrDefaultAsync(a => a.Id == allocationId);
            if (alloc == null || !IsTenantAuthorized(alloc.TenantId, tenantId))
                throw new KeyNotFoundException($"Allocation #{allocationId} not found.");

            context.ProjectCostAllocations.Remove(alloc);
            Audit(context, alloc.TenantId, $"ProjectCostAllocationRemoved_{alloc.Id}", userId, $"{alloc.AllocatedAmount:F2}", null);
            await context.SaveChangesAsync();
        }

        public async Task<ProjectCloseoutDto> ExecuteCloseoutAsync(int projectId, ExecuteProjectCloseoutRequest req, string userId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);

            var project = await context.Projects.FirstOrDefaultAsync(p => p.Id == projectId);
            if (project == null || !IsTenantAuthorized(project.TenantId, tenantId))
                throw new KeyNotFoundException($"Project #{projectId} not found.");
            if (project.Status == ProjectStatus.OnHold)
                throw new ConflictDomainException("Resume the project from hold before executing closeout.");

            var dossier = await _aggregation.GetProjectDossierAsync(projectId);
            var readiness = dossier.CloseoutReadiness;

            if (!readiness.ReadyForCloseout && !req.OverrideOpenItemsWithJustification)
            {
                throw new ConflictDomainException("Project has unresolved closeout gates: " + string.Join(" ", readiness.BlockingItems));
            }
            if (!readiness.ReadyForCloseout && req.OverrideOpenItemsWithJustification && string.IsNullOrWhiteSpace(req.PunchListNotes))
            {
                throw new ArgumentException("Punch list / disposition justification notes are required when overriding open closeout items.");
            }

            var now = DateTime.UtcNow;
            var closeout = await context.ProjectCloseouts.FirstOrDefaultAsync(c => c.ProjectId == projectId);
            if (closeout == null)
            {
                closeout = new ProjectCloseout
                {
                    TenantId = project.TenantId,
                    ProjectId = projectId,
                    CreatedAt = now,
                    CreatedBy = userId
                };
                context.ProjectCloseouts.Add(closeout);
            }

            closeout.AllWorkPackagesClosed = readiness.OpenWorkPackagesCount == 0;
            closeout.AllJobCardsClosedOrDispositioned = readiness.OpenJobCardsCount == 0 || req.OverrideOpenItemsWithJustification;
            closeout.OpenCommitmentsReconciled = readiness.OpenCommittedAmount == 0m || req.OpenCommitmentsReconciled;
            closeout.CriticalIssuesResolved = readiness.OpenCriticalIssuesCount == 0;
            closeout.FinalInvoicingCompleted = req.FinalInvoicingCompleted;
            closeout.HandoverDocumentsDelivered = req.HandoverDocumentsDelivered || readiness.ApprovedHandoverDocsCount > 0;
            closeout.PunchListNotes = req.PunchListNotes?.Trim();
            closeout.LessonsLearned = req.LessonsLearned?.Trim();
            closeout.WarrantyStartDate = req.WarrantyStartDate;
            closeout.WarrantyEndDate = req.WarrantyEndDate;
            closeout.ClientSignOffName = req.ClientSignOffName?.Trim();
            closeout.ClientSignOffDate = req.ClientSignOffDate ?? now;
            closeout.InternalApprovedById = userId;
            closeout.ClosedAt = now;
            closeout.UpdatedAt = now;
            closeout.UpdatedBy = userId;

            project.Status = ProjectStatus.Closed;
            project.ActualEndDate ??= now;
            project.UpdatedAt = now;
            project.UpdatedBy = userId;

            Audit(context, project.TenantId, $"ProjectClosed_{project.Id}", userId, null,
                $"Closed {project.ProjectCode}; ClientSignOff={closeout.ClientSignOffName ?? "Internal"}");
            await context.SaveChangesAsync();

            var updated = await _aggregation.GetProjectDossierAsync(projectId);
            return updated.Closeout!;
        }
    }
}
