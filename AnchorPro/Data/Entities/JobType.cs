using System.ComponentModel.DataAnnotations;
using AnchorPro.Data.Enums;

namespace AnchorPro.Data.Entities
{
    public class JobType : BaseEntity
    {
        [Required]
        [MaxLength(50)]
        public string Name { get; set; } = string.Empty; // e.g. "Preventative Maintenance", "Breakdown"

        [MaxLength(200)]
        public string? Description { get; set; }

        /// <summary>Structured classification replacing fragile string matching for breakdowns & PM defaults.</summary>
        public JobTypeCategory Category { get; set; } = JobTypeCategory.General;
    }
}
