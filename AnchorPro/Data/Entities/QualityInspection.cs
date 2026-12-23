using System.ComponentModel.DataAnnotations;
using AnchorPro.Data.Enums;

namespace AnchorPro.Data.Entities
{
    /// <summary>
    /// Structured quality control inspection, testing, commissioning & supervisor sign-off record.
    /// </summary>
    public class QualityInspection : BaseEntity
    {
        public int JobCardId { get; set; }
        public JobCard? JobCard { get; set; }

        [Required]
        [MaxLength(85)]
        public string InspectorUserId { get; set; } = string.Empty;

        [Required]
        [MaxLength(120)]
        public string InspectorName { get; set; } = string.Empty;

        public DateTime InspectionDate { get; set; } = DateTime.UtcNow;

        /// <summary>JSON array: [{ "item": "...", "passed": true, "notes": "..." }]</summary>
        public string? ChecklistJson { get; set; }

        public QualityInspectionResult Result { get; set; } = QualityInspectionResult.Pending;

        [MaxLength(1500)]
        public string? DefectsSummary { get; set; }

        [MaxLength(1500)]
        public string? TestResultsNotes { get; set; }

        [MaxLength(120)]
        public string? SupervisorSignOffBy { get; set; }

        public DateTime? SupervisorSignOffAt { get; set; }
    }
}
