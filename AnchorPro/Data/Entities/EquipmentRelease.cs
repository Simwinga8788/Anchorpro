using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using AnchorPro.Data.Enums;

namespace AnchorPro.Data.Entities
{
    /// <summary>
    /// Separates Work Completion -> Quality Approval -> Commercial Clearance -> Physical Equipment Release (Gate Pass).
    /// </summary>
    public class EquipmentRelease : BaseEntity
    {
        public int JobCardId { get; set; }
        public JobCard? JobCard { get; set; }

        public int EquipmentId { get; set; }
        public Equipment? Equipment { get; set; }

        [Required]
        [MaxLength(40)]
        public string GatePassNumber { get; set; } = string.Empty;

        public DateTime? WorkCompletedAt { get; set; }

        public DateTime? QualityApprovedAt { get; set; }

        [MaxLength(120)]
        public string? QualityApprovedBy { get; set; }

        public CommercialClearanceStatus CommercialClearanceStatus { get; set; } = CommercialClearanceStatus.NotRequired;
        public DateTime? CommercialClearedAt { get; set; }

        [MaxLength(120)]
        public string? CommercialClearedBy { get; set; }

        public DateTime? ReleasedAt { get; set; }

        [MaxLength(120)]
        public string? ReleasedBy { get; set; }

        [MaxLength(120)]
        public string? ReceivedByCustomerName { get; set; }

        [MaxLength(60)]
        public string? CustomerIdNumber { get; set; }

        [Column(TypeName = "decimal(12,2)")]
        public decimal? ReleaseMeterReading { get; set; }

        [MaxLength(1000)]
        public string? ReleaseNotes { get; set; }
    }
}
