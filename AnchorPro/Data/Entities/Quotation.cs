using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using AnchorPro.Data.Enums;

namespace AnchorPro.Data.Entities
{
    public class Quotation : BaseEntity
    {
        [Required]
        [MaxLength(30)]
        public string QuotationNumber { get; set; } = string.Empty;

        public int? JobCardId { get; set; }
        public JobCard? JobCard { get; set; }

        // Phase 7: Optional Project link (allows master project quotes & variation quotes via Custom Markup Builder)
        public int? ProjectId { get; set; }
        public Project? Project { get; set; }

        public int? CustomerId { get; set; }
        public Customer? Customer { get; set; }

        public DateTime QuoteDate { get; set; } = DateTime.UtcNow;
        public DateTime ExpiryDate { get; set; } = DateTime.UtcNow.AddDays(30);

        [Column(TypeName = "decimal(18,2)")]
        public decimal Subtotal { get; set; }

        [Column(TypeName = "decimal(5,2)")]
        public decimal TaxRate { get; set; } = 16.00m;

        [Column(TypeName = "decimal(18,2)")]
        public decimal TaxAmount { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Total { get; set; }

        public QuotationStatus Status { get; set; } = QuotationStatus.Draft;

        [MaxLength(500)]
        public string? RejectionReason { get; set; }

        [MaxLength(500)]
        public string? Notes { get; set; }

        // Phase 3: Quotation Lifecycle, Versioning & Commercial Approval
        public int VersionNumber { get; set; } = 1;

        [Column(TypeName = "decimal(18,2)")]
        public decimal DiscountAmount { get; set; } = 0m;

        [MaxLength(200)]
        public string? PaymentTerms { get; set; }

        [MaxLength(1000)]
        public string? CommercialConditions { get; set; }

        [MaxLength(85)]
        public string? PreparedById { get; set; }

        [MaxLength(85)]
        public string? InternalApprovedById { get; set; }

        public DateTime? InternalApprovedAt { get; set; }

        [MaxLength(500)]
        public string? InternalApprovalNotes { get; set; }

        public DateTime? IssuedAt { get; set; }

        public DateTime? AcceptedAt { get; set; }

        [MaxLength(120)]
        public string? CustomerAcceptedBy { get; set; }

        public ICollection<QuotationLineItem> LineItems { get; set; } = new List<QuotationLineItem>();
        public ICollection<QuotationRevision> Revisions { get; set; } = new List<QuotationRevision>();
    }
}
