using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using AnchorPro.Data.Enums;

namespace AnchorPro.Data.Entities
{
    /// <summary>
    /// Functional component position / slot on a piece of equipment (e.g., ENG-01, FD-L, HYD-P1).
    /// Links to the currently installed physical ComponentUnit (optional).
    /// </summary>
    public class EquipmentComponent : BaseEntity
    {
        public int EquipmentId { get; set; }
        public Equipment? Equipment { get; set; }

        public int? ParentComponentId { get; set; }
        public EquipmentComponent? ParentComponent { get; set; }
        public ICollection<EquipmentComponent> ChildComponents { get; set; } = new List<EquipmentComponent>();

        public ComponentSystemType SystemType { get; set; } = ComponentSystemType.Other;

        [MaxLength(40)]
        public string? PositionCode { get; set; }

        [Required]
        [MaxLength(120)]
        public string Name { get; set; } = string.Empty;

        [Column(TypeName = "decimal(12,2)")]
        public decimal? ExpectedLifeHours { get; set; }

        public int? CurrentUnitId { get; set; }
        public ComponentUnit? CurrentUnit { get; set; }

        public DateTime? InstalledDate { get; set; }

        [Column(TypeName = "decimal(12,2)")]
        public decimal InstalledAtEquipmentHours { get; set; } = 0m;

        public ComponentPositionStatus Status { get; set; } = ComponentPositionStatus.Active;

        [MaxLength(1000)]
        public string? Notes { get; set; }

        public ICollection<ComponentHistoryRecord> HistoryRecords { get; set; } = new List<ComponentHistoryRecord>();
        public ICollection<MaintenancePlan> MaintenancePlans { get; set; } = new List<MaintenancePlan>();
    }
}
