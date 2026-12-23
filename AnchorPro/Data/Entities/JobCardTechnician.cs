using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AnchorPro.Data.Entities
{
    /// <summary>
    /// Supports assigning multiple technicians to a single Job Card with roles and allocated hours.
    /// </summary>
    public class JobCardTechnician : BaseEntity
    {
        public int JobCardId { get; set; }
        public JobCard? JobCard { get; set; }

        [Required]
        [MaxLength(85)]
        public string TechnicianId { get; set; } = string.Empty;
        public ApplicationUser? Technician { get; set; }

        [MaxLength(40)]
        public string RoleOnJob { get; set; } = "Technician"; // Lead | Technician | Specialist | Apprentice

        [Column(TypeName = "decimal(8,2)")]
        public decimal AllocatedHours { get; set; } = 0m;

        public DateTime AssignedAt { get; set; } = DateTime.UtcNow;
    }
}
