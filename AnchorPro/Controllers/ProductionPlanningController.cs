using System.Security.Claims;
using AnchorPro.Data.Models;
using AnchorPro.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AnchorPro.Controllers
{
    /// <summary>
    /// Phase 4 Workshop Production Planning & Capacity Control APIs:
    /// Multi-view Planning Overview, Conflict Detection, Bay & Technician Capacity,
    /// Schedule Revision Audit Trail, Skills & Work Shift Management.
    /// </summary>
    [Route("api/planning")]
    [Authorize]
    [ApiController]
    public class ProductionPlanningController : ControllerBase
    {
        private readonly IProductionPlanningService _service;

        public ProductionPlanningController(IProductionPlanningService service)
        {
            _service = service;
        }

        private string CurrentUserId => User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "API_User";

        private ActionResult HandleError(Exception ex) => ex switch
        {
            KeyNotFoundException => NotFound(new { message = ex.Message }),
            ForbiddenDomainException => StatusCode(403, new { message = ex.Message }),
            ConflictDomainException ce => Conflict(new { message = ce.Message, details = ce.Details }),
            ArgumentException => BadRequest(new { message = ex.Message }),
            InvalidOperationException => BadRequest(new { message = ex.Message }),
            _ => StatusCode(500, new { message = ex.Message })
        };

        [HttpGet("overview")]
        public async Task<ActionResult<ProductionPlanningOverviewDto>> GetOverview(
            [FromQuery] DateTime? from = null, [FromQuery] DateTime? to = null)
            => Ok(await _service.GetPlanningOverviewAsync(from, to));

        [HttpPost("jobs/{jobCardId:int}/reschedule")]
        [Authorize(Roles = "Admin,Supervisor,Planner")]
        public async Task<ActionResult<PlannedJobDto>> RescheduleJob(int jobCardId, [FromBody] RescheduleJobRequest req)
        {
            try { return Ok(await _service.RescheduleJobAsync(jobCardId, req, CurrentUserId)); }
            catch (Exception ex) { return HandleError(ex); }
        }

        [HttpGet("jobs/{jobCardId:int}/revisions")]
        public async Task<ActionResult<List<ScheduleRevisionDto>>> GetRevisions(int jobCardId)
        {
            try { return Ok(await _service.GetJobScheduleRevisionsAsync(jobCardId)); }
            catch (Exception ex) { return HandleError(ex); }
        }

        [HttpGet("skills")]
        public async Task<ActionResult<List<TechnicianSkillDto>>> GetSkills()
            => Ok(await _service.GetSkillsAsync());

        [HttpPost("skills")]
        [Authorize(Roles = "Admin,Supervisor,Planner,HR")]
        public async Task<ActionResult<TechnicianSkillDto>> UpsertSkill([FromBody] UpsertTechnicianSkillRequest req)
        {
            try { return Ok(await _service.AddOrUpdateSkillAsync(req, CurrentUserId)); }
            catch (Exception ex) { return HandleError(ex); }
        }

        [HttpDelete("skills/{skillId:int}")]
        [Authorize(Roles = "Admin,Supervisor,Planner,HR")]
        public async Task<ActionResult> DeleteSkill(int skillId)
        {
            try
            {
                await _service.DeleteSkillAsync(skillId, CurrentUserId);
                return NoContent();
            }
            catch (Exception ex) { return HandleError(ex); }
        }

        [HttpPut("shifts")]
        [Authorize(Roles = "Admin,Supervisor,Planner,HR")]
        public async Task<ActionResult<TechnicianCapacityRowDto>> UpsertShift([FromBody] UpsertWorkShiftRequest req)
        {
            try { return Ok(await _service.UpsertShiftScheduleAsync(req, CurrentUserId)); }
            catch (Exception ex) { return HandleError(ex); }
        }
    }
}
