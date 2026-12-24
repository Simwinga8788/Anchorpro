using AnchorPro.Data.Models;

namespace AnchorPro.Services.Interfaces
{
    public interface ICommercialFinanceService
    {
        // Quotation Lifecycle, Versioning & Approval
        Task<QuotationCommercialDetailDto?> GetQuotationDetailAsync(int quotationId);
        Task<QuotationCommercialDetailDto> UpdateQuotationCommercialDetailsAsync(int quotationId, UpdateQuotationCommercialRequest req, string userId);
        Task<QuotationCommercialDetailDto> SubmitQuotationForApprovalAsync(int quotationId, string userId);
        Task<QuotationCommercialDetailDto> ApproveQuotationInternallyAsync(int quotationId, InternalApprovalRequest req, string userId);
        Task<QuotationCommercialDetailDto> ReviseQuotationAsync(int quotationId, ReviseQuotationRequest req, string userId);

        // Progressive Billing (Deposit / Progress / Final Invoices)
        Task<JobBillingSummaryDto?> GetJobBillingSummaryAsync(int jobCardId);
        Task<JobInvoiceRowDto> CreateProgressiveInvoiceForJobAsync(int jobCardId, CreateJobInvoiceRequest req, string userId);

        // Credit Notes
        Task<List<CreditNoteDto>> GetCreditNotesAsync();
        Task<CreditNoteDto> IssueCreditNoteAsync(CreateCreditNoteRequest req, string userId);

        // Customer Statements & Financial Reconciliation (Accrual vs Cash vs Job Costing)
        Task<CustomerAccountStatementDto?> GetCustomerAccountStatementAsync(int customerId, DateTime? from, DateTime? to);
        Task<FinancialReconciliationDto> GetFinancialReconciliationAsync(DateTime? from, DateTime? to);
    }
}
