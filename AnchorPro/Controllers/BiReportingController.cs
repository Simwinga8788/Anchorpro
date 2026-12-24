using AnchorPro.Data.Models;
using AnchorPro.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AnchorPro.Controllers
{
    /// <summary>
    /// Phase 5 Enterprise Global Search (Ctrl+K) & Unified 5-Suite Business Intelligence Reporting Hub.
    /// </summary>
    [Authorize]
    [ApiController]
    public class BiReportingController : ControllerBase
    {
        private readonly IBiReportingService _service;

        public BiReportingController(IBiReportingService service)
        {
            _service = service;
        }

        [HttpGet("api/search")]
        public async Task<ActionResult<GlobalSearchResponseDto>> Search([FromQuery] string q = "")
            => Ok(await _service.SearchAsync(q));

        [HttpGet("api/bi/reports")]
        [Authorize(Roles = "Admin,Supervisor,Planner,Finance,HR")]
        public async Task<ActionResult<BiSuiteReportDto>> GetSuiteReport(
            [FromQuery] string suite = "production",
            [FromQuery] DateTime? from = null,
            [FromQuery] DateTime? to = null,
            [FromQuery] int? customerId = null,
            [FromQuery] int? equipmentId = null,
            [FromQuery] string? technicianId = null,
            [FromQuery] int? jobCategory = null,
            [FromQuery] int? status = null)
        {
            var filter = new BiReportFilter
            {
                From = from,
                To = to,
                CustomerId = customerId,
                EquipmentId = equipmentId,
                TechnicianId = technicianId,
                JobCategory = jobCategory,
                Status = status
            };
            return Ok(await _service.GetSuiteReportAsync(suite, filter));
        }

        [HttpGet("api/bi/reports/export-csv")]
        [Authorize(Roles = "Admin,Supervisor,Planner,Finance,HR")]
        public async Task<IActionResult> ExportSuiteCsv(
            [FromQuery] string suite = "production",
            [FromQuery] DateTime? from = null,
            [FromQuery] DateTime? to = null,
            [FromQuery] int? customerId = null,
            [FromQuery] int? equipmentId = null,
            [FromQuery] string? technicianId = null,
            [FromQuery] int? jobCategory = null,
            [FromQuery] int? status = null)
        {
            var filter = new BiReportFilter
            {
                From = from,
                To = to,
                CustomerId = customerId,
                EquipmentId = equipmentId,
                TechnicianId = technicianId,
                JobCategory = jobCategory,
                Status = status
            };
            var bytes = await _service.ExportSuiteCsvAsync(suite, filter);
            return File(bytes, "text/csv", $"anchorpro-{suite}-report-{DateTime.UtcNow:yyyyMMdd}.csv");
        }
    }
}
