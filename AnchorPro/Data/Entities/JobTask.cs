using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using AnchorPro.Data.Enums;

namespace AnchorPro.Data.Entities
{
    public class JobTask : BaseEntity
    {
        [Required]
        [MaxLength(200)]
        public string Name { get; set; } = string.Empty; // e.g. "Inspect Hydraulics"

        public string? Instructions { get; set; }

        public int Sequence { get; set; }

        public int JobCardId { get; set; }
        public JobCard? JobCard { get; set; }

        // Phase 2 WBS & Phase 4 Planning Foundations
        [MaxLength(85)]
        public string? AssignedTechnicianId { get; set; }
        public ApplicationUser? AssignedTechnician { get; set; }

        [MaxLength(80)]
        public string? RequiredSkill { get; set; }

        public JobTaskStatus TaskStatus { get; set; } = JobTaskStatus.Pending;

        public int? DependsOnTaskId { get; set; }
        public JobTask? DependsOnTask { get; set; }

        public DateTime? PlannedStartDate { get; set; }
        public DateTime? PlannedEndDate { get; set; }
        public DateTime? ActualStartDate { get; set; }

        // Time Tracking (Stored in Minutes)
        public int EstimatedDurationMinutes { get; set; }
        public int ActualDurationMinutes { get; set; }

        public bool IsCompleted { get; set; }
        public DateTime? CompletedAt { get; set; }

        [MaxLength(1000)]
        public string? CompletionNotes { get; set; }

        [MaxLength(500)]
        public string? DelayReason { get; set; }

        public string? PhotoPath { get; set; }

        // Navigation
        public ICollection<DowntimeEntry> DowntimeEntries { get; set; } = new List<DowntimeEntry>();
    }
}
