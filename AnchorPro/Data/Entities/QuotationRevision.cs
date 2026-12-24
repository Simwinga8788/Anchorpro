using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AnchorPro.Data.Entities
{
    public class QuotationRevision : BaseEntity
    {
        public int QuotationId { get; set; }
        public Quotation? Quotation { get; set; }

        public int VersionNumber { get; set; } = 1;

        [Column(TypeName = "decimal(18,2)")]
        public decimal Subtotal { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal DiscountAmount { get; set; }

        [Column(TypeName = "decimal(5,2)")]
        public decimal TaxRate { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal TaxAmount { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Total { get; set; }

        [MaxLength(500)]
        public string? ChangeSummary { get; set; }

        public string? LineItemsSnapshotJson { get; set; }

        [MaxLength(120)]
        public string? RevisedBy { get; set; }

        public DateTime RevisedAt { get; set; } = DateTime.UtcNow;
    }
}
