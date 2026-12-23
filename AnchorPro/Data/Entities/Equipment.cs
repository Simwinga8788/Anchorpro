using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using AnchorPro.Data.Enums;

namespace AnchorPro.Data.Entities
{
    public class Equipment : BaseEntity
    {
        [Required]
        [MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        [MaxLength(50)]
        public string? FleetNumber { get; set; }

        public EquipmentCategory Category { get; set; } = EquipmentCategory.Other;

        [Required]
        [MaxLength(50)]
        public string SerialNumber { get; set; } = string.Empty;

        [MaxLength(50)]
        public string? ModelNumber { get; set; }

        [MaxLength(50)]
        public string? Manufacturer { get; set; }

        [MaxLength(50)]
        public string? RegistrationNumber { get; set; }

        public int? YearOfManufacture { get; set; }

        [MaxLength(200)]
        public string? Location { get; set; }

        public int? DepartmentId { get; set; }
        public Department? Department { get; set; }

        public int? CustomerId { get; set; }
        public Customer? Customer { get; set; }

        public EquipmentStatus Status { get; set; } = EquipmentStatus.Operational;

        /// <summary>Cost per hour when equipment is idle/down (Burden Rate)</summary>
        public decimal HourlyRate { get; set; } = 150.00m;

        /// <summary>Latest cumulative lifetime operating hours (MeterOffsetHours + LatestRawMeterReading).</summary>
        [Column(TypeName = "decimal(12,2)")]
        public decimal CurrentOperatingHours { get; set; } = 0m;

        /// <summary>Latest raw gauge face value.</summary>
        [Column(TypeName = "decimal(12,2)")]
        public decimal LatestRawMeterReading { get; set; } = 0m;

        /// <summary>Cumulative offset applied to raw gauge readings (supports zeroed and used gauge replacements & rollovers).</summary>
        [Column(TypeName = "decimal(12,2)")]
        public decimal MeterOffsetHours { get; set; } = 0m;

        public DateTime? LastMeterReadingDate { get; set; }

        [MaxLength(20)]
        public string MeterUnit { get; set; } = "Hours";

        /// <summary>Optional explicit nominal scheduled operating hours/day (>0 && <=24). Scheduled availability is computed only when set.</summary>
        [Column(TypeName = "decimal(5,2)")]
        public decimal? ScheduledHoursPerDay { get; set; }

        public DateTime? DecommissionedAt { get; set; }

        [MaxLength(85)]
        public string? DecommissionedBy { get; set; }

        [MaxLength(500)]
        public string? DecommissionReason { get; set; }

        [MaxLength(1000)]
        public string? Notes { get; set; }

        // Navigation properties
        public ICollection<JobCard> JobCards { get; set; } = new List<JobCard>();
        public ICollection<EquipmentComponent> Components { get; set; } = new List<EquipmentComponent>();
        public ICollection<EquipmentMeterReading> MeterReadings { get; set; } = new List<EquipmentMeterReading>();
        public ICollection<MaintenancePlan> MaintenancePlans { get; set; } = new List<MaintenancePlan>();
        public ICollection<ComponentHistoryRecord> ComponentHistoryRecords { get; set; } = new List<ComponentHistoryRecord>();
    }
}
