using AnchorPro.Data;
using AnchorPro.Data.Entities;
using AnchorPro.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace AnchorPro.Services
{
    public class JobTaskService : IJobTaskService
    {
        private readonly IDbContextFactory<ApplicationDbContext> _factory;

        public JobTaskService(IDbContextFactory<ApplicationDbContext> factory)
        {
            _factory = factory;
        }

        public async Task<List<JobTask>> GetTasksForJobCardAsync(int jobCardId)
        {
            using var context = _factory.CreateDbContext();
            return await context.JobTasks
                .Where(t => t.JobCardId == jobCardId)
                .OrderBy(t => t.Id) // Often task order matters, Id or created date is a proxy
                .AsNoTracking()
                .ToListAsync();
        }

        public async Task<JobTask?> GetTaskByIdAsync(int id)
        {
            using var context = _factory.CreateDbContext();
            return await context.JobTasks.FindAsync(id);
        }

        public async Task CreateTaskAsync(JobTask jobTask, string userId)
        {
            using var context = _factory.CreateDbContext();
            
            // Inherit TenantId from JobCard
            var job = await context.JobCards.FindAsync(jobTask.JobCardId);
            jobTask.TenantId = job?.TenantId;

            jobTask.CreatedAt = DateTime.UtcNow;
            jobTask.CreatedBy = userId;
            context.JobTasks.Add(jobTask);
            await context.SaveChangesAsync();
        }

        public async Task UpdateTaskAsync(JobTask jobTask, string userId)
        {
            using var context = _factory.CreateDbContext();
            var existing = await context.JobTasks.FindAsync(jobTask.Id);
            if (existing != null)
            {
                existing.Name = jobTask.Name;
                existing.Instructions = jobTask.Instructions;
                existing.EstimatedDurationMinutes = jobTask.EstimatedDurationMinutes;
                existing.ActualDurationMinutes = jobTask.ActualDurationMinutes;

                // Sync status
                existing.IsCompleted = jobTask.IsCompleted;
                if (jobTask.IsCompleted && existing.CompletedAt == null)
                {
                    existing.CompletedAt = DateTime.UtcNow;
                }
                else if (!jobTask.IsCompleted)
                {
                    existing.CompletedAt = null;
                }

                existing.UpdatedAt = DateTime.UtcNow;
                existing.UpdatedBy = userId;

                await context.SaveChangesAsync();
            }
        }

        public async Task CompleteTaskAsync(int taskId, string userId, bool isCompleted = true)
        {
            using var context = _factory.CreateDbContext();
            var task = await context.JobTasks.FindAsync(taskId);
            if (task != null)
            {
                if (isCompleted && task.DependsOnTaskId.HasValue)
                {
                    var pred = await context.JobTasks.AsNoTracking().FirstOrDefaultAsync(t => t.Id == task.DependsOnTaskId.Value);
                    if (pred != null && !pred.IsCompleted)
                        throw new AnchorPro.Data.Models.ConflictDomainException(
                            $"Task '{task.Name}' depends on '{pred.Name}', which must be completed first.");
                }
                task.IsCompleted = isCompleted;
                task.TaskStatus = isCompleted ? AnchorPro.Data.Enums.JobTaskStatus.Completed : AnchorPro.Data.Enums.JobTaskStatus.Pending;
                task.CompletedAt = isCompleted ? DateTime.UtcNow : null;
                task.UpdatedAt = DateTime.UtcNow;
                task.UpdatedBy = userId;
                await context.SaveChangesAsync();
            }
        }

        public async Task DeleteTaskAsync(int id)
        {
            using var context = _factory.CreateDbContext();
            var task = await context.JobTasks.FindAsync(id);
            if (task != null)
            {
                context.JobTasks.Remove(task);
                await context.SaveChangesAsync();
            }
        }

        public async Task<List<JobTask>> GetAllTasksAsync()
        {
            using var context = _factory.CreateDbContext();
            return await context.JobTasks
                .OrderByDescending(t => t.CreatedAt)
                .AsNoTracking()
                .ToListAsync();
        }

        public async Task UpdateTaskPhotoAsync(int taskId, string? photoPath, string userId)
        {
            using var context = _factory.CreateDbContext();
            var task = await context.JobTasks.FindAsync(taskId);
            if (task != null)
            {
                task.PhotoPath = photoPath;
                task.UpdatedAt = DateTime.UtcNow;
                task.UpdatedBy = userId;
                await context.SaveChangesAsync();
            }
        }

        public async Task<List<LabourTimeEntryDto>> GetLabourTimeLogsAsync(int days = 30)
        {
            using var context = _factory.CreateDbContext();
            var cutoff = DateTime.UtcNow.AddDays(-Math.Clamp(days, 1, 3650));

            var tasks = await context.JobTasks
                .AsNoTracking()
                .Include(t => t.AssignedTechnician)
                .Include(t => t.DowntimeEntries)
                .Include(t => t.JobCard)
                    .ThenInclude(j => j!.Equipment)
                .Include(t => t.JobCard)
                    .ThenInclude(j => j!.AssignedTechnician)
                .Where(t => t.JobCard != null &&
                            (t.CreatedAt >= cutoff ||
                             (t.ActualStartDate.HasValue && t.ActualStartDate.Value >= cutoff) ||
                             (t.CompletedAt.HasValue && t.CompletedAt.Value >= cutoff) ||
                             !t.IsCompleted))
                .OrderByDescending(t => t.ActualStartDate ?? t.UpdatedAt ?? t.CreatedAt)
                .ToListAsync();

            var result = new List<LabourTimeEntryDto>(tasks.Count);
            foreach (var t in tasks)
            {
                var job = t.JobCard!;
                var tech = t.AssignedTechnician ?? job.AssignedTechnician;
                var techName = tech != null
                    ? $"{tech.FirstName ?? ""} {tech.LastName ?? ""}".Trim()
                    : "Unassigned";
                if (string.IsNullOrWhiteSpace(techName))
                    techName = tech?.UserName ?? "Unassigned";

                var pauses = t.DowntimeEntries?.OrderByDescending(d => d.StartTime).ToList() ?? new List<DowntimeEntry>();
                var activePause = pauses.FirstOrDefault(d => !d.EndTime.HasValue);
                var lastResolvedPause = pauses.FirstOrDefault(d => d.EndTime.HasValue);

                result.Add(new LabourTimeEntryDto
                {
                    TaskId = t.Id,
                    JobCardId = job.Id,
                    JobNumber = job.JobNumber ?? $"#{job.Id}",
                    JobDescription = job.Description,
                    JobStatus = job.Status.ToString(),
                    EquipmentId = job.EquipmentId ?? 0,
                    EquipmentName = job.Equipment?.Name ?? "Project Work Package",
                    FleetNumber = job.Equipment?.FleetNumber,
                    TaskName = t.Name,
                    TaskStatus = t.IsCompleted ? "Completed" : t.TaskStatus.ToString(),
                    IsCompleted = t.IsCompleted,
                    TechnicianId = tech?.Id,
                    TechnicianName = techName,
                    StartTime = t.ActualStartDate ?? job.ActualStartDate,
                    EndTime = t.CompletedAt ?? (t.IsCompleted ? job.ActualEndDate : null),
                    PlannedStartDate = t.PlannedStartDate ?? job.ScheduledStartDate,
                    EstimatedDurationMinutes = t.EstimatedDurationMinutes,
                    LoggedDurationMinutes = t.ActualDurationMinutes,
                    PauseCount = pauses.Count,
                    PausedMinutes = pauses.Sum(d => d.DurationMinutes),
                    IsCurrentlyPaused = activePause != null,
                    LastPausedAt = pauses.FirstOrDefault()?.StartTime,
                    LastResumedAt = lastResolvedPause?.EndTime,
                    DelayReason = t.DelayReason
                });
            }

            return result;
        }
    }
}
