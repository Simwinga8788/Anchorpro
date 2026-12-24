using AnchorPro.Data;
using AnchorPro.Data.Entities;
using AnchorPro.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace AnchorPro.Services
{
    public class DowntimeService : IDowntimeService
    {
        private readonly IDbContextFactory<ApplicationDbContext> _factory;
        private readonly IAlertService _alertService;

        public DowntimeService(IDbContextFactory<ApplicationDbContext> factory, IAlertService alertService)
        {
            _factory = factory;
            _alertService = alertService;
        }

        public async Task<List<DowntimeEntry>> GetDowntimeForTaskAsync(int taskId)
        {
            using var context = _factory.CreateDbContext();
            return await context.DowntimeEntries
                .Where(d => d.JobTaskId == taskId)
                .Include(d => d.DowntimeCategory)
                .AsNoTracking()
                .ToListAsync();
        }

        public async Task<DowntimeEntry?> GetActiveDowntimeAsync(string userId)
        {
            using var context = _factory.CreateDbContext();
            return await context.DowntimeEntries
                .Where(d => d.CreatedBy == userId && d.EndTime == null)
                .OrderByDescending(d => d.StartTime)
                .FirstOrDefaultAsync();
        }

        public async Task CreateDowntimeEntryAsync(DowntimeEntry entry, string userId)
        {
            using var context = _factory.CreateDbContext();
            var task = await context.JobTasks
                .Include(t => t.JobCard)
                .FirstOrDefaultAsync(t => t.Id == entry.JobTaskId);

            entry.StartTime = entry.StartTime == default
                ? DateTime.UtcNow
                : DateTime.SpecifyKind(entry.StartTime.ToUniversalTime(), DateTimeKind.Utc);
            if (entry.EndTime.HasValue)
            {
                entry.EndTime = DateTime.SpecifyKind(entry.EndTime.Value.ToUniversalTime(), DateTimeKind.Utc);
                if (entry.DurationMinutes <= 0 && entry.EndTime.Value >= entry.StartTime)
                    entry.DurationMinutes = (int)Math.Round((entry.EndTime.Value - entry.StartTime).TotalMinutes);
            }
            if (!entry.EquipmentId.HasValue && task?.JobCard != null)
            {
                entry.EquipmentId = task.JobCard.EquipmentId;
            }
            if (entry.TenantId == null && task?.JobCard?.TenantId != null)
            {
                entry.TenantId = task.JobCard.TenantId;
            }

            entry.CreatedAt = DateTime.UtcNow;
            entry.CreatedBy = userId;
            context.DowntimeEntries.Add(entry);
            await context.SaveChangesAsync();

            // Trigger Alert for Delay
            if (task != null && task.JobCard != null)
            {
                var category = await context.DowntimeCategories.FindAsync(entry.DowntimeCategoryId);
                var reason = category?.Name ?? "General Delay";
                var fullNotes = string.IsNullOrEmpty(entry.Notes) ? reason : $"{reason} - {entry.Notes}";
                await _alertService.NotifyTechnicianDelayAsync(task.JobCard.JobNumber ?? $"#{task.JobCardId}", userId, fullNotes);
            }
        }

        public async Task UpdateDowntimeEntryAsync(DowntimeEntry entry, string userId)
        {
            using var context = _factory.CreateDbContext();
            var existing = await context.DowntimeEntries.FindAsync(entry.Id);
            if (existing != null)
            {
                existing.DowntimeCategoryId = entry.DowntimeCategoryId;
                existing.ResponsibilityArea = entry.ResponsibilityArea;
                existing.StartTime = DateTime.SpecifyKind(entry.StartTime.ToUniversalTime(), DateTimeKind.Utc);
                existing.EndTime = entry.EndTime.HasValue
                    ? DateTime.SpecifyKind(entry.EndTime.Value.ToUniversalTime(), DateTimeKind.Utc)
                    : null;
                existing.DurationMinutes = existing.EndTime.HasValue && entry.DurationMinutes <= 0
                    ? Math.Max(0, (int)Math.Round((existing.EndTime.Value - existing.StartTime).TotalMinutes))
                    : entry.DurationMinutes;
                existing.Notes = entry.Notes;

                existing.UpdatedAt = DateTime.UtcNow;
                existing.UpdatedBy = userId;

                await context.SaveChangesAsync();
            }
        }

        public async Task DeleteDowntimeEntryAsync(int id)
        {
            using var context = _factory.CreateDbContext();
            var item = await context.DowntimeEntries.FindAsync(id);
            if (item != null)
            {
                context.DowntimeEntries.Remove(item);
                await context.SaveChangesAsync();
            }
        }

        public async Task<List<DowntimeEntry>> GetAllDowntimeAsync()
        {
            using var context = _factory.CreateDbContext();
            return await context.DowntimeEntries
                .Include(d => d.DowntimeCategory)
                .Include(d => d.Equipment)
                .Include(d => d.JobTask)
                    .ThenInclude(t => t!.JobCard)
                        .ThenInclude(j => j!.Equipment)
                .Include(d => d.JobTask)
                    .ThenInclude(t => t!.JobCard)
                        .ThenInclude(j => j!.JobType)
                .OrderByDescending(d => d.StartTime)
                .AsNoTracking()
                .ToListAsync();
        }
    }
}
