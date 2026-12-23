using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using AnchorPro.Data.Enums;

namespace AnchorPro.Data.Entities
{
    /// <summary>
    /// Append-only audit ledger of equipment operating-hour / meter readings.
    /// Original rows are never deleted; corrections mark the original IsSuperseded = true.
    /// </summary>
    public class EquipmentMeterReading : BaseEntity
    {
        public int EquipmentId { get; set; }
        public Equipment? Equipment { get; set; }

        [Column(TypeName = "decimal(12,2)")]
        public decimal RawMeterReading { get; set; }

        [Column(TypeName = "decimal(12,2)")]
        public decimal AppliedMeterOffsetHours { get; set; } = 0m;

        [Column(TypeName = "decimal(12,2)")]
        public decimal CumulativeEquipmentHours { get; set; }

        [Column(TypeName = "decimal(12,2)")]
        public decimal PreviousCumulativeHours { get; set; }

        [Column(TypeName = "decimal(12,2)")]
        public decimal DeltaHours { get; set; }

        public DateTime RecordedAt { get; set; } = DateTime.UtcNow;

        [Required]
        [MaxLength(85)]
        public string RecordedByUserId { get; set; } = string.Empty;

        [Required]
        [MaxLength(120)]
        public string RecordedByName { get; set; } = string.Empty;

        public MeterReadingSource Source { get; set; } = MeterReadingSource.ManualEntry;

        public bool IsBackdated { get; set; } = false;

        public bool IsMeterResetOrRollover { get; set; } = false;

        public bool IsSuperseded { get; set; } = false;

        public int? CorrectsReadingId { get; set; }
        public EquipmentMeterReading? CorrectsReading { get; set; }

        [MaxLength(500)]
        public string? OverrideReason { get; set; }

        public int? JobCardId { get; set; }
        public JobCard? JobCard { get; set; }

        [MaxLength(500)]
        public string? Notes { get; set; }
    }
}
