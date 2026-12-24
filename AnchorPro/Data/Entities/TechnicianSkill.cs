using System.ComponentModel.DataAnnotations;

namespace AnchorPro.Data.Entities
{
    public class TechnicianSkill : BaseEntity
    {
        [Required]
        [MaxLength(85)]
        public string TechnicianId { get; set; } = string.Empty;
        public ApplicationUser? Technician { get; set; }

        [Required]
        [MaxLength(120)]
        public string SkillName { get; set; } = string.Empty;

        /// <summary>1=Apprentice, 2=Qualified, 3=Senior, 4=LeadSpecialist</summary>
        public int ProficiencyLevel { get; set; } = 2;

        [MaxLength(80)]
        public string? CertificationNumber { get; set; }

        public DateTime? CertificationExpiryDate { get; set; }

        public bool IsActive { get; set; } = true;
    }
}
