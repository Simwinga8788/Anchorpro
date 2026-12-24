using System.Security.Claims;
using AnchorPro.Data.Models;
using AnchorPro.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AnchorPro.Controllers
{
    /// <summary>
    /// Phase 3 Commercial & Financial Maturity APIs:
    /// Quotation Versioning & Internal Approval, Progressive Invoicing (Deposit/Progress/Final),
    /// Credit Notes, Customer Account Statements, and Accrual vs Cash / Job Profitability Reconciliation.
    /// </summary>
    [Route("api/commercial")]
    [Authorize]
    [ApiController]
    public class CommercialFinanceController : ControllerBase
    {
        private readonly ICommercialFinanceService _service;

        public CommercialFinanceController(ICommercialFinanceService service)
        {
            _service = service;
        }

        private string CurrentUserId => User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "API_User";

        private ActionResult HandleError(Exception ex) => ex switch
        {
            KeyNotFoundException => NotFound(new { message = ex.Message }),
            ForbiddenDomainException => StatusCode(403, new { message = ex.Message }),
            ConflictDomainException ce => Conflict(new { message = ce.Message, details = ce.Details }),
            UnprocessableDomainException ue => UnprocessableEntity(new { message = ue.Message, code = ue.Code, details = ue.Details }),
            ArgumentException => BadRequest(new { message = ex.Message }),
            InvalidOperationException => BadRequest(new { message = ex.Message }),
            _ => StatusCode(500, new { message = ex.Message })
        };

        // ── QUOTATION LIFECYCLE & REVISIONS ───────────────────────────────────

        [HttpGet("quotations/{id:int}/detail")]
        public async Task<ActionResult<QuotationCommercialDetailDto>> GetQuotationDetail(int id)
        {
            var res = await _service.GetQuotationDetailAsync(id);
            return res == null ? NotFound(new { message = $"Quotation #{id} not found." }) : Ok(res);
        }

        [HttpPut("quotations/{id:int}/commercial-details")]
        [Authorize(Roles = "Admin,Supervisor,Planner,Finance")]
        public async Task<ActionResult<QuotationCommercialDetailDto>> UpdateCommercialDetails(int id, [FromBody] UpdateQuotationCommercialRequest req)
        {
            try { return Ok(await _service.UpdateQuotationCommercialDetailsAsync(id, req, CurrentUserId)); }
            catch (Exception ex) { return HandleError(ex); }
        }

        [HttpPost("quotations/{id:int}/submit-approval")]
        [Authorize(Roles = "Admin,Supervisor,Planner,Finance")]
        public async Task<ActionResult<QuotationCommercialDetailDto>> SubmitForApproval(int id)
        {
            try { return Ok(await _service.SubmitQuotationForApprovalAsync(id, CurrentUserId)); }
            catch (Exception ex) { return HandleError(ex); }
        }

        [HttpPost("quotations/{id:int}/approve-internal")]
        [Authorize(Roles = "Admin,Supervisor,Finance")]
        public async Task<ActionResult<QuotationCommercialDetailDto>> ApproveInternal(int id, [FromBody] InternalApprovalRequest req)
        {
            try { return Ok(await _service.ApproveQuotationInternallyAsync(id, req, CurrentUserId)); }
            catch (Exception ex) { return HandleError(ex); }
        }

        [HttpPost("quotations/{id:int}/revise")]
        [Authorize(Roles = "Admin,Supervisor,Planner,Finance")]
        public async Task<ActionResult<QuotationCommercialDetailDto>> ReviseQuotation(int id, [FromBody] ReviseQuotationRequest req)
        {
            try { return Ok(await _service.ReviseQuotationAsync(id, req, CurrentUserId)); }
            catch (Exception ex) { return HandleError(ex); }
        }

        // ── PROGRESSIVE BILLING (DEPOSIT / PROGRESS / FINAL) ──────────────────

        [HttpGet("jobs/{jobCardId:int}/invoices")]
        public async Task<ActionResult<JobBillingSummaryDto>> GetJobBilling(int jobCardId)
        {
            var res = await _service.GetJobBillingSummaryAsync(jobCardId);
            return res == null ? NotFound(new { message = $"Job Card #{jobCardId} not found." }) : Ok(res);
        }

        [HttpPost("jobs/{jobCardId:int}/invoices")]
        [Authorize(Roles = "Admin,Supervisor,Finance")]
        public async Task<ActionResult<JobInvoiceRowDto>> CreateJobInvoice(int jobCardId, [FromBody] CreateJobInvoiceRequest req)
        {
            try { return Ok(await _service.CreateProgressiveInvoiceForJobAsync(jobCardId, req, CurrentUserId)); }
            catch (Exception ex) { return HandleError(ex); }
        }

        // ── CREDIT NOTES ──────────────────────────────────────────────────────

        [HttpGet("credit-notes")]
        public async Task<ActionResult<List<CreditNoteDto>>> GetCreditNotes()
            => Ok(await _service.GetCreditNotesAsync());

        [HttpPost("credit-notes")]
        [Authorize(Roles = "Admin,Finance")]
        public async Task<ActionResult<CreditNoteDto>> IssueCreditNote([FromBody] CreateCreditNoteRequest req)
        {
            try { return Ok(await _service.IssueCreditNoteAsync(req, CurrentUserId)); }
            catch (Exception ex) { return HandleError(ex); }
        }

        // ── CUSTOMER STATEMENTS & FINANCIAL RECONCILIATION ────────────────────

        [HttpGet("customers/{customerId:int}/statement")]
        public async Task<ActionResult<CustomerAccountStatementDto>> GetCustomerStatement(
            int customerId, [FromQuery] DateTime? from = null, [FromQuery] DateTime? to = null)
        {
            var res = await _service.GetCustomerAccountStatementAsync(customerId, from, to);
            return res == null ? NotFound(new { message = $"Customer #{customerId} not found." }) : Ok(res);
        }

        [HttpGet("financial-reconciliation")]
        [Authorize(Roles = "Admin,Supervisor,Finance,Planner")]
        public async Task<ActionResult<FinancialReconciliationDto>> GetReconciliation(
            [FromQuery] DateTime? from = null, [FromQuery] DateTime? to = null)
            => Ok(await _service.GetFinancialReconciliationAsync(from, to));
    }
}
