using AnchorPro.Data.Entities;
using AnchorPro.Data;
using AnchorPro.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AnchorPro.Controllers
{
    [Route("api/[controller]")]
    [Authorize]
    [ApiController]
    public class ReferenceDataController : ControllerBase
    {
        private readonly IReferenceDataService _refService;

        public ReferenceDataController(IReferenceDataService refService)
        {
            _refService = refService;
        }

        [HttpGet("jobtypes")]
        public async Task<ActionResult<List<JobType>>> GetJobTypes()
        {
            return Ok(await _refService.GetJobTypesAsync());
        }

        [HttpGet("downtimecategories")]
        public async Task<ActionResult<List<DowntimeCategory>>> GetDowntimeCategories()
        {
            return Ok(await _refService.GetDowntimeCategoriesAsync());
        }

        [HttpGet("equipment")]
        public async Task<ActionResult<List<Equipment>>> GetEquipment()
        {
            return Ok(await _refService.GetEquipmentAsync());
        }

        [HttpGet("customers")]
        public async Task<ActionResult<List<Customer>>> GetCustomers()
        {
            return Ok(await _refService.GetCustomersAsync());
        }

        [HttpGet("contracts")]
        public async Task<ActionResult<List<Contract>>> GetContracts()
        {
            return Ok(await _refService.GetContractsAsync());
        }

        [HttpGet("technicians")]
        public async Task<ActionResult> GetTechnicians()
        {
            // Returns a safe DTO — never expose the full ApplicationUser (password hashes, security stamps etc.)
            var technicians = await _refService.GetTechniciansAsync();
            var result = technicians.Select(t => new
            {
                t.Id,
                t.FirstName,
                t.LastName,
                t.Email,
                t.EmployeeNumber,
                t.DepartmentId,
                t.HourlyRate
            });
            return Ok(result);
        }

        [HttpPost("jobtypes")]
        [Authorize(Roles = "Admin,Supervisor,Planner")]
        public async Task<ActionResult> CreateJobType([FromBody] JobType item)
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "API_User";
            await _refService.CreateJobTypeAsync(item, userId);
            return Ok(item);
        }

        [HttpPut("jobtypes/{id:int}")]
        [Authorize(Roles = "Admin")]
        public async Task<ActionResult> UpdateJobType(int id, [FromBody] AnchorPro.Data.Models.UpdateJobTypeRequest req)
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "API_User";
            try
            {
                var updated = await _refService.UpdateJobTypeAsync(id, req, userId);
                return updated == null ? NotFound(new { message = $"Job type #{id} not found." }) : Ok(updated);
            }
            catch (UnauthorizedAccessException ex)
            {
                return StatusCode(403, new { message = ex.Message });
            }
        }

        [HttpPost("downtimecategories")]
        public async Task<ActionResult> CreateDowntimeCategory([FromBody] DowntimeCategory item)
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "API_User";
            await _refService.CreateDowntimeCategoryAsync(item, userId);
            return Ok(item);
        }

        [HttpDelete("jobtypes/{id}")]
        public async Task<ActionResult> DeleteJobType(int id)
        {
            await _refService.DeleteJobTypeAsync(id);
            return NoContent();
        }

        [HttpDelete("downtimecategories/{id}")]
        public async Task<ActionResult> DeleteDowntimeCategory(int id)
        {
            await _refService.DeleteDowntimeCategoryAsync(id);
            return NoContent();
        }
    }
}
