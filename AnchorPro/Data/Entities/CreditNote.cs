using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using AnchorPro.Data.Enums;

namespace AnchorPro.Data.Entities
{
    public class CreditNote : BaseEntity
    {
        [Required]
        [MaxLength(30)]
        public string CreditNoteNumber { get; set; } = string.Empty;

        public int InvoiceId { get; set; }
        public Invoice? Invoice { get; set; }

        public int? CustomerId { get; set; }
        public Customer? Customer { get; set; }

        public DateTime IssueDate { get; set; } = DateTime.UtcNow;

        [Column(TypeName = "decimal(18,2)")]
        public decimal Subtotal { get; set; }

        [Column(TypeName = "decimal(5,2)")]
        public decimal TaxRate { get; set; } = 16.00m;

        [Column(TypeName = "decimal(18,2)")]
        public decimal TaxAmount { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Total { get; set; }

        [Required]
        [MaxLength(500)]
        public string Reason { get; set; } = string.Empty;

        public CreditNoteStatus Status { get; set; } = CreditNoteStatus.Applied;

        [MaxLength(120)]
        public string? IssuedBy { get; set; }
    }
}
