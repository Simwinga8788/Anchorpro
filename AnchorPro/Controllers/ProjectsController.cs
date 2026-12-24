using System;
using System.Security.Claims;
using System.Threading.Tasks;
using AnchorPro.Data.Models;
using AnchorPro.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AnchorPro.Controllers
{
    [Route("api/projects")]
    [ApiController]
    [Authorize]
    public class ProjectsController : ControllerBase
    {
        private readonly IProjectService _projectService;
        private readonly IProjectAggregationService _aggregation;

        public ProjectsController(IProjectService projectService, IProjectAggregationService aggregation)
        {
            _projectService = projectService;
            _aggregation = aggregation;
        }

        private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "API_User";
        private bool IsAdmin => User.IsInRole("Admin");

        private ActionResult HandleError(Exception ex) => ex switch
        {
            KeyNotFoundException => NotFound(new { message = ex.Message }),
            ConflictDomainException => Conflict(new { message = ex.Message }),
            UnprocessableDomainException => UnprocessableEntity(new { message = ex.Message }),
            ArgumentException => BadRequest(new { message = ex.Message }),
            UnauthorizedAccessException => Forbid(),
            _ => StatusCode(500, new { message = ex.Message })
        };

        // ── PORTFOLIO & DOSSIER ───────────────────────────────────────────────

        [HttpGet]
        public async Task<ActionResult<ProjectPortfolioResponseDto>> GetPortfolio(
            [FromQuery] string? status = null,
            [FromQuery] int? customerId = null,
            [FromQuery] string? search = null)
        {
            return Ok(await _aggregation.GetPortfolioAsync(status, customerId, search));
        }

        [HttpGet("lookup")]
        public async Task<ActionResult<List<ProjectLookupDto>>> GetLookup()
        {
            return Ok(await _aggregation.GetLookupAsync());
        }

        [HttpGet("{id:int}/dossier")]
        public async Task<ActionResult<ProjectDossierDto>> GetDossier(int id)
        {
            try { return Ok(await _aggregation.GetProjectDossierAsync(id)); }
            catch (Exception ex) { return HandleError(ex); }
        }

        [HttpGet("{id:int}/export-csv")]
        public async Task<IActionResult> ExportCsv(int id)
        {
            try
            {
                var bytes = await _aggregation.ExportProjectCsvAsync(id);
                return File(bytes, "text/csv", $"project-{id}-cost-control-{DateTime.UtcNow:yyyyMMdd}.csv");
            }
            catch (Exception ex) { return HandleError(ex); }
        }

        [HttpGet("{id:int}/export-excel")]
        public async Task<IActionResult> ExportExcel(int id)
        {
            try
            {
                var bytes = await _aggregation.ExportProjectExcelAsync(id);
                return File(
                    bytes,
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    $"project-{id}-cost-control-{DateTime.UtcNow:yyyyMMdd}.xlsx");
            }
            catch (Exception ex) { return HandleError(ex); }
        }

        // ── PROJECT LIFECYCLE & BASELINES ─────────────────────────────────────

        [HttpPost]
        [Authorize(Roles = "Admin,Supervisor,Planner")]
        public async Task<ActionResult<ProjectDossierDto>> Create([FromBody] CreateProjectRequest req)
        {
            try
            {
                var created = await _projectService.CreateProjectAsync(req, CurrentUserId);
                return CreatedAtAction(nameof(GetDossier), new { id = created.Id }, created);
            }
            catch (Exception ex) { return HandleError(ex); }
        }

        [HttpPut("{id:int}")]
        [Authorize(Roles = "Admin,Supervisor,Planner")]
        public async Task<ActionResult<ProjectDossierDto>> Update(int id, [FromBody] UpdateProjectRequest req)
        {
            try { return Ok(await _projectService.UpdateProjectAsync(id, req, CurrentUserId)); }
            catch (Exception ex) { return HandleError(ex); }
        }

        [HttpPost("{id:int}/baseline")]
        [Authorize(Roles = "Admin,Finance,Supervisor")]
        public async Task<ActionResult<ProjectDossierDto>> FreezeBaseline(int id, [FromBody] BaselineProjectRequest? req)
        {
            try { return Ok(await _projectService.BaselineProjectAsync(id, req ?? new BaselineProjectRequest(), CurrentUserId)); }
            catch (Exception ex) { return HandleError(ex); }
        }

        [HttpPut("{id:int}/etc-forecast")]
        [Authorize(Roles = "Admin,Finance,Supervisor,Planner")]
        public async Task<ActionResult<ProjectDossierDto>> UpdateEtcForecast(int id, [FromBody] UpdateEtcForecastRequest req)
        {
            try { return Ok(await _projectService.UpdateEtcForecastAsync(id, req, CurrentUserId)); }
            catch (Exception ex) { return HandleError(ex); }
        }

        // ── PHASES & HIERARCHICAL WORK PACKAGES ───────────────────────────────

        [HttpPost("{id:int}/phases")]
        [Authorize(Roles = "Admin,Supervisor,Planner")]
        public async Task<ActionResult<ProjectPhaseDto>> CreatePhase(int id, [FromBody] UpsertProjectPhaseRequest req)
        {
            try { return Ok(await _projectService.CreatePhaseAsync(id, req, CurrentUserId)); }
            catch (Exception ex) { return HandleError(ex); }
        }

        [HttpPut("phases/{phaseId:int}")]
        [Authorize(Roles = "Admin,Supervisor,Planner")]
        public async Task<ActionResult<ProjectPhaseDto>> UpdatePhase(int phaseId, [FromBody] UpsertProjectPhaseRequest req)
        {
            try { return Ok(await _projectService.UpdatePhaseAsync(phaseId, req, CurrentUserId)); }
            catch (Exception ex) { return HandleError(ex); }
        }

        [HttpPost("{id:int}/work-packages")]
        [Authorize(Roles = "Admin,Supervisor,Planner")]
        public async Task<ActionResult<WorkPackageSummaryDto>> CreateWorkPackage(int id, [FromBody] UpsertWorkPackageRequest req)
        {
            try { return Ok(await _projectService.CreateWorkPackageAsync(id, req, CurrentUserId)); }
            catch (Exception ex) { return HandleError(ex); }
        }

        [HttpPut("work-packages/{workPackageId:int}")]
        [Authorize(Roles = "Admin,Supervisor,Planner")]
        public async Task<ActionResult<WorkPackageSummaryDto>> UpdateWorkPackage(int workPackageId, [FromBody] UpsertWorkPackageRequest req)
        {
            try { return Ok(await _projectService.UpdateWorkPackageAsync(workPackageId, req, CurrentUserId)); }
            catch (Exception ex) { return HandleError(ex); }
        }

        // ── MILESTONES & BILLING ──────────────────────────────────────────────

        [HttpPost("{id:int}/milestones")]
        [Authorize(Roles = "Admin,Supervisor,Planner,Finance")]
        public async Task<ActionResult<ProjectMilestoneDto>> CreateMilestone(int id, [FromBody] UpsertMilestoneRequest req)
        {
            try { return Ok(await _projectService.CreateMilestoneAsync(id, req, CurrentUserId)); }
            catch (Exception ex) { return HandleError(ex); }
        }

        [HttpPut("milestones/{milestoneId:int}")]
        [Authorize(Roles = "Admin,Supervisor,Planner,Finance")]
        public async Task<ActionResult<ProjectMilestoneDto>> UpdateMilestone(int milestoneId, [FromBody] UpsertMilestoneRequest req)
        {
            try { return Ok(await _projectService.UpdateMilestoneAsync(milestoneId, req, CurrentUserId)); }
            catch (Exception ex) { return HandleError(ex); }
        }

        [HttpPost("milestones/{milestoneId:int}/verify")]
        [Authorize(Roles = "Admin,Supervisor")]
        public async Task<ActionResult<ProjectMilestoneDto>> VerifyMilestone(int milestoneId, [FromBody] VerifyMilestoneRequest? req)
        {
            try { return Ok(await _projectService.VerifyMilestoneAsync(milestoneId, req ?? new VerifyMilestoneRequest(), CurrentUserId)); }
            catch (Exception ex) { return HandleError(ex); }
        }

        [HttpPost("milestones/{milestoneId:int}/generate-invoice")]
        [Authorize(Roles = "Admin,Finance")]
        public async Task<ActionResult<ProjectInvoiceSummaryDto>> GenerateMilestoneInvoice(int milestoneId, [FromBody] GenerateMilestoneInvoiceRequest? req)
        {
            try { return Ok(await _projectService.GenerateMilestoneInvoiceAsync(milestoneId, req ?? new GenerateMilestoneInvoiceRequest(), CurrentUserId)); }
            catch (Exception ex) { return HandleError(ex); }
        }

        // ── CHANGE REQUESTS (VARIATIONS & RE-BASELINING) ──────────────────────

        [HttpPost("{id:int}/change-requests")]
        [Authorize(Roles = "Admin,Supervisor,Planner,Finance")]
        public async Task<ActionResult<ProjectChangeRequestDto>> CreateChangeRequest(int id, [FromBody] CreateChangeRequestDto req)
        {
            try { return Ok(await _projectService.CreateChangeRequestAsync(id, req, CurrentUserId)); }
            catch (Exception ex) { return HandleError(ex); }
        }

        [HttpPost("change-requests/{changeRequestId:int}/submit")]
        [Authorize(Roles = "Admin,Supervisor,Planner,Finance")]
        public async Task<ActionResult<ProjectChangeRequestDto>> SubmitChangeRequest(int changeRequestId)
        {
            try { return Ok(await _projectService.SubmitChangeRequestAsync(changeRequestId, CurrentUserId)); }
            catch (Exception ex) { return HandleError(ex); }
        }

        [HttpPost("change-requests/{changeRequestId:int}/approve")]
        [Authorize(Roles = "Admin,Finance")]
        public async Task<ActionResult<ProjectChangeRequestDto>> ApproveChangeRequest(int changeRequestId, [FromBody] DecideChangeRequestDto? req)
        {
            try { return Ok(await _projectService.ApproveChangeRequestAsync(changeRequestId, req ?? new DecideChangeRequestDto(), CurrentUserId, IsAdmin)); }
            catch (Exception ex) { return HandleError(ex); }
        }

        [HttpPost("change-requests/{changeRequestId:int}/reject")]
        [Authorize(Roles = "Admin,Finance")]
        public async Task<ActionResult<ProjectChangeRequestDto>> RejectChangeRequest(int changeRequestId, [FromBody] DecideChangeRequestDto? req)
        {
            try { return Ok(await _projectService.RejectChangeRequestAsync(changeRequestId, req ?? new DecideChangeRequestDto(), CurrentUserId)); }
            catch (Exception ex) { return HandleError(ex); }
        }

        // ── HOLD / RESUME LIFECYCLE ───────────────────────────────────────────

        [HttpPost("{id:int}/hold")]
        [Authorize(Roles = "Admin,Supervisor")]
        public async Task<ActionResult<ProjectHoldEventDto>> HoldProject(int id, [FromBody] HoldProjectRequest req)
        {
            try { return Ok(await _projectService.HoldProjectAsync(id, req, CurrentUserId)); }
            catch (Exception ex) { return HandleError(ex); }
        }

        [HttpPost("{id:int}/resume")]
        [Authorize(Roles = "Admin,Supervisor")]
        public async Task<ActionResult<ProjectHoldEventDto>> ResumeProject(int id, [FromBody] ResumeProjectRequest? req)
        {
            try { return Ok(await _projectService.ResumeProjectAsync(id, req ?? new ResumeProjectRequest(), CurrentUserId)); }
            catch (Exception ex) { return HandleError(ex); }
        }

        // ── RISKS, ISSUES & DOCUMENTS ─────────────────────────────────────────

        [HttpPost("{id:int}/risks-issues")]
        [Authorize(Roles = "Admin,Supervisor,Planner")]
        public async Task<ActionResult<ProjectRiskIssueDto>> CreateRiskIssue(int id, [FromBody] UpsertRiskIssueRequest req)
        {
            try { return Ok(await _projectService.CreateRiskIssueAsync(id, req, CurrentUserId)); }
            catch (Exception ex) { return HandleError(ex); }
        }

        [HttpPut("risks-issues/{riskIssueId:int}")]
        [Authorize(Roles = "Admin,Supervisor,Planner")]
        public async Task<ActionResult<ProjectRiskIssueDto>> UpdateRiskIssue(int riskIssueId, [FromBody] UpsertRiskIssueRequest req)
        {
            try { return Ok(await _projectService.UpdateRiskIssueAsync(riskIssueId, req, CurrentUserId)); }
            catch (Exception ex) { return HandleError(ex); }
        }

        [HttpPost("{id:int}/documents")]
        [Authorize(Roles = "Admin,Supervisor,Planner,Finance")]
        public async Task<ActionResult<ProjectDocumentDto>> CreateDocument(int id, [FromBody] CreateProjectDocumentRequest req)
        {
            try { return Ok(await _projectService.CreateDocumentAsync(id, req, CurrentUserId)); }
            catch (Exception ex) { return HandleError(ex); }
        }

        [HttpPost("documents/{documentId:int}/approve")]
        [Authorize(Roles = "Admin,Supervisor,Finance")]
        public async Task<ActionResult<ProjectDocumentDto>> ApproveDocument(int documentId)
        {
            try { return Ok(await _projectService.ApproveDocumentAsync(documentId, CurrentUserId)); }
            catch (Exception ex) { return HandleError(ex); }
        }

        // ── SHARED EXPENSE SPLIT ALLOCATIONS & CLOSEOUT ───────────────────────

        [HttpPost("{id:int}/allocations")]
        [Authorize(Roles = "Admin,Finance")]
        public async Task<ActionResult<ProjectExpenseItemDto>> CreateAllocation(int id, [FromBody] CreateCostAllocationRequest req)
        {
            try { return Ok(await _projectService.CreateCostAllocationAsync(id, req, CurrentUserId)); }
            catch (Exception ex) { return HandleError(ex); }
        }

        [HttpDelete("allocations/{allocationId:int}")]
        [Authorize(Roles = "Admin,Finance")]
        public async Task<ActionResult> DeleteAllocation(int allocationId)
        {
            try
            {
                await _projectService.DeleteCostAllocationAsync(allocationId, CurrentUserId);
                return NoContent();
            }
            catch (Exception ex) { return HandleError(ex); }
        }

        [HttpPost("{id:int}/closeout")]
        [Authorize(Roles = "Admin,Supervisor")]
        public async Task<ActionResult<ProjectCloseoutDto>> ExecuteCloseout(int id, [FromBody] ExecuteProjectCloseoutRequest req)
        {
            try { return Ok(await _projectService.ExecuteCloseoutAsync(id, req, CurrentUserId)); }
            catch (Exception ex) { return HandleError(ex); }
        }
    }
}
