using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using AnchorPro.Data.Enums;

namespace AnchorPro.Data.Entities
{
    /// <summary>
    /// Physical serialized component identity (e.g., an Engine or Final Drive unit) that can be
    /// installed, removed, rebuilt, and reinstalled while preserving full lifetime lineage.
    /// </summary>
    public class ComponentUnit : BaseEntity
    {
        [MaxLength(60)]
        public string? PartNumber { get; set; }

        [MaxLength(80)]
        public string? SerialNumber { get; set; }

        [MaxLength(80)]
        public string? Manufacturer { get; set; }

        [MaxLength(80)]
        public string? Model { get; set; }

        public ComponentUnitCondition Condition { get; set; } = ComponentUnitCondition.New;

        /// <summary>Prior accumulated operating hours on this physical unit before its latest installation.</summary>
        [Column(TypeName = "decimal(12,2)")]
        public decimal HoursAtLastInstall { get; set; } = 0m;

        public int RebuildCount { get; set; } = 0;

        [MaxLength(1000)]
        public string? Notes { get; set; }

        // Inverse navigation for active installation (0..1 enforced by UX_EquipmentComponents_CurrentUnitId)
        public EquipmentComponent? ActivePosition { get; set; }
        public ICollection<ComponentHistoryRecord> HistoryRecords { get; set; } = new List<ComponentHistoryRecord>();
    }
}
