using AnchorPro.Data.Entities;

namespace AnchorPro.Services.Interfaces
{
    public class LabourTimeEntryDto
    {
        public int TaskId { get; set; }
        public int JobCardId { get; set; }
        public string JobNumber { get; set; } = string.Empty;
        public string JobDescription { get; set; } = string.Empty;
        public string JobStatus { get; set; } = string.Empty;
        public int EquipmentId { get; set; }
        public string EquipmentName { get; set; } = string.Empty;
        public string? FleetNumber { get; set; }
        public string TaskName { get; set; } = string.Empty;
        public string TaskStatus { get; set; } = string.Empty;
        public bool IsCompleted { get; set; }
        public string? TechnicianId { get; set; }
        public string TechnicianName { get; set; } = "Unassigned";
        public DateTime? StartTime { get; set; }
        public DateTime? EndTime { get; set; }
        public DateTime? PlannedStartDate { get; set; }
        public int EstimatedDurationMinutes { get; set; }
        public int LoggedDurationMinutes { get; set; }
        public int PauseCount { get; set; }
        public int PausedMinutes { get; set; }
        public bool IsCurrentlyPaused { get; set; }
        public DateTime? LastPausedAt { get; set; }
        public DateTime? LastResumedAt { get; set; }
        public string? DelayReason { get; set; }
    }

    public interface IJobTaskService
    {
        Task<List<JobTask>> GetTasksForJobCardAsync(int jobCardId);
        Task<JobTask?> GetTaskByIdAsync(int id);
        Task CreateTaskAsync(JobTask jobTask, string userId);
        Task UpdateTaskAsync(JobTask jobTask, string userId);
        Task DeleteTaskAsync(int id);
        Task CompleteTaskAsync(int taskId, string userId, bool isCompleted = true);
        Task<List<JobTask>> GetAllTasksAsync();
        Task UpdateTaskPhotoAsync(int taskId, string? photoPath, string userId);
        Task<List<LabourTimeEntryDto>> GetLabourTimeLogsAsync(int days = 30);
    }
}
