using System.Security.Claims;
using AnchorPro.Data.Models;
using AnchorPro.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AnchorPro.Controllers
{
    /// <summary>
    /// Phase 2 Workshop Execution APIs: Workshop Bays, Job Intake/Scope, Multi-Tech Crew,
    /// WBS Task Dependencies, Material Reservations/Returns, Quality Control, Rework & 4-Stage Equipment Release.
    /// </summary>
    [Route("api/workshop")]
    [Authorize]
    [ApiController]
    public class WorkshopExecutionController : ControllerBase
    {
        private readonly IWorkshopExecutionService _service;

        public WorkshopExecutionController(IWorkshopExecutionService service)
        {
            _service = service;
        }

        private string CurrentUserId => User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "API_User";
        private List<string> CurrentUserRoles => User.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList();

        private ActionResult HandleDomainException(Exception ex) => ex switch
        {
            KeyNotFoundException => NotFound(new { message = ex.Message }),
            ForbiddenDomainException => StatusCode(403, new { message = ex.Message }),
            ConflictDomainException ce => Conflict(new { message = ce.Message, details = ce.Details }),
            UnprocessableDomainException ue => UnprocessableEntity(new { message = ue.Message, code = ue.Code, details = ue.Details }),
            ArgumentException => BadRequest(new { message = ex.Message }),
            InvalidOperationException => BadRequest(new { message = ex.Message }),
            _ => StatusCode(500, new { message = ex.Message })
        };

        // ── WORKSHOP BAYS ─────────────────────────────────────────────────────

        [HttpGet("bays")]
        public async Task<ActionResult<List<WorkshopBayDto>>> GetBays()
            => Ok(await _service.GetWorkshopBaysAsync());

        [HttpPost("bays")]
        [Authorize(Roles = "Admin,Supervisor,Planner")]
        public async Task<ActionResult<WorkshopBayDto>> CreateBay([FromBody] UpsertWorkshopBayRequest req)
        {
            try { return Ok(await _service.CreateWorkshopBayAsync(req, CurrentUserId)); }
            catch (Exception ex) { return HandleDomainException(ex); }
        }

        [HttpPut("bays/{id:int}")]
        [Authorize(Roles = "Admin,Supervisor,Planner")]
        public async Task<ActionResult<WorkshopBayDto>> UpdateBay(int id, [FromBody] UpsertWorkshopBayRequest req)
        {
            try { return Ok(await _service.UpdateWorkshopBayAsync(id, req, CurrentUserId)); }
            catch (Exception ex) { return HandleDomainException(ex); }
        }

        [HttpPost("bays/seed-standard")]
        [Authorize(Roles = "Admin,Supervisor,Planner")]
        public async Task<ActionResult<List<WorkshopBayDto>>> SeedStandardBays()
        {
            try { return Ok(await _service.SeedStandardBaysAsync(CurrentUserId)); }
            catch (Exception ex) { return HandleDomainException(ex); }
        }

        // ── JOB EXECUTION 360 OVERVIEW & INTAKE/SCOPE ─────────────────────────

        [HttpGet("jobs/{jobCardId:int}/execution")]
        public async Task<ActionResult<JobExecutionOverviewDto>> GetJobExecution(int jobCardId)
        {
            var res = await _service.GetJobExecutionOverviewAsync(jobCardId);
            return res == null ? NotFound(new { message = $"Job Card #{jobCardId} not found." }) : Ok(res);
        }

        [HttpPut("jobs/{jobCardId:int}/intake")]
        [Authorize(Roles = "Admin,Supervisor,Planner")]
        public async Task<ActionResult<JobExecutionOverviewDto>> UpdateJobIntake(int jobCardId, [FromBody] UpdateJobIntakeScopeRequest req)
        {
            try { return Ok(await _service.UpdateJobIntakeScopeAsync(jobCardId, req, CurrentUserId)); }
            catch (Exception ex) { return HandleDomainException(ex); }
        }

        // ── MULTI-TECHNICIAN CREW ─────────────────────────────────────────────

        [HttpPost("jobs/{jobCardId:int}/crew")]
        [Authorize(Roles = "Admin,Supervisor,Planner")]
        public async Task<ActionResult<JobCardTechnicianDto>> AssignCrew(int jobCardId, [FromBody] AssignCrewTechnicianRequest req)
        {
            try { return Ok(await _service.AssignCrewTechnicianAsync(jobCardId, req, CurrentUserId)); }
            catch (Exception ex) { return HandleDomainException(ex); }
        }

        [HttpDelete("jobs/{jobCardId:int}/crew/{crewEntryId:int}")]
        [Authorize(Roles = "Admin,Supervisor,Planner")]
        public async Task<ActionResult> RemoveCrew(int jobCardId, int crewEntryId)
        {
            try
            {
                await _service.RemoveCrewTechnicianAsync(jobCardId, crewEntryId);
                return NoContent();
            }
            catch (Exception ex) { return HandleDomainException(ex); }
        }

        // ── WBS TASK MANAGEMENT ───────────────────────────────────────────────

        [HttpPut("tasks/{taskId:int}/wbs")]
        public async Task<ActionResult> UpdateTaskWbs(int taskId, [FromBody] UpdateTaskWbsRequest req)
        {
            try { return Ok(await _service.UpdateTaskWbsAsync(taskId, req, CurrentUserId)); }
            catch (Exception ex) { return HandleDomainException(ex); }
        }

        // ── MATERIAL RESERVATIONS & RETURNS ───────────────────────────────────

        [HttpPost("parts/{jobCardPartId:int}/reserve")]
        [Authorize(Roles = "Admin,Supervisor,Planner,Storeman")]
        public async Task<ActionResult<MaterialReadinessSummaryDto>> ReservePart(int jobCardPartId)
        {
            try { return Ok(await _service.ReservePartForJobAsync(jobCardPartId, CurrentUserId)); }
            catch (Exception ex) { return HandleDomainException(ex); }
        }

        [HttpPost("parts/{jobCardPartId:int}/release-reservation")]
        [Authorize(Roles = "Admin,Supervisor,Planner,Storeman")]
        public async Task<ActionResult<MaterialReadinessSummaryDto>> ReleaseReservation(int jobCardPartId)
        {
            try { return Ok(await _service.ReleasePartReservationAsync(jobCardPartId, CurrentUserId)); }
            catch (Exception ex) { return HandleDomainException(ex); }
        }

        [HttpPost("parts/{jobCardPartId:int}/return")]
        [Authorize(Roles = "Admin,Supervisor,Storeman")]
        public async Task<ActionResult<MaterialReadinessSummaryDto>> ReturnPart(int jobCardPartId, [FromBody] ReturnPartRequest req)
        {
            try { return Ok(await _service.ReturnPartFromJobAsync(jobCardPartId, req.QuantityToReturn, CurrentUserId)); }
            catch (Exception ex) { return HandleDomainException(ex); }
        }

        // ── QUALITY CONTROL, REWORK & 4-STAGE RELEASE ─────────────────────────

        [HttpPost("jobs/{jobCardId:int}/qc-inspections")]
        [Authorize(Roles = "Admin,Supervisor,Planner,Technician")]
        public async Task<ActionResult<QualityInspectionDto>> RecordQcInspection(int jobCardId, [FromBody] CreateQualityInspectionRequest req)
        {
            try { return Ok(await _service.RecordQualityInspectionAsync(jobCardId, req, CurrentUserId, CurrentUserRoles)); }
            catch (Exception ex) { return HandleDomainException(ex); }
        }

        [HttpPost("qc-inspections/{inspectionId:int}/sign-off")]
        [Authorize(Roles = "Admin,Supervisor")]
        public async Task<ActionResult<QualityInspectionDto>> SignOffQcInspection(int inspectionId)
        {
            try { return Ok(await _service.SignOffQualityInspectionAsync(inspectionId, CurrentUserId)); }
            catch (Exception ex) { return HandleDomainException(ex); }
        }

        [HttpPost("jobs/{jobCardId:int}/rework")]
        [Authorize(Roles = "Admin,Supervisor,Planner")]
        public async Task<ActionResult<ReworkRecordDto>> CreateRework(int jobCardId, [FromBody] CreateReworkRequest req)
        {
            try { return Ok(await _service.CreateReworkRecordAsync(jobCardId, req, CurrentUserId)); }
            catch (Exception ex) { return HandleDomainException(ex); }
        }

        [HttpPost("rework/{reworkId:int}/resolve")]
        [Authorize(Roles = "Admin,Supervisor,Technician")]
        public async Task<ActionResult<ReworkRecordDto>> ResolveRework(int reworkId, [FromBody] ResolveReworkRequest req)
        {
            try { return Ok(await _service.ResolveReworkRecordAsync(reworkId, req, CurrentUserId)); }
            catch (Exception ex) { return HandleDomainException(ex); }
        }

        [HttpPost("jobs/{jobCardId:int}/commercial-clearance")]
        [Authorize(Roles = "Admin,Supervisor,Finance")]
        public async Task<ActionResult<EquipmentReleaseDto>> ClearCommercial(int jobCardId, [FromBody] ClearCommercialReleaseRequest req)
        {
            try { return Ok(await _service.ClearCommercialReleaseAsync(jobCardId, req, CurrentUserId)); }
            catch (Exception ex) { return HandleDomainException(ex); }
        }

        [HttpPost("jobs/{jobCardId:int}/release")]
        [Authorize(Roles = "Admin,Supervisor")]
        public async Task<ActionResult<EquipmentReleaseDto>> ReleaseEquipment(int jobCardId, [FromBody] ReleaseEquipmentRequest req)
        {
            try { return Ok(await _service.ReleaseEquipmentAsync(jobCardId, req, CurrentUserId)); }
            catch (Exception ex) { return HandleDomainException(ex); }
        }
    }
}
