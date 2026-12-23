using System.ComponentModel.DataAnnotations;

namespace AnchorPro.Data.Entities
{
    /// <summary>
    /// Workshop bay or specialized workstation (shared foundation for Phase 2 execution & Phase 4 Planning Board).
    /// </summary>
    public class WorkshopBay : BaseEntity
    {
        [Required]
        [MaxLength(30)]
        public string Code { get; set; } = string.Empty; // e.g. BAY-01, HYD-01

        [Required]
        [MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        [MaxLength(60)]
        public string BayType { get; set; } = "General Mechanical";

        public int CapacityUnits { get; set; } = 1;

        [MaxLength(500)]
        public string? EquipmentCapabilityNotes { get; set; }

        public bool IsActive { get; set; } = true;
    }
}
