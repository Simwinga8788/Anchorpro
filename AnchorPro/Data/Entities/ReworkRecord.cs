using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AnchorPro.Data.Entities
{
    /// <summary>
    /// Tracks defects and rework required after a failed quality inspection.
    /// </summary>
    public class ReworkRecord : BaseEntity
    {
        public int JobCardId { get; set; }
        public JobCard? JobCard { get; set; }

        public int? QualityInspectionId { get; set; }
        public QualityInspection? QualityInspection { get; set; }

        [Required]
        [MaxLength(1000)]
        public string Description { get; set; } = string.Empty;

        [MaxLength(500)]
        public string? RootCause { get; set; }

        [MaxLength(85)]
        public string? AssignedTechnicianId { get; set; }
        public ApplicationUser? AssignedTechnician { get; set; }

        [Column(TypeName = "decimal(8,2)")]
        public decimal AdditionalHours { get; set; } = 0m;

        [Column(TypeName = "decimal(18,2)")]
        public decimal AdditionalCost { get; set; } = 0m;

        public bool IsResolved { get; set; } = false;
        public DateTime? ResolvedAt { get; set; }

        [MaxLength(120)]
        public string? ResolvedBy { get; set; }
    }
}
