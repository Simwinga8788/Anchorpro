using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using AnchorPro.Data.Enums;

namespace AnchorPro.Data.Entities
{
    /// <summary>
    /// Preventive maintenance plan supporting operating-hour, calendar-day, and dual intervals,
    /// checklist templates, concurrency-safe Job Card generation, and cycle-keyed alert deduplication.
    /// </summary>
    public class MaintenancePlan : BaseEntity
    {
        public int EquipmentId { get; set; }
        public Equipment? Equipment { get; set; }

        public int? EquipmentComponentId { get; set; }
        public EquipmentComponent? EquipmentComponent { get; set; }

        [Required]
        [MaxLength(150)]
        public string Name { get; set; } = string.Empty;

        [MaxLength(1000)]
        public string? Description { get; set; }

        public MaintenanceTriggerType TriggerType { get; set; } = MaintenanceTriggerType.OperatingHours;

        [Column(TypeName = "decimal(12,2)")]
        public decimal? IntervalHours { get; set; }

        public int? IntervalDays { get; set; }

        [Column(TypeName = "decimal(12,2)")]
        public decimal WarningThresholdHours { get; set; } = 50m;

        public int WarningThresholdDays { get; set; } = 7;

        /// <summary>Incremented on every PM completion; used for cycle-keyed alert deduplication.</summary>
        public int CycleNumber { get; set; } = 1;

        public int? LastAlertedCycleNumber { get; set; }

        [MaxLength(20)]
        public string? LastAlertedSeverity { get; set; }

        [Column(TypeName = "decimal(12,2)")]
        public decimal? LastServicedHours { get; set; }

        public PmBaselineBasis LastServiceHoursBasis { get; set; } = PmBaselineBasis.VerifiedMeterReading;

        public DateTime? LastServicedDate { get; set; }

        [Column(TypeName = "decimal(12,2)")]
        public decimal? NextDueHours { get; set; }

        public DateTime? NextDueDate { get; set; }

        public int? DefaultJobTypeId { get; set; }
        public JobType? DefaultJobType { get; set; }

        public JobPriority DefaultPriority { get; set; } = JobPriority.Normal;

        [Column(TypeName = "decimal(18,2)")]
        public decimal EstimatedLaborHours { get; set; } = 4m;

        /// <summary>JSON array: [{ "name": "...", "instructions": "...", "estimatedMinutes": 30 }]</summary>
        public string? ChecklistTemplateJson { get; set; }

        public int? ActiveJobCardId { get; set; }
        public JobCard? ActiveJobCard { get; set; }

        public int? LastCompletedJobCardId { get; set; }
        public JobCard? LastCompletedJobCard { get; set; }

        public bool IsActive { get; set; } = true;
    }
}
