using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using AnchorPro.Data.Enums;

namespace AnchorPro.Data.Entities
{
    /// <summary>
    /// Immutable maintenance, inspection, overhaul, and physical-unit replacement history record.
    /// </summary>
    public class ComponentHistoryRecord : BaseEntity
    {
        public int EquipmentComponentId { get; set; }
        public EquipmentComponent? EquipmentComponent { get; set; }

        public int EquipmentId { get; set; }
        public Equipment? Equipment { get; set; }

        public int? ComponentUnitId { get; set; }
        public ComponentUnit? ComponentUnit { get; set; }

        public int? ReplacedByComponentUnitId { get; set; }
        public ComponentUnit? ReplacedByComponentUnit { get; set; }

        public ComponentEventType EventType { get; set; } = ComponentEventType.Inspected;

        public DateTime EventDate { get; set; } = DateTime.UtcNow;

        [Column(TypeName = "decimal(12,2)")]
        public decimal EquipmentHoursAtEvent { get; set; } = 0m;

        [Column(TypeName = "decimal(12,2)")]
        public decimal UnitHoursAtEvent { get; set; } = 0m;

        /// <summary>Direct cost — included in asset expenditure ONLY when JobCardId IS NULL.</summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal Cost { get; set; } = 0m;

        public int? JobCardId { get; set; }
        public JobCard? JobCard { get; set; }

        [MaxLength(120)]
        public string? PerformedBy { get; set; }

        [Required]
        [MaxLength(500)]
        public string Summary { get; set; } = string.Empty;

        [MaxLength(1500)]
        public string? Findings { get; set; }
    }
}
