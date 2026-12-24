using AnchorPro.Data.Enums;

namespace AnchorPro.Data.Models
{
    public class QuotationLineItemDto
    {
        public int Id { get; set; }
        public QuotationLineCategory Category { get; set; }
        public string Description { get; set; } = string.Empty;
        public decimal Quantity { get; set; } = 1m;
        public decimal UnitPrice { get; set; }
        public decimal LineTotal { get; set; }
        public int SortOrder { get; set; }
    }

    public class QuotationRevisionDto
    {
        public int Id { get; set; }
        public int VersionNumber { get; set; }
        public decimal Subtotal { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal TaxRate { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal Total { get; set; }
        public string? ChangeSummary { get; set; }
        public string? RevisedBy { get; set; }
        public DateTime RevisedAt { get; set; }
    }

    public class QuotationCommercialDetailDto
    {
        public int Id { get; set; }
        public string QuotationNumber { get; set; } = string.Empty;
        public int JobCardId { get; set; }
        public string? JobNumber { get; set; }
        public int? CustomerId { get; set; }
        public string? CustomerName { get; set; }
        public int VersionNumber { get; set; }
        public QuotationStatus Status { get; set; }
        public DateTime QuoteDate { get; set; }
        public DateTime ExpiryDate { get; set; }
        public decimal Subtotal { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal TaxRate { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal Total { get; set; }
        public string? PaymentTerms { get; set; }
        public string? CommercialConditions { get; set; }
        public string? Notes { get; set; }
        public string? RejectionReason { get; set; }
        public string? PreparedByName { get; set; }
        public string? InternalApprovedByName { get; set; }
        public DateTime? InternalApprovedAt { get; set; }
        public string? InternalApprovalNotes { get; set; }
        public DateTime? IssuedAt { get; set; }
        public DateTime? AcceptedAt { get; set; }
        public string? CustomerAcceptedBy { get; set; }
        public List<QuotationLineItemDto> LineItems { get; set; } = new();
        public List<QuotationRevisionDto> Revisions { get; set; } = new();
    }

    public class UpdateQuotationCommercialRequest
    {
        public decimal? Subtotal { get; set; }
        public decimal DiscountAmount { get; set; } = 0m;
        public string? PaymentTerms { get; set; }
        public string? CommercialConditions { get; set; }
        public string? Notes { get; set; }
        public DateTime? ExpiryDate { get; set; }
        public string? ChangeSummary { get; set; }
        public List<QuotationLineItemInput>? LineItems { get; set; }
    }

    public class QuotationLineItemInput
    {
        public QuotationLineCategory Category { get; set; } = QuotationLineCategory.Labour;
        public string Description { get; set; } = string.Empty;
        public decimal Quantity { get; set; } = 1m;
        public decimal UnitPrice { get; set; }
    }

    public class InternalApprovalRequest
    {
        public string? Notes { get; set; }
        public bool IssueToCustomerImmediately { get; set; } = true;
    }

    public class ReviseQuotationRequest
    {
        public string? ChangeSummary { get; set; }
    }

    public class CreateJobInvoiceRequest
    {
        public InvoiceType InvoiceType { get; set; } = InvoiceType.Final;
        /// <summary>Optional percentage of quoted value (e.g. 30 for a 30% deposit). Ignored if CustomSubtotal is provided.</summary>
        public decimal? PercentageOfQuote { get; set; }
        /// <summary>Optional explicit subtotal before VAT.</summary>
        public decimal? CustomSubtotal { get; set; }
        public decimal DiscountAmount { get; set; } = 0m;
        public DateTime? DueDate { get; set; }
        public string? Notes { get; set; }
        public List<QuotationLineItemInput>? LineItems { get; set; }
    }

    public class JobBillingSummaryDto
    {
        public int JobCardId { get; set; }
        public string JobNumber { get; set; } = string.Empty;
        public decimal QuotedSubtotal { get; set; }
        public decimal QuotedTotal { get; set; }
        public decimal TotalInvoicedSubtotal { get; set; }
        public decimal TotalInvoiced { get; set; }
        public decimal TotalCreditNotes { get; set; }
        public decimal NetInvoiced { get; set; }
        public decimal TotalCollected { get; set; }
        public decimal RemainingUnbilledSubtotal { get; set; }
        public decimal OutstandingBalance { get; set; }
        public List<JobInvoiceRowDto> Invoices { get; set; } = new();
    }

    public class JobInvoiceRowDto
    {
        public int Id { get; set; }
        public string InvoiceNumber { get; set; } = string.Empty;
        public InvoiceType InvoiceType { get; set; }
        public DateTime InvoiceDate { get; set; }
        public DateTime? DueDate { get; set; }
        public decimal Subtotal { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal Total { get; set; }
        public decimal CreditAppliedAmount { get; set; }
        public decimal AmountPaid { get; set; }
        public decimal Balance { get; set; }
        public int PaymentStatus { get; set; }
        public string? Notes { get; set; }
    }

    public class CreateCreditNoteRequest
    {
        public int InvoiceId { get; set; }
        public decimal Subtotal { get; set; }
        public string Reason { get; set; } = string.Empty;
    }

    public class CreditNoteDto
    {
        public int Id { get; set; }
        public string CreditNoteNumber { get; set; } = string.Empty;
        public int InvoiceId { get; set; }
        public string InvoiceNumber { get; set; } = string.Empty;
        public int? CustomerId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public DateTime IssueDate { get; set; }
        public decimal Subtotal { get; set; }
        public decimal TaxRate { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal Total { get; set; }
        public string Reason { get; set; } = string.Empty;
        public CreditNoteStatus Status { get; set; }
        public string? IssuedBy { get; set; }
    }

    public class CustomerStatementLineDto
    {
        public DateTime Date { get; set; }
        public string DocumentType { get; set; } = string.Empty; // Invoice | Payment | CreditNote
        public string Reference { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public decimal Debit { get; set; }
        public decimal Credit { get; set; }
        public decimal RunningBalance { get; set; }
    }

    public class CustomerAccountStatementDto
    {
        public int CustomerId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string? CustomerNumber { get; set; }
        public string? Email { get; set; }
        public string? Phone { get; set; }
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public decimal OpeningBalance { get; set; }
        public decimal TotalDebits { get; set; }
        public decimal TotalCredits { get; set; }
        public decimal ClosingBalance { get; set; }
        public decimal AgingCurrent { get; set; }
        public decimal Aging31To60 { get; set; }
        public decimal Aging61To90 { get; set; }
        public decimal Aging90Plus { get; set; }
        public List<CustomerStatementLineDto> Lines { get; set; } = new();
    }

    public class JobCostProfitabilityRowDto
    {
        public int JobCardId { get; set; }
        public string JobNumber { get; set; } = string.Empty;
        public string EquipmentName { get; set; } = string.Empty;
        public string CustomerName { get; set; } = string.Empty;
        public string JobStatus { get; set; } = string.Empty;
        public decimal QuotedValue { get; set; }
        public decimal NetInvoicedValue { get; set; }
        public decimal CashCollected { get; set; }
        public decimal EstimatedLaborCost { get; set; }
        public decimal ActualLaborCost { get; set; }
        public decimal PartsCost { get; set; }
        public decimal DirectPurchaseCost { get; set; }
        public decimal SubcontractingCost { get; set; }
        public decimal LinkedAdHocExpenses { get; set; }
        public decimal TotalEstimatedCost { get; set; }
        public decimal TotalActualCost { get; set; }
        public decimal CostVariance { get; set; } // Actual - Estimated (positive = overrun)
        public decimal GrossContribution { get; set; } // NetInvoiced (or Quoted if unbilled) - TotalActualCost
        public decimal GrossMarginPercent { get; set; }
        public bool IsBilled { get; set; }
    }

    public class FinancialReconciliationDto
    {
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }

        // Distinct financial concepts — never conflated
        public decimal GrossInvoicedRevenue { get; set; }
        public decimal CreditNotesIssued { get; set; }
        public decimal NetAccrualRevenue { get; set; }
        public decimal CashCollectedInPeriod { get; set; }
        public decimal OutstandingReceivables { get; set; }
        public decimal OverdueReceivables { get; set; }

        // Workshop Cost & Margin Summary
        public decimal TotalActualJobCosts { get; set; }
        public decimal TotalEstimatedJobCosts { get; set; }
        public decimal TotalWorkshopGrossContribution { get; set; }
        public decimal WorkshopGrossMarginPercent { get; set; }

        // Cash Outflows (distinct from Job Costs)
        public decimal CashVendorBillPayments { get; set; }
        public decimal CashPayrollPayments { get; set; }
        public decimal CashOperatingExpenses { get; set; }
        public decimal NetCashFlowInPeriod { get; set; }

        public List<JobCostProfitabilityRowDto> JobProfitability { get; set; } = new();
    }
}
