using System.ComponentModel.DataAnnotations;

namespace AnchorPro.Data.Entities
{
    public class ScheduleRevision : BaseEntity
    {
        public int JobCardId { get; set; }
        public JobCard? JobCard { get; set; }

        public DateTime? PreviousStart { get; set; }
        public DateTime? PreviousEnd { get; set; }
        public DateTime? NewStart { get; set; }
        public DateTime? NewEnd { get; set; }

        public int? PreviousBayId { get; set; }
        public int? NewBayId { get; set; }

        [MaxLength(85)]
        public string? PreviousTechnicianId { get; set; }

        [MaxLength(85)]
        public string? NewTechnicianId { get; set; }

        [MaxLength(500)]
        public string? Reason { get; set; }

        [MaxLength(120)]
        public string? RevisedBy { get; set; }

        public DateTime RevisedAt { get; set; } = DateTime.UtcNow;
    }
}
