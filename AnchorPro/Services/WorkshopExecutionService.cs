using System.Text.Json;
using AnchorPro.Data;
using AnchorPro.Data.Entities;
using AnchorPro.Data.Enums;
using AnchorPro.Data.Models;
using AnchorPro.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace AnchorPro.Services
{
    public class WorkshopExecutionService : IWorkshopExecutionService
    {
        private readonly IDbContextFactory<ApplicationDbContext> _factory;
        private readonly ICurrentTenantService _tenantService;

        private static readonly JsonSerializerOptions JsonOpts = new()
        {
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        public WorkshopExecutionService(
            IDbContextFactory<ApplicationDbContext> factory,
            ICurrentTenantService tenantService)
        {
            _factory = factory;
            _tenantService = tenantService;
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
            => !currentTenantId.HasValue || entityTenantId == currentTenantId;

        private async Task<string> ResolveUserDisplayNameAsync(ApplicationDbContext context, string userId)
        {
            var u = await context.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Id == userId);
            if (u == null) return userId;
            var name = $"{u.FirstName} {u.LastName}".Trim();
            return string.IsNullOrWhiteSpace(name) ? (u.Email ?? userId) : name;
        }

        private async Task<JobCard> GetOwnedJobOrThrowAsync(ApplicationDbContext context, int jobCardId, int? tenantId)
        {
            var job = await context.JobCards.FirstOrDefaultAsync(j => j.Id == jobCardId);
            if (job == null || !IsTenantAuthorized(job.TenantId, tenantId))
                throw new KeyNotFoundException($"Job Card #{jobCardId} not found.");
            return job;
        }

        // ═══════════════════════════════════════════════════════════════════════
        // 1. WORKSHOP BAYS (Phase 2 + Phase 4 Resource Foundation)
        // ═══════════════════════════════════════════════════════════════════════

        public async Task<List<WorkshopBayDto>> GetWorkshopBaysAsync()
        {
            using var context = _factory.CreateDbContext();
            var bays = await context.WorkshopBays.AsNoTracking()
                .OrderBy(b => b.Code)
                .ToListAsync();

            var bayIds = bays.Select(b => b.Id).ToList();
            var activeCounts = bayIds.Any()
                ? await context.JobCards.AsNoTracking()
                    .Where(j => j.WorkshopBayId.HasValue && bayIds.Contains(j.WorkshopBayId.Value)
                                && j.Status != JobStatus.Completed && j.Status != JobStatus.Cancelled)
                    .GroupBy(j => j.WorkshopBayId!.Value)
                    .Select(g => new { BayId = g.Key, Count = g.Count() })
                    .ToDictionaryAsync(x => x.BayId, x => x.Count)
                : new Dictionary<int, int>();

            return bays.Select(b => new WorkshopBayDto
            {
                Id = b.Id,
                Code = b.Code,
                Name = b.Name,
                BayType = b.BayType,
                CapacityUnits = b.CapacityUnits,
                EquipmentCapabilityNotes = b.EquipmentCapabilityNotes,
                IsActive = b.IsActive,
                ActiveJobsAssigned = activeCounts.GetValueOrDefault(b.Id, 0)
            }).ToList();
        }

        public async Task<WorkshopBayDto> CreateWorkshopBayAsync(UpsertWorkshopBayRequest req, string userId)
        {
            if (string.IsNullOrWhiteSpace(req.Code) || string.IsNullOrWhiteSpace(req.Name))
                throw new ArgumentException("Bay code and name are required.");

            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);
            var code = req.Code.Trim().ToUpperInvariant();

            if (await context.WorkshopBays.AnyAsync(b => b.TenantId == tenantId && b.Code == code))
                throw new ConflictDomainException($"Workshop bay code '{code}' already exists.");

            var bay = new WorkshopBay
            {
                TenantId = tenantId,
                Code = code,
                Name = req.Name.Trim(),
                BayType = string.IsNullOrWhiteSpace(req.BayType) ? "General Mechanical" : req.BayType.Trim(),
                CapacityUnits = Math.Max(1, req.CapacityUnits),
                EquipmentCapabilityNotes = req.EquipmentCapabilityNotes?.Trim(),
                IsActive = req.IsActive,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId
            };
            context.WorkshopBays.Add(bay);
            await context.SaveChangesAsync();

            return new WorkshopBayDto
            {
                Id = bay.Id, Code = bay.Code, Name = bay.Name, BayType = bay.BayType,
                CapacityUnits = bay.CapacityUnits, EquipmentCapabilityNotes = bay.EquipmentCapabilityNotes,
                IsActive = bay.IsActive, ActiveJobsAssigned = 0
            };
        }

        public async Task<WorkshopBayDto> UpdateWorkshopBayAsync(int id, UpsertWorkshopBayRequest req, string userId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);
            var bay = await context.WorkshopBays.FirstOrDefaultAsync(b => b.Id == id);
            if (bay == null || !IsTenantAuthorized(bay.TenantId, tenantId))
                throw new KeyNotFoundException($"Workshop bay #{id} not found.");

            var code = string.IsNullOrWhiteSpace(req.Code) ? bay.Code : req.Code.Trim().ToUpperInvariant();
            if (code != bay.Code && await context.WorkshopBays.AnyAsync(b => b.TenantId == bay.TenantId && b.Code == code && b.Id != id))
                throw new ConflictDomainException($"Workshop bay code '{code}' already exists.");

            bay.Code = code;
            if (!string.IsNullOrWhiteSpace(req.Name)) bay.Name = req.Name.Trim();
            if (!string.IsNullOrWhiteSpace(req.BayType)) bay.BayType = req.BayType.Trim();
            bay.CapacityUnits = Math.Max(1, req.CapacityUnits);
            bay.EquipmentCapabilityNotes = req.EquipmentCapabilityNotes?.Trim();
            bay.IsActive = req.IsActive;
            bay.UpdatedAt = DateTime.UtcNow;
            bay.UpdatedBy = userId;
            await context.SaveChangesAsync();

            var active = await context.JobCards.CountAsync(j => j.WorkshopBayId == bay.Id && j.Status != JobStatus.Completed && j.Status != JobStatus.Cancelled);
            return new WorkshopBayDto
            {
                Id = bay.Id, Code = bay.Code, Name = bay.Name, BayType = bay.BayType,
                CapacityUnits = bay.CapacityUnits, EquipmentCapabilityNotes = bay.EquipmentCapabilityNotes,
                IsActive = bay.IsActive, ActiveJobsAssigned = active
            };
        }

        public async Task<List<WorkshopBayDto>> SeedStandardBaysAsync(string userId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);
            var existing = await context.WorkshopBays.Where(b => b.TenantId == tenantId).Select(b => b.Code).ToListAsync();
            var set = new HashSet<string>(existing, StringComparer.OrdinalIgnoreCase);

            var defaults = new (string Code, string Name, string Type, int Cap, string Notes)[]
            {
                ("BAY-01", "Heavy Mechanical Bay 1", "Heavy Mechanical", 1, "20T overhead crane, pit access, haul trucks & dozers"),
                ("BAY-02", "Heavy Mechanical Bay 2", "Heavy Mechanical", 1, "20T overhead crane, excavators & wheel loaders"),
                ("BAY-03", "Engine & Transmission Overhaul Room", "Component Overhaul", 2, "Clean room, engine stands, dynamometer prep"),
                ("BAY-04", "Hydraulics & Cylinder Shop", "Hydraulics", 2, "Cylinder bench, 400-bar test rig, hose crimper"),
                ("BAY-05", "Fabrication & Welding Bay", "Fabrication & Welding", 2, "Line boring, MIG/TIG/stick, bucket rebuilds"),
                ("BAY-06", "Wash, Diagnostics & Final QC Bay", "Inspection & Commissioning", 1, "Pressure wash, electrical diagnostics, final sign-off")
            };

            var nowUtc = DateTime.UtcNow;
            foreach (var d in defaults)
            {
                if (set.Contains(d.Code)) continue;
                context.WorkshopBays.Add(new WorkshopBay
                {
                    TenantId = tenantId,
                    Code = d.Code,
                    Name = d.Name,
                    BayType = d.Type,
                    CapacityUnits = d.Cap,
                    EquipmentCapabilityNotes = d.Notes,
                    IsActive = true,
                    CreatedAt = nowUtc,
                    CreatedBy = userId
                });
            }
            await context.SaveChangesAsync();
            return await GetWorkshopBaysAsync();
        }

        // ═══════════════════════════════════════════════════════════════════════
        // 2. JOB EXECUTION 360 OVERVIEW & INTAKE/SCOPE
        // ═══════════════════════════════════════════════════════════════════════

        public async Task<JobExecutionOverviewDto?> GetJobExecutionOverviewAsync(int jobCardId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = _tenantService.TenantId;

            var job = await context.JobCards
                .Include(j => j.Supervisor)
                .Include(j => j.WorkshopBay)
                .Include(j => j.PermitToWork)
                .Include(j => j.JobTasks)
                .Include(j => j.JobCardParts).ThenInclude(p => p.InventoryItem)
                .Include(j => j.JobCardTechnicians).ThenInclude(t => t.Technician)
                .Include(j => j.QualityInspections)
                .Include(j => j.ReworkRecords).ThenInclude(r => r.AssignedTechnician)
                .Include(j => j.EquipmentRelease)
                .AsNoTracking()
                .FirstOrDefaultAsync(j => j.Id == jobCardId);

            if (job == null || !IsTenantAuthorized(job.TenantId, tenantId))
                return null;

            var openPrs = await context.PurchaseRequisitions.AsNoTracking()
                .CountAsync(pr => pr.JobCardId == jobCardId && pr.Status != PurchaseRequisitionStatus.Rejected && pr.Status != PurchaseRequisitionStatus.ConvertedToPO && pr.Status != PurchaseRequisitionStatus.Cancelled);

            var matSummary = BuildMaterialReadinessSummary(job.JobCardParts.ToList(), openPrs);
            var safetyGate = BuildSafetyGateStatus(job);
            var wbsSummary = BuildWbsSummary(job.JobTasks.ToList());
            var releaseDto = BuildReleaseDto(job);

            return new JobExecutionOverviewDto
            {
                JobCardId = job.Id,
                ReportedFault = job.ReportedFault,
                InitialInspectionNotes = job.InitialInspectionNotes,
                Diagnosis = job.Diagnosis,
                RepairScope = job.RepairScope,
                SupervisorId = job.SupervisorId,
                SupervisorName = job.Supervisor != null ? $"{job.Supervisor.FirstName} {job.Supervisor.LastName}".Trim() : null,
                RequiredCompletionDate = job.RequiredCompletionDate,
                WorkshopBayId = job.WorkshopBayId,
                WorkshopBayCode = job.WorkshopBay?.Code,
                WorkshopBayName = job.WorkshopBay?.Name,
                ProductionStage = job.ProductionStage,
                RequiresSafetyPermit = job.RequiresSafetyPermit,
                CommercialClearance = job.CommercialClearance,
                Crew = job.JobCardTechnicians
                    .OrderBy(c => c.AssignedAt)
                    .Select(c => new JobCardTechnicianDto
                    {
                        Id = c.Id,
                        JobCardId = c.JobCardId,
                        TechnicianId = c.TechnicianId,
                        TechnicianName = c.Technician != null ? $"{c.Technician.FirstName} {c.Technician.LastName}".Trim() : c.TechnicianId,
                        EmployeeNumber = c.Technician?.EmployeeNumber,
                        RoleOnJob = c.RoleOnJob,
                        AllocatedHours = c.AllocatedHours,
                        AssignedAt = c.AssignedAt
                    }).ToList(),
                MaterialReadiness = matSummary,
                SafetyGate = safetyGate,
                WbsSummary = wbsSummary,
                QualityInspections = job.QualityInspections
                    .OrderByDescending(q => q.InspectionDate)
                    .Select(MapInspectionDto).ToList(),
                ReworkRecords = job.ReworkRecords
                    .OrderByDescending(r => r.CreatedAt)
                    .Select(MapReworkDto).ToList(),
                Release = releaseDto
            };
        }

        public async Task<JobExecutionOverviewDto> UpdateJobIntakeScopeAsync(int jobCardId, UpdateJobIntakeScopeRequest req, string userId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);
            var job = await GetOwnedJobOrThrowAsync(context, jobCardId, tenantId);

            if (!string.IsNullOrWhiteSpace(req.SupervisorId))
            {
                var sup = await context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == req.SupervisorId);
                if (sup == null || !IsTenantAuthorized(sup.TenantId, tenantId))
                    throw new ArgumentException("Selected supervisor does not belong to this tenant.");
            }

            if (req.WorkshopBayId.HasValue)
            {
                var bay = await context.WorkshopBays.AsNoTracking().FirstOrDefaultAsync(b => b.Id == req.WorkshopBayId.Value);
                if (bay == null || !IsTenantAuthorized(bay.TenantId, tenantId))
                    throw new ArgumentException("Selected workshop bay does not belong to this tenant.");
            }

            job.ReportedFault = req.ReportedFault?.Trim();
            job.InitialInspectionNotes = req.InitialInspectionNotes?.Trim();
            job.Diagnosis = req.Diagnosis?.Trim();
            job.RepairScope = req.RepairScope?.Trim();
            job.SupervisorId = string.IsNullOrWhiteSpace(req.SupervisorId) ? null : req.SupervisorId;
            job.RequiredCompletionDate = req.RequiredCompletionDate?.ToUniversalTime();
            job.WorkshopBayId = req.WorkshopBayId;
            job.RequiresSafetyPermit = req.RequiresSafetyPermit;
            if (req.ProductionStage.HasValue && req.ProductionStage.Value != JobProductionStage.Released)
                job.ProductionStage = req.ProductionStage.Value;

            job.UpdatedAt = DateTime.UtcNow;
            job.UpdatedBy = userId;
            await context.SaveChangesAsync();

            return (await GetJobExecutionOverviewAsync(jobCardId))!;
        }

        // ═══════════════════════════════════════════════════════════════════════
        // 3. MULTI-TECHNICIAN CREW ALLOCATION
        // ═══════════════════════════════════════════════════════════════════════

        public async Task<JobCardTechnicianDto> AssignCrewTechnicianAsync(int jobCardId, AssignCrewTechnicianRequest req, string userId)
        {
            if (string.IsNullOrWhiteSpace(req.TechnicianId))
                throw new ArgumentException("TechnicianId is required.");

            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);
            var job = await GetOwnedJobOrThrowAsync(context, jobCardId, tenantId);

            var tech = await context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == req.TechnicianId);
            if (tech == null || !IsTenantAuthorized(tech.TenantId, tenantId))
                throw new ArgumentException("Selected technician does not belong to this tenant.");

            var existing = await context.JobCardTechnicians
                .FirstOrDefaultAsync(jt => jt.JobCardId == jobCardId && jt.TechnicianId == req.TechnicianId);

            var nowUtc = DateTime.UtcNow;
            if (existing != null)
            {
                existing.RoleOnJob = string.IsNullOrWhiteSpace(req.RoleOnJob) ? existing.RoleOnJob : req.RoleOnJob.Trim();
                existing.AllocatedHours = Math.Max(0m, req.AllocatedHours);
                existing.UpdatedAt = nowUtc;
                existing.UpdatedBy = userId;
            }
            else
            {
                existing = new JobCardTechnician
                {
                    TenantId = job.TenantId,
                    JobCardId = jobCardId,
                    TechnicianId = req.TechnicianId,
                    RoleOnJob = string.IsNullOrWhiteSpace(req.RoleOnJob) ? "Technician" : req.RoleOnJob.Trim(),
                    AllocatedHours = Math.Max(0m, req.AllocatedHours),
                    AssignedAt = nowUtc,
                    CreatedAt = nowUtc,
                    CreatedBy = userId
                };
                context.JobCardTechnicians.Add(existing);
            }

            // Sync primary technician on JobCard if not set yet or explicitly assigned as Lead
            if (string.IsNullOrEmpty(job.AssignedTechnicianId) || existing.RoleOnJob.Equals("Lead", StringComparison.OrdinalIgnoreCase))
            {
                job.AssignedTechnicianId = req.TechnicianId;
                job.UpdatedAt = nowUtc;
                job.UpdatedBy = userId;
            }

            await context.SaveChangesAsync();

            return new JobCardTechnicianDto
            {
                Id = existing.Id,
                JobCardId = existing.JobCardId,
                TechnicianId = existing.TechnicianId,
                TechnicianName = $"{tech.FirstName} {tech.LastName}".Trim(),
                EmployeeNumber = tech.EmployeeNumber,
                RoleOnJob = existing.RoleOnJob,
                AllocatedHours = existing.AllocatedHours,
                AssignedAt = existing.AssignedAt
            };
        }

        public async Task RemoveCrewTechnicianAsync(int jobCardId, int crewEntryId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = _tenantService.TenantId;
            await GetOwnedJobOrThrowAsync(context, jobCardId, tenantId);

            var entry = await context.JobCardTechnicians
                .FirstOrDefaultAsync(jt => jt.Id == crewEntryId && jt.JobCardId == jobCardId);
            if (entry == null) return;

            context.JobCardTechnicians.Remove(entry);
            await context.SaveChangesAsync();
        }

        // ═══════════════════════════════════════════════════════════════════════
        // 4. WBS TASK DEPENDENCIES & PLANNED VS ACTUAL
        // ═══════════════════════════════════════════════════════════════════════

        public async Task<JobTask> UpdateTaskWbsAsync(int taskId, UpdateTaskWbsRequest req, string userId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);

            var task = await context.JobTasks.FirstOrDefaultAsync(t => t.Id == taskId);
            if (task == null || !IsTenantAuthorized(task.TenantId, tenantId))
                throw new KeyNotFoundException($"Job task #{taskId} not found.");

            if (!string.IsNullOrWhiteSpace(req.AssignedTechnicianId))
            {
                var tech = await context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == req.AssignedTechnicianId);
                if (tech == null || !IsTenantAuthorized(tech.TenantId, tenantId))
                    throw new ArgumentException("Assigned technician does not belong to this tenant.");
            }

            // Validate dependency belongs to same JobCard & has no cycle
            if (req.DependsOnTaskId.HasValue)
            {
                if (req.DependsOnTaskId.Value == task.Id)
                    throw new ArgumentException("A task cannot depend on itself.");

                var jobTasks = await context.JobTasks.AsNoTracking()
                    .Where(t => t.JobCardId == task.JobCardId)
                    .Select(t => new { t.Id, t.DependsOnTaskId })
                    .ToDictionaryAsync(t => t.Id);

                if (!jobTasks.ContainsKey(req.DependsOnTaskId.Value))
                    throw new ArgumentException("Predecessor task must belong to the same Job Card.");

                var visited = new HashSet<int> { task.Id };
                int? cursor = req.DependsOnTaskId;
                while (cursor.HasValue)
                {
                    if (!visited.Add(cursor.Value))
                        throw new ArgumentException("Circular task dependency detected.");
                    cursor = jobTasks.TryGetValue(cursor.Value, out var node) ? node.DependsOnTaskId : null;
                }
            }

            var nowUtc = DateTime.UtcNow;
            if (!string.IsNullOrWhiteSpace(req.Name)) task.Name = req.Name.Trim();
            if (req.Instructions != null) task.Instructions = req.Instructions.Trim();
            task.AssignedTechnicianId = string.IsNullOrWhiteSpace(req.AssignedTechnicianId) ? null : req.AssignedTechnicianId;
            task.RequiredSkill = req.RequiredSkill?.Trim();
            task.DependsOnTaskId = req.DependsOnTaskId;
            task.PlannedStartDate = req.PlannedStartDate?.ToUniversalTime();
            task.PlannedEndDate = req.PlannedEndDate?.ToUniversalTime();
            if (req.EstimatedDurationMinutes.HasValue) task.EstimatedDurationMinutes = Math.Max(0, req.EstimatedDurationMinutes.Value);
            if (req.ActualDurationMinutes.HasValue) task.ActualDurationMinutes = Math.Max(0, req.ActualDurationMinutes.Value);
            task.CompletionNotes = req.CompletionNotes?.Trim();
            task.DelayReason = req.DelayReason?.Trim();

            if (req.TaskStatus.HasValue)
            {
                if (req.TaskStatus.Value == JobTaskStatus.Completed)
                {
                    await ValidateTaskDependencyCanCompleteAsync(context, task);
                    task.IsCompleted = true;
                    task.CompletedAt ??= nowUtc;
                }
                else
                {
                    if (req.TaskStatus.Value == JobTaskStatus.InProgress)
                    {
                        await ValidateTaskDependencyCanCompleteAsync(context, task);
                        task.ActualStartDate ??= nowUtc;
                    }
                    task.IsCompleted = false;
                    task.CompletedAt = null;
                }
                task.TaskStatus = req.TaskStatus.Value;
            }

            task.UpdatedAt = nowUtc;
            task.UpdatedBy = userId;
            await context.SaveChangesAsync();
            return task;
        }

        public async Task ValidateTaskDependencyCanCompleteAsync(ApplicationDbContext context, JobTask task)
        {
            if (!task.DependsOnTaskId.HasValue) return;
            var pred = await context.JobTasks.AsNoTracking().FirstOrDefaultAsync(t => t.Id == task.DependsOnTaskId.Value);
            if (pred != null && !pred.IsCompleted)
            {
                throw new ConflictDomainException(
                    $"Task '{task.Name}' depends on '{pred.Name}', which is not completed yet.");
            }
        }

        // ═══════════════════════════════════════════════════════════════════════
        // 5. MATERIAL RESERVATIONS, RETURNS & READINESS ENGINE
        // ═══════════════════════════════════════════════════════════════════════

        public async Task<MaterialReadinessSummaryDto> ReservePartForJobAsync(int jobCardPartId, string userId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);

            await using var tx = await context.Database.BeginTransactionAsync();
            var part = await context.JobCardParts
                .Include(p => p.JobCard)
                .FirstOrDefaultAsync(p => p.Id == jobCardPartId);

            if (part == null || part.JobCard == null || !IsTenantAuthorized(part.JobCard.TenantId, tenantId))
                throw new KeyNotFoundException($"Job Card part line #{jobCardPartId} not found.");
            if (part.IsIssued)
                throw new ConflictDomainException("Part line has already been issued to the job.");

            await context.Database.ExecuteSqlRawAsync("SELECT 1 FROM \"InventoryItems\" WHERE \"Id\" = {0} FOR UPDATE", part.InventoryItemId);
            var item = await context.InventoryItems.FirstOrDefaultAsync(i => i.Id == part.InventoryItemId);
            if (item == null || !IsTenantAuthorized(item.TenantId, tenantId))
                throw new KeyNotFoundException("Linked inventory item not found.");

            int neededAdditional = Math.Max(0, part.QuantityUsed - part.QuantityReserved);
            if (neededAdditional == 0)
            {
                await tx.RollbackAsync();
                return await GetMaterialReadinessForJobAsync(context, part.JobCardId);
            }

            int available = item.QuantityOnHand - item.QuantityReserved;
            if (available < neededAdditional)
            {
                throw new ConflictDomainException(
                    $"Insufficient unreserved stock for '{item.Name}'. On hand: {item.QuantityOnHand}, Already reserved: {item.QuantityReserved}, Available: {Math.Max(0, available)}, Requested: {neededAdditional}.");
            }

            item.QuantityReserved += neededAdditional;
            part.QuantityReserved += neededAdditional;
            part.UpdatedAt = DateTime.UtcNow;
            part.UpdatedBy = userId;

            await context.SaveChangesAsync();
            await RecalculateMaterialReadinessAsync(context, part.JobCardId);
            await tx.CommitAsync();

            return await GetMaterialReadinessForJobAsync(context, part.JobCardId);
        }

        public async Task<MaterialReadinessSummaryDto> ReleasePartReservationAsync(int jobCardPartId, string userId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);

            await using var tx = await context.Database.BeginTransactionAsync();
            var part = await context.JobCardParts
                .Include(p => p.JobCard)
                .FirstOrDefaultAsync(p => p.Id == jobCardPartId);

            if (part == null || part.JobCard == null || !IsTenantAuthorized(part.JobCard.TenantId, tenantId))
                throw new KeyNotFoundException($"Job Card part line #{jobCardPartId} not found.");

            if (part.QuantityReserved > 0)
            {
                await context.Database.ExecuteSqlRawAsync("SELECT 1 FROM \"InventoryItems\" WHERE \"Id\" = {0} FOR UPDATE", part.InventoryItemId);
                var item = await context.InventoryItems.FirstOrDefaultAsync(i => i.Id == part.InventoryItemId);
                if (item != null)
                {
                    item.QuantityReserved = Math.Max(0, item.QuantityReserved - part.QuantityReserved);
                }
                part.QuantityReserved = 0;
                part.UpdatedAt = DateTime.UtcNow;
                part.UpdatedBy = userId;
                await context.SaveChangesAsync();
            }

            await RecalculateMaterialReadinessAsync(context, part.JobCardId);
            await tx.CommitAsync();

            return await GetMaterialReadinessForJobAsync(context, part.JobCardId);
        }

        public async Task<MaterialReadinessSummaryDto> ReturnPartFromJobAsync(int jobCardPartId, int quantityToReturn, string userId)
        {
            if (quantityToReturn <= 0)
                throw new ArgumentException("Return quantity must be greater than zero.");

            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);

            await using var tx = await context.Database.BeginTransactionAsync();
            var part = await context.JobCardParts
                .Include(p => p.JobCard)
                .FirstOrDefaultAsync(p => p.Id == jobCardPartId);

            if (part == null || part.JobCard == null || !IsTenantAuthorized(part.JobCard.TenantId, tenantId))
                throw new KeyNotFoundException($"Job Card part line #{jobCardPartId} not found.");
            if (!part.IsIssued)
                throw new ConflictDomainException("Cannot return parts that have not been issued yet.");
            if (quantityToReturn > part.QuantityUsed)
                throw new ArgumentException($"Cannot return {quantityToReturn} units when only {part.QuantityUsed} units are issued on this job.");

            await context.Database.ExecuteSqlRawAsync("SELECT 1 FROM \"InventoryItems\" WHERE \"Id\" = {0} FOR UPDATE", part.InventoryItemId);
            var item = await context.InventoryItems.FirstOrDefaultAsync(i => i.Id == part.InventoryItemId);
            if (item == null) throw new KeyNotFoundException("Inventory item not found.");

            item.QuantityOnHand += quantityToReturn;
            item.UpdatedAt = DateTime.UtcNow;
            item.UpdatedBy = userId;

            part.QuantityUsed -= quantityToReturn;
            part.QuantityReturned += quantityToReturn;
            part.UpdatedAt = DateTime.UtcNow;
            part.UpdatedBy = userId;

            context.SystemAuditLogs.Add(new SystemAuditLog
            {
                TenantId = part.JobCard.TenantId,
                Module = "Inventory",
                Action = $"MaterialReturn_Job{part.JobCardId}",
                ChangedBy = userId,
                OldValue = $"Item={item.PartNumber}, IssuedQty={part.QuantityUsed + quantityToReturn}",
                NewValue = $"Returned={quantityToReturn}, NetUsed={part.QuantityUsed}, StockOnHand={item.QuantityOnHand}",
                Timestamp = DateTime.UtcNow
            });

            await context.SaveChangesAsync();
            await RecalculateMaterialReadinessAsync(context, part.JobCardId);
            await tx.CommitAsync();

            return await GetMaterialReadinessForJobAsync(context, part.JobCardId);
        }

        public async Task RecalculateMaterialReadinessAsync(ApplicationDbContext context, int jobCardId)
        {
            var job = await context.JobCards
                .Include(j => j.JobCardParts).ThenInclude(p => p.InventoryItem)
                .FirstOrDefaultAsync(j => j.Id == jobCardId);
            if (job == null) return;

            var openPrs = await context.PurchaseRequisitions.AsNoTracking()
                .CountAsync(pr => pr.JobCardId == jobCardId && pr.Status != PurchaseRequisitionStatus.Rejected && pr.Status != PurchaseRequisitionStatus.ConvertedToPO && pr.Status != PurchaseRequisitionStatus.Cancelled);

            var summary = BuildMaterialReadinessSummary(job.JobCardParts.ToList(), openPrs);
            job.MaterialReadiness = summary.Status;
            await context.SaveChangesAsync();
        }

        private async Task<MaterialReadinessSummaryDto> GetMaterialReadinessForJobAsync(ApplicationDbContext context, int jobCardId)
        {
            var parts = await context.JobCardParts
                .Include(p => p.InventoryItem)
                .AsNoTracking()
                .Where(p => p.JobCardId == jobCardId)
                .ToListAsync();
            var openPrs = await context.PurchaseRequisitions.AsNoTracking()
                .CountAsync(pr => pr.JobCardId == jobCardId && pr.Status != PurchaseRequisitionStatus.Rejected && pr.Status != PurchaseRequisitionStatus.ConvertedToPO && pr.Status != PurchaseRequisitionStatus.Cancelled);
            return BuildMaterialReadinessSummary(parts, openPrs);
        }

        private static MaterialReadinessSummaryDto BuildMaterialReadinessSummary(List<JobCardPart> parts, int openPrs)
        {
            var dto = new MaterialReadinessSummaryDto
            {
                TotalLines = parts.Count,
                OpenRequisitionsCount = openPrs
            };

            if (!parts.Any())
            {
                dto.Status = openPrs > 0 ? MaterialReadinessStatus.BlockedByProcurement : MaterialReadinessStatus.NotRequired;
                dto.StatusLabel = openPrs > 0 ? "Blocked by Procurement" : "No Parts Required";
                return dto;
            }

            foreach (var p in parts)
            {
                var onHand = p.InventoryItem?.QuantityOnHand ?? 0;
                var reservedGlobal = p.InventoryItem?.QuantityReserved ?? 0;
                var available = Math.Max(0, onHand - reservedGlobal);

                string lineStatus;
                if (p.IsIssued)
                {
                    lineStatus = "Issued";
                    dto.IssuedLines++;
                }
                else if (p.QuantityReserved >= p.QuantityUsed && p.QuantityUsed > 0)
                {
                    lineStatus = "Reserved";
                    dto.ReservedLines++;
                }
                else if (available + p.QuantityReserved >= p.QuantityUsed)
                {
                    lineStatus = "InStock";
                }
                else
                {
                    lineStatus = "Short";
                    dto.ShortLines++;
                }

                dto.Lines.Add(new MaterialReadinessLineDto
                {
                    JobCardPartId = p.Id,
                    InventoryItemId = p.InventoryItemId,
                    PartNumber = p.InventoryItem?.PartNumber ?? "—",
                    PartName = p.InventoryItem?.Name ?? $"Item #{p.InventoryItemId}",
                    QuantityRequired = p.QuantityUsed,
                    QuantityReserved = p.QuantityReserved,
                    QuantityReturned = p.QuantityReturned,
                    IsIssued = p.IsIssued,
                    StockOnHand = onHand,
                    StockAvailable = available,
                    LineStatus = lineStatus
                });
            }

            if (dto.ShortLines > 0)
            {
                dto.Status = openPrs > 0 ? MaterialReadinessStatus.BlockedByProcurement
                    : (dto.IssuedLines + dto.ReservedLines > 0 ? MaterialReadinessStatus.PartiallyReady : MaterialReadinessStatus.AwaitingMaterials);
            }
            else if (dto.IssuedLines + dto.ReservedLines == dto.TotalLines)
            {
                dto.Status = MaterialReadinessStatus.FullyReady;
            }
            else if (dto.IssuedLines + dto.ReservedLines > 0)
            {
                dto.Status = MaterialReadinessStatus.PartiallyReady;
            }
            else
            {
                dto.Status = MaterialReadinessStatus.AwaitingMaterials;
            }

            dto.StatusLabel = dto.Status switch
            {
                MaterialReadinessStatus.FullyReady => "Fully Ready",
                MaterialReadinessStatus.PartiallyReady => "Partially Ready",
                MaterialReadinessStatus.BlockedByProcurement => "Blocked by Procurement",
                MaterialReadinessStatus.AwaitingMaterials => "Awaiting Materials",
                _ => "Not Required"
            };

            return dto;
        }

        // ═══════════════════════════════════════════════════════════════════════
        // 6. SAFETY / LOTO PRE-START GATE
        // ═══════════════════════════════════════════════════════════════════════

        public async Task ValidateSafetyGateForStartAsync(ApplicationDbContext context, JobCard job)
        {
            if (!job.RequiresSafetyPermit) return;

            var permit = await context.PermitsToWork.AsNoTracking()
                .FirstOrDefaultAsync(p => p.JobCardId == job.Id);

            if (permit == null || permit.Status != PermitStatus.Active)
            {
                throw new UnprocessableDomainException(
                    "Safety Gate Blocked: This job requires an active Permit-to-Work (PTW) with LOTO & isolation checks before work can start.",
                    code: "SAFETY_PERMIT_REQUIRED",
                    details: new { jobCardId = job.Id, hasPermit = permit != null, permitStatus = permit?.Status.ToString() });
            }

            if (!(permit.IsIsolated && permit.IsLotoApplied && permit.IsAreaSecure && permit.IsPpeChecked))
            {
                throw new UnprocessableDomainException(
                    "Safety Gate Blocked: Permit-to-Work is missing mandatory Isolation, LOTO, Area Secure, or PPE verification checks.",
                    code: "SAFETY_CHECKS_INCOMPLETE",
                    details: new { permit.Id, permit.IsIsolated, permit.IsLotoApplied, permit.IsAreaSecure, permit.IsPpeChecked });
            }
        }

        private static SafetyGateStatusDto BuildSafetyGateStatus(JobCard job)
        {
            var p = job.PermitToWork;
            bool hasActive = p != null && p.Status == PermitStatus.Active;
            bool allPassed = p != null && p.IsIsolated && p.IsLotoApplied && p.IsAreaSecure && p.IsPpeChecked;
            bool canStart = !job.RequiresSafetyPermit || (hasActive && allPassed);

            string? reason = null;
            if (!canStart)
            {
                reason = !hasActive
                    ? "Active Permit-to-Work required before starting execution."
                    : "Complete Isolation, LOTO, Area Secure, and PPE checks on the Permit-to-Work.";
            }

            return new SafetyGateStatusDto
            {
                IsRequired = job.RequiresSafetyPermit,
                HasActivePermit = hasActive,
                PermitId = p?.Id,
                IsIsolated = p?.IsIsolated ?? false,
                IsLotoApplied = p?.IsLotoApplied ?? false,
                IsAreaSecure = p?.IsAreaSecure ?? false,
                IsPpeChecked = p?.IsPpeChecked ?? false,
                ToolboxTalkCompleted = p?.ToolboxTalkCompleted ?? false,
                AllChecksPassed = allPassed,
                CanStartWork = canStart,
                BlockingReason = reason
            };
        }

        private static WbsTaskSummaryDto BuildWbsSummary(List<JobTask> tasks)
        {
            int total = tasks.Count;
            int completed = tasks.Count(t => t.IsCompleted || t.TaskStatus == JobTaskStatus.Completed);
            int inProgress = tasks.Count(t => !t.IsCompleted && t.TaskStatus == JobTaskStatus.InProgress);
            int blocked = tasks.Count(t => !t.IsCompleted && t.TaskStatus == JobTaskStatus.Blocked);
            int planned = tasks.Sum(t => t.EstimatedDurationMinutes);
            int actual = tasks.Sum(t => t.ActualDurationMinutes);

            return new WbsTaskSummaryDto
            {
                TotalTasks = total,
                CompletedTasks = completed,
                InProgressTasks = inProgress,
                BlockedTasks = blocked,
                TotalPlannedMinutes = planned,
                TotalActualMinutes = actual,
                ProgressPercent = total > 0 ? (int)Math.Round((double)completed / total * 100) : 0
            };
        }

        // ═══════════════════════════════════════════════════════════════════════
        // 7. 4-STAGE QC, REWORK & EQUIPMENT RELEASE (GATE PASS)
        // ═══════════════════════════════════════════════════════════════════════

        public async Task EnsureReleaseDraftOnWorkCompletedAsync(ApplicationDbContext context, JobCard job, string userId)
        {
            var nowUtc = DateTime.UtcNow;
            var release = await context.EquipmentReleases.FirstOrDefaultAsync(r => r.JobCardId == job.Id);
            if (release == null)
            {
                var count = await context.EquipmentReleases.CountAsync(r => r.TenantId == job.TenantId);
                var gp = $"GP-{nowUtc.Year}-{(count + 1001)}";

                // Customer-owned jobs default to requiring Commercial Clearance; internal jobs default to NotRequired
                var defaultComm = job.CustomerId.HasValue
                    ? CommercialClearanceStatus.Pending
                    : CommercialClearanceStatus.NotRequired;

                if (!job.EquipmentId.HasValue)
                    throw new UnprocessableDomainException("Equipment gate-pass release applies only to equipment-linked job cards. Non-equipment project work packages are closed via Project Closeout.");

                release = new EquipmentRelease
                {
                    TenantId = job.TenantId,
                    JobCardId = job.Id,
                    EquipmentId = job.EquipmentId.Value,
                    GatePassNumber = gp,
                    WorkCompletedAt = nowUtc,
                    CommercialClearanceStatus = defaultComm,
                    CreatedAt = nowUtc,
                    CreatedBy = userId
                };
                context.EquipmentReleases.Add(release);
                job.CommercialClearance = defaultComm;
            }
            else
            {
                release.WorkCompletedAt ??= nowUtc;
                release.UpdatedAt = nowUtc;
                release.UpdatedBy = userId;
            }

            // Work Completion explicitly transitions to AwaitingQualityInspection — NEVER auto-released!
            if (job.ProductionStage != JobProductionStage.Released && job.ProductionStage != JobProductionStage.QualityApproved)
            {
                job.ProductionStage = JobProductionStage.AwaitingQualityInspection;
            }
        }

        public async Task<QualityInspectionDto> RecordQualityInspectionAsync(
            int jobCardId, CreateQualityInspectionRequest req, string userId, IList<string> userRoles)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);
            var job = await GetOwnedJobOrThrowAsync(context, jobCardId, tenantId);

            var inspectorName = await ResolveUserDisplayNameAsync(context, userId);
            var nowUtc = DateTime.UtcNow;
            bool isSupervisorOrAdmin = userRoles.Any(r =>
                r.Equals("Admin", StringComparison.OrdinalIgnoreCase) ||
                r.Equals("Supervisor", StringComparison.OrdinalIgnoreCase));

            var checklist = (req.ChecklistItems ?? new())
                .Where(c => !string.IsNullOrWhiteSpace(c.Item))
                .ToList();

            var inspection = new QualityInspection
            {
                TenantId = job.TenantId,
                JobCardId = job.Id,
                InspectorUserId = userId,
                InspectorName = inspectorName,
                InspectionDate = nowUtc,
                ChecklistJson = checklist.Any() ? JsonSerializer.Serialize(checklist, JsonOpts) : null,
                Result = req.Result,
                DefectsSummary = req.DefectsSummary?.Trim(),
                TestResultsNotes = req.TestResultsNotes?.Trim(),
                CreatedAt = nowUtc,
                CreatedBy = userId
            };

            if (req.SignOffNow && isSupervisorOrAdmin && (req.Result == QualityInspectionResult.Passed || req.Result == QualityInspectionResult.ConditionalPass))
            {
                inspection.SupervisorSignOffBy = inspectorName;
                inspection.SupervisorSignOffAt = nowUtc;
            }

            context.QualityInspections.Add(inspection);
            await context.SaveChangesAsync();

            // Update Job ProductionStage & EquipmentRelease accordingly
            if (req.Result == QualityInspectionResult.FailedReworkRequired)
            {
                job.ProductionStage = JobProductionStage.ReworkRequired;
                if (!string.IsNullOrWhiteSpace(req.DefectsSummary))
                {
                    context.ReworkRecords.Add(new ReworkRecord
                    {
                        TenantId = job.TenantId,
                        JobCardId = job.Id,
                        QualityInspectionId = inspection.Id,
                        Description = req.DefectsSummary.Trim(),
                        RootCause = "Failed Quality Inspection",
                        AssignedTechnicianId = job.AssignedTechnicianId,
                        IsResolved = false,
                        CreatedAt = nowUtc,
                        CreatedBy = userId
                    });
                }
            }
            else if (inspection.SupervisorSignOffAt.HasValue)
            {
                await ApplyQualityApprovalToReleaseAsync(context, job, inspectorName, nowUtc, userId);
            }

            await context.SaveChangesAsync();
            return MapInspectionDto(inspection);
        }

        public async Task<QualityInspectionDto> SignOffQualityInspectionAsync(int inspectionId, string userId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);

            var insp = await context.QualityInspections
                .Include(q => q.JobCard)
                .FirstOrDefaultAsync(q => q.Id == inspectionId);
            if (insp == null || insp.JobCard == null || !IsTenantAuthorized(insp.TenantId, tenantId))
                throw new KeyNotFoundException($"Quality inspection #{inspectionId} not found.");

            if (insp.Result == QualityInspectionResult.FailedReworkRequired)
                throw new ConflictDomainException("Cannot approve/sign off a failed inspection. Resolve rework and log a passing re-inspection.");

            var unresolvedRework = await context.ReworkRecords.CountAsync(r => r.JobCardId == insp.JobCardId && !r.IsResolved);
            if (unresolvedRework > 0)
                throw new ConflictDomainException($"Cannot sign off quality approval while {unresolvedRework} rework item(s) remain unresolved.");

            var signerName = await ResolveUserDisplayNameAsync(context, userId);
            var nowUtc = DateTime.UtcNow;

            insp.SupervisorSignOffBy = signerName;
            insp.SupervisorSignOffAt = nowUtc;
            insp.UpdatedAt = nowUtc;
            insp.UpdatedBy = userId;

            await ApplyQualityApprovalToReleaseAsync(context, insp.JobCard, signerName, nowUtc, userId);
            await context.SaveChangesAsync();

            return MapInspectionDto(insp);
        }

        private async Task ApplyQualityApprovalToReleaseAsync(ApplicationDbContext context, JobCard job, string signerName, DateTime nowUtc, string userId)
        {
            var release = await context.EquipmentReleases.FirstOrDefaultAsync(r => r.JobCardId == job.Id);
            if (release == null)
            {
                await EnsureReleaseDraftOnWorkCompletedAsync(context, job, userId);
                await context.SaveChangesAsync();
                release = await context.EquipmentReleases.FirstAsync(r => r.JobCardId == job.Id);
            }

            release.QualityApprovedAt = nowUtc;
            release.QualityApprovedBy = signerName;
            release.UpdatedAt = nowUtc;
            release.UpdatedBy = userId;

            bool commReady = release.CommercialClearanceStatus is CommercialClearanceStatus.NotRequired
                or CommercialClearanceStatus.Cleared or CommercialClearanceStatus.Waived;
            job.ProductionStage = commReady ? JobProductionStage.ReadyForRelease : JobProductionStage.QualityApproved;
        }

        public async Task<ReworkRecordDto> CreateReworkRecordAsync(int jobCardId, CreateReworkRequest req, string userId)
        {
            if (string.IsNullOrWhiteSpace(req.Description))
                throw new ArgumentException("Rework description is required.");

            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);
            var job = await GetOwnedJobOrThrowAsync(context, jobCardId, tenantId);

            if (!string.IsNullOrWhiteSpace(req.AssignedTechnicianId))
            {
                var tech = await context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == req.AssignedTechnicianId);
                if (tech == null || !IsTenantAuthorized(tech.TenantId, tenantId))
                    throw new ArgumentException("Assigned technician does not belong to this tenant.");
            }

            var rec = new ReworkRecord
            {
                TenantId = job.TenantId,
                JobCardId = job.Id,
                QualityInspectionId = req.QualityInspectionId,
                Description = req.Description.Trim(),
                RootCause = req.RootCause?.Trim(),
                AssignedTechnicianId = string.IsNullOrWhiteSpace(req.AssignedTechnicianId) ? null : req.AssignedTechnicianId,
                AdditionalHours = Math.Max(0m, req.AdditionalHours),
                AdditionalCost = Math.Max(0m, req.AdditionalCost),
                IsResolved = false,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId
            };
            context.ReworkRecords.Add(rec);
            job.ProductionStage = JobProductionStage.ReworkRequired;
            await context.SaveChangesAsync();

            var loaded = await context.ReworkRecords.Include(r => r.AssignedTechnician).AsNoTracking().FirstAsync(r => r.Id == rec.Id);
            return MapReworkDto(loaded);
        }

        public async Task<ReworkRecordDto> ResolveReworkRecordAsync(int reworkId, ResolveReworkRequest req, string userId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);

            var rec = await context.ReworkRecords
                .Include(r => r.JobCard)
                .Include(r => r.AssignedTechnician)
                .FirstOrDefaultAsync(r => r.Id == reworkId);
            if (rec == null || rec.JobCard == null || !IsTenantAuthorized(rec.TenantId, tenantId))
                throw new KeyNotFoundException($"Rework record #{reworkId} not found.");

            var resolverName = await ResolveUserDisplayNameAsync(context, userId);
            var nowUtc = DateTime.UtcNow;

            if (req.AdditionalHours.HasValue) rec.AdditionalHours = Math.Max(0m, req.AdditionalHours.Value);
            if (req.AdditionalCost.HasValue) rec.AdditionalCost = Math.Max(0m, req.AdditionalCost.Value);
            rec.IsResolved = true;
            rec.ResolvedAt = nowUtc;
            rec.ResolvedBy = resolverName;
            rec.UpdatedAt = nowUtc;
            rec.UpdatedBy = userId;

            // If no more unresolved rework remains, move job back to AwaitingQualityInspection
            var remaining = await context.ReworkRecords.CountAsync(r => r.JobCardId == rec.JobCardId && r.Id != rec.Id && !r.IsResolved);
            if (remaining == 0 && rec.JobCard.ProductionStage == JobProductionStage.ReworkRequired)
            {
                rec.JobCard.ProductionStage = JobProductionStage.AwaitingQualityInspection;
            }

            await context.SaveChangesAsync();
            return MapReworkDto(rec);
        }

        public async Task<EquipmentReleaseDto> ClearCommercialReleaseAsync(int jobCardId, ClearCommercialReleaseRequest req, string userId)
        {
            if (req.Status is not (CommercialClearanceStatus.Cleared or CommercialClearanceStatus.Waived))
                throw new ArgumentException("Commercial clearance status must be Cleared or Waived.");

            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);
            var job = await GetOwnedJobOrThrowAsync(context, jobCardId, tenantId);

            var release = await context.EquipmentReleases.FirstOrDefaultAsync(r => r.JobCardId == job.Id);
            if (release == null)
            {
                await EnsureReleaseDraftOnWorkCompletedAsync(context, job, userId);
                await context.SaveChangesAsync();
                release = await context.EquipmentReleases.FirstAsync(r => r.JobCardId == job.Id);
            }

            var clearer = await ResolveUserDisplayNameAsync(context, userId);
            var nowUtc = DateTime.UtcNow;

            release.CommercialClearanceStatus = req.Status;
            release.CommercialClearedAt = nowUtc;
            release.CommercialClearedBy = clearer;
            if (!string.IsNullOrWhiteSpace(req.Notes))
                release.ReleaseNotes = string.IsNullOrWhiteSpace(release.ReleaseNotes)
                    ? $"[Commercial {req.Status}] {req.Notes.Trim()}"
                    : $"{release.ReleaseNotes}\n[Commercial {req.Status}] {req.Notes.Trim()}";
            release.UpdatedAt = nowUtc;
            release.UpdatedBy = userId;

            job.CommercialClearance = req.Status;
            if (release.QualityApprovedAt.HasValue && job.ProductionStage != JobProductionStage.Released)
                job.ProductionStage = JobProductionStage.ReadyForRelease;

            context.SystemAuditLogs.Add(new SystemAuditLog
            {
                TenantId = job.TenantId,
                Module = "EquipmentRelease",
                Action = $"CommercialClearance_Job{job.Id}",
                ChangedBy = userId,
                OldValue = "Pending",
                NewValue = $"{req.Status} by {clearer}",
                Timestamp = nowUtc
            });

            await context.SaveChangesAsync();
            var overview = await GetJobExecutionOverviewAsync(jobCardId);
            return overview!.Release;
        }

        public async Task<EquipmentReleaseDto> ReleaseEquipmentAsync(int jobCardId, ReleaseEquipmentRequest req, string userId)
        {
            if (string.IsNullOrWhiteSpace(req.ReceivedByCustomerName))
                throw new ArgumentException("Recipient / customer representative name is required to issue a Gate Pass.");

            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);
            var job = await context.JobCards
                .Include(j => j.EquipmentRelease)
                .Include(j => j.ReworkRecords)
                .FirstOrDefaultAsync(j => j.Id == jobCardId);

            if (job == null || !IsTenantAuthorized(job.TenantId, tenantId))
                throw new KeyNotFoundException($"Job Card #{jobCardId} not found.");

            // Enforce strict 4-stage separation!
            if (job.Status != JobStatus.Completed)
                throw new ConflictDomainException("Stage 1 incomplete: Work must be marked Completed before equipment can be released.");

            var release = job.EquipmentRelease;
            if (release == null || !release.QualityApprovedAt.HasValue)
                throw new ConflictDomainException("Stage 2 incomplete: Quality Control inspection and supervisor sign-off are required before release.");

            var openRework = job.ReworkRecords.Count(r => !r.IsResolved);
            if (openRework > 0)
                throw new ConflictDomainException($"Stage 2 blocked: {openRework} unresolved rework item(s) must be closed before release.");

            if (release.CommercialClearanceStatus == CommercialClearanceStatus.Pending)
                throw new ConflictDomainException("Stage 3 incomplete: Commercial / Finance clearance is required before releasing customer equipment.");

            if (release.ReleasedAt.HasValue)
                throw new ConflictDomainException($"Equipment was already released under Gate Pass {release.GatePassNumber}.");

            var releaser = await ResolveUserDisplayNameAsync(context, userId);
            var nowUtc = DateTime.UtcNow;

            release.ReleasedAt = nowUtc;
            release.ReleasedBy = releaser;
            release.ReceivedByCustomerName = req.ReceivedByCustomerName.Trim();
            release.CustomerIdNumber = req.CustomerIdNumber?.Trim();
            release.ReleaseMeterReading = req.ReleaseMeterReading;
            if (!string.IsNullOrWhiteSpace(req.ReleaseNotes))
                release.ReleaseNotes = string.IsNullOrWhiteSpace(release.ReleaseNotes)
                    ? req.ReleaseNotes.Trim()
                    : $"{release.ReleaseNotes}\n{req.ReleaseNotes.Trim()}";
            release.UpdatedAt = nowUtc;
            release.UpdatedBy = userId;

            job.ProductionStage = JobProductionStage.Released;
            job.UpdatedAt = nowUtc;
            job.UpdatedBy = userId;

            // Return equipment operational status to Operational on release
            var equip = await context.Equipment.FirstOrDefaultAsync(e => e.Id == job.EquipmentId);
            if (equip != null && equip.Status != EquipmentStatus.Decommissioned)
            {
                equip.Status = EquipmentStatus.Operational;
                equip.UpdatedAt = nowUtc;
                equip.UpdatedBy = userId;
            }

            context.SystemAuditLogs.Add(new SystemAuditLog
            {
                TenantId = job.TenantId,
                Module = "EquipmentRelease",
                Action = $"GatePassIssued_Job{job.Id}",
                ChangedBy = userId,
                OldValue = "ReadyForRelease",
                NewValue = $"GatePass={release.GatePassNumber}, ReceivedBy={release.ReceivedByCustomerName}",
                Timestamp = nowUtc
            });

            await context.SaveChangesAsync();
            var overview = await GetJobExecutionOverviewAsync(jobCardId);
            return overview!.Release;
        }

        private static QualityInspectionDto MapInspectionDto(QualityInspection q)
        {
            List<QcChecklistItemDto> items = new();
            if (!string.IsNullOrWhiteSpace(q.ChecklistJson))
            {
                try { items = JsonSerializer.Deserialize<List<QcChecklistItemDto>>(q.ChecklistJson, JsonOpts) ?? new(); }
                catch { }
            }
            return new QualityInspectionDto
            {
                Id = q.Id,
                JobCardId = q.JobCardId,
                InspectorUserId = q.InspectorUserId,
                InspectorName = q.InspectorName,
                InspectionDate = q.InspectionDate,
                ChecklistItems = items,
                Result = q.Result,
                DefectsSummary = q.DefectsSummary,
                TestResultsNotes = q.TestResultsNotes,
                SupervisorSignOffBy = q.SupervisorSignOffBy,
                SupervisorSignOffAt = q.SupervisorSignOffAt
            };
        }

        private static ReworkRecordDto MapReworkDto(ReworkRecord r) => new()
        {
            Id = r.Id,
            JobCardId = r.JobCardId,
            QualityInspectionId = r.QualityInspectionId,
            Description = r.Description,
            RootCause = r.RootCause,
            AssignedTechnicianId = r.AssignedTechnicianId,
            AssignedTechnicianName = r.AssignedTechnician != null ? $"{r.AssignedTechnician.FirstName} {r.AssignedTechnician.LastName}".Trim() : null,
            AdditionalHours = r.AdditionalHours,
            AdditionalCost = r.AdditionalCost,
            IsResolved = r.IsResolved,
            ResolvedAt = r.ResolvedAt,
            ResolvedBy = r.ResolvedBy,
            CreatedAt = r.CreatedAt
        };

        private static EquipmentReleaseDto BuildReleaseDto(JobCard job)
        {
            var rel = job.EquipmentRelease;
            int unresolvedRework = job.ReworkRecords.Count(r => !r.IsResolved);
            bool s1 = job.Status == JobStatus.Completed;
            bool s2 = rel?.QualityApprovedAt != null && unresolvedRework == 0;
            var commStatus = rel?.CommercialClearanceStatus ?? (job.CustomerId.HasValue ? CommercialClearanceStatus.Pending : CommercialClearanceStatus.NotRequired);
            bool s3 = commStatus is CommercialClearanceStatus.NotRequired or CommercialClearanceStatus.Cleared or CommercialClearanceStatus.Waived;
            bool s4 = rel?.ReleasedAt != null;

            string? block = null;
            if (!s1) block = "Complete all job tasks and mark work completed first.";
            else if (unresolvedRework > 0) block = $"Resolve {unresolvedRework} open rework record(s) and pass quality sign-off.";
            else if (!s2) block = "Quality inspection & supervisor sign-off required.";
            else if (!s3) block = "Commercial / Finance clearance required before releasing customer equipment.";

            return new EquipmentReleaseDto
            {
                Id = rel?.Id,
                JobCardId = job.Id,
                EquipmentId = job.EquipmentId ?? 0,
                GatePassNumber = rel?.GatePassNumber,
                Stage1WorkCompleted = s1,
                WorkCompletedAt = rel?.WorkCompletedAt ?? job.ActualEndDate,
                Stage2QualityApproved = s2,
                QualityApprovedAt = rel?.QualityApprovedAt,
                QualityApprovedBy = rel?.QualityApprovedBy,
                UnresolvedReworkCount = unresolvedRework,
                Stage3CommercialCleared = s3,
                CommercialClearanceStatus = commStatus,
                CommercialClearedAt = rel?.CommercialClearedAt,
                CommercialClearedBy = rel?.CommercialClearedBy,
                Stage4EquipmentReleased = s4,
                ReleasedAt = rel?.ReleasedAt,
                ReleasedBy = rel?.ReleasedBy,
                ReceivedByCustomerName = rel?.ReceivedByCustomerName,
                CustomerIdNumber = rel?.CustomerIdNumber,
                ReleaseMeterReading = rel?.ReleaseMeterReading,
                ReleaseNotes = rel?.ReleaseNotes,
                CanReleaseNow = s1 && s2 && s3 && !s4,
                ReleaseBlockingReason = s4 ? null : block
            };
        }
    }
}
