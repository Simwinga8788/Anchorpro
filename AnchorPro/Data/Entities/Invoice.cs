using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using AnchorPro.Data.Enums;

namespace AnchorPro.Data.Entities
{
    public class Invoice : BaseEntity
    {
        [MaxLength(30)]
        public string? InvoiceNumber { get; set; } = string.Empty;   // e.g. INV-2026-0001

        // Phase 3: Progressive billing support (Standard / Deposit / Progress / Final)
        public InvoiceType InvoiceType { get; set; } = InvoiceType.Standard;

        public int? QuotationId { get; set; }
        public Quotation? Quotation { get; set; }

        // Link to the originating job (nullable for ad-hoc invoices)
        public int? JobCardId { get; set; }
        public JobCard? JobCard { get; set; }

        // Billed to
        public int? CustomerId { get; set; }
        public Customer? Customer { get; set; }

        // Link to active service contract (if any)
        public int? ContractId { get; set; }
        public Contract? Contract { get; set; }

        // Phase 7: Optional Project & Milestone billing link
        public int? ProjectId { get; set; }
        public Project? Project { get; set; }

        public int? ProjectMilestoneId { get; set; }
        public ProjectMilestone? ProjectMilestone { get; set; }

        public DateTime InvoiceDate { get; set; } = DateTime.UtcNow;
        public DateTime? DueDate { get; set; }

        [MaxLength(500)]
        public string? Notes { get; set; }

        // Financials
        [Column(TypeName = "decimal(18,2)")]
        public decimal Subtotal { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal DiscountAmount { get; set; } = 0m;

        [Column(TypeName = "decimal(5,2)")]
        public decimal TaxRate { get; set; } = 16.00m;     // Default VAT % (16% for Zambia)

        [Column(TypeName = "decimal(18,2)")]
        public decimal TaxAmount { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Total { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal AmountPaid { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal CreditAppliedAmount { get; set; } = 0m;

        [Column(TypeName = "decimal(18,2)")]
        public decimal Balance { get; set; }

        public InvoicePaymentStatus PaymentStatus { get; set; } = InvoicePaymentStatus.Unpaid;

        // Navigation
        public ICollection<InvoicePayment> Payments { get; set; } = new List<InvoicePayment>();
        public ICollection<InvoiceLineItem> LineItems { get; set; } = new List<InvoiceLineItem>();
        public ICollection<CreditNote> CreditNotes { get; set; } = new List<CreditNote>();
    }

    public enum InvoicePaymentStatus
    {
        Unpaid,
        Partial,
        Paid,
        Overdue,
        Cancelled
    }
}
