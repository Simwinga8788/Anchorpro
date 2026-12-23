using System.Security.Claims;
using AnchorPro.Data.Entities;
using AnchorPro.Data.Models;
using AnchorPro.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AnchorPro.Controllers
{
    /// <summary>
    /// Full Equipment & Asset Management endpoints at api/equipment.
    /// Preserves all existing CRUD/import endpoints and adds Phase 1 Dossier, Components, Meter Readings & PM endpoints.
    /// </summary>
    [Route("api/[controller]")]
    [Authorize]
    [ApiController]
    public class EquipmentController : ControllerBase
    {
        private readonly IEquipmentService _service;
        private readonly IEquipmentAssetService _assetService;

        public EquipmentController(IEquipmentService service, IEquipmentAssetService assetService)
        {
            _service = service;
            _assetService = assetService;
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

        // ── EXISTING LIST / GET / CRUD / IMPORT (100% PRESERVED) ──────────────

        /// <summary>GET /api/equipment — All equipment for the current tenant.</summary>
        [HttpGet]
        public async Task<ActionResult<List<Equipment>>> GetAll()
            => Ok(await _service.GetAllEquipmentAsync());

        /// <summary>GET /api/equipment/registry — Enriched fleet registry with PM status, spend, WIP & active job counts.</summary>
        [HttpGet("registry")]
        public async Task<ActionResult<List<EquipmentRegistryItemDto>>> GetRegistry([FromQuery] bool includeDecommissioned = false)
            => Ok(await _assetService.GetFleetRegistryAsync(includeDecommissioned));

        /// <summary>GET /api/equipment/{id}</summary>
        [HttpGet("{id:int}")]
        public async Task<ActionResult<Equipment>> GetById(int id)
        {
            var result = await _service.GetEquipmentByIdAsync(id);
            return result == null ? NotFound() : Ok(result);
        }

        /// <summary>GET /api/equipment/{id}/dossier?period=30d|90d|365d|all — Complete Equipment 360° Operational Dossier.</summary>
        [HttpGet("{id:int}/dossier")]
        public async Task<ActionResult<EquipmentDossierDto>> GetDossier(int id, [FromQuery] string period = "90d")
        {
            var result = await _assetService.GetEquipmentDossierAsync(id, period);
            return result == null ? NotFound(new { message = $"Equipment #{id} not found." }) : Ok(result);
        }

        /// <summary>GET /api/equipment/{id}/history</summary>
        [HttpGet("{id:int}/history")]
        public async Task<ActionResult<List<JobCard>>> GetHistory(int id)
        {
            var result = await _service.GetEquipmentHistoryAsync(id);
            return Ok(result);
        }

        /// <summary>POST /api/equipment — Register a new piece of equipment.</summary>
        [HttpPost]
        public async Task<ActionResult> Create([FromBody] Equipment equipment)
        {
            try
            {
                await _service.CreateEquipmentAsync(equipment, CurrentUserId);
                return CreatedAtAction(nameof(GetById), new { id = equipment.Id }, equipment);
            }
            catch (Exception ex)
            {
                return HandleDomainException(ex);
            }
        }

        /// <summary>PUT /api/equipment/{id} — Update equipment details.</summary>
        [HttpPut("{id:int}")]
        public async Task<ActionResult> Update(int id, [FromBody] Equipment equipment)
        {
            if (id != equipment.Id) return BadRequest(new { message = "ID mismatch." });
            try
            {
                await _service.UpdateEquipmentAsync(equipment, CurrentUserId);
                return NoContent();
            }
            catch (Exception ex)
            {
                return HandleDomainException(ex);
            }
        }

        /// <summary>DELETE /api/equipment/{id} — Blocked (409) when operational history exists; use Decommission.</summary>
        [HttpDelete("{id:int}")]
        [Authorize(Roles = "Admin,Supervisor")]
        public async Task<ActionResult> Delete(int id)
        {
            try
            {
                await _service.DeleteEquipmentAsync(id);
                return NoContent();
            }
            catch (Exception ex)
            {
                return HandleDomainException(ex);
            }
        }

        /// <summary>POST /api/equipment/{id}/decommission — Decommission an asset while preserving all historical records.</summary>
        [HttpPost("{id:int}/decommission")]
        [Authorize(Roles = "Admin,Supervisor")]
        public async Task<ActionResult> Decommission(int id, [FromBody] DecommissionEquipmentRequest req)
        {
            try
            {
                await _assetService.DecommissionEquipmentAsync(id, req.Reason, CurrentUserId);
                return Ok(new { message = "Equipment decommissioned and active PM plans paused." });
            }
            catch (Exception ex)
            {
                return HandleDomainException(ex);
            }
        }

        /// <summary>POST /api/equipment/{id}/reactivate — Restore a decommissioned asset to Operational status.</summary>
        [HttpPost("{id:int}/reactivate")]
        [Authorize(Roles = "Admin,Supervisor")]
        public async Task<ActionResult> Reactivate(int id)
        {
            try
            {
                await _assetService.ReactivateEquipmentAsync(id, CurrentUserId);
                return Ok(new { message = "Equipment reactivated to Operational status." });
            }
            catch (Exception ex)
            {
                return HandleDomainException(ex);
            }
        }

        // ── AUDITED METER READINGS ────────────────────────────────────────────

        [HttpGet("{id:int}/meter-readings")]
        public async Task<ActionResult<List<MeterReadingDto>>> GetMeterReadings(int id, [FromQuery] int limit = 100)
        {
            try
            {
                return Ok(await _assetService.GetMeterReadingsAsync(id, limit));
            }
            catch (Exception ex)
            {
                return HandleDomainException(ex);
            }
        }

        [HttpPost("{id:int}/meter-readings")]
        public async Task<ActionResult<MeterReadingDto>> RecordMeterReading(int id, [FromBody] RecordMeterReadingRequest req)
        {
            try
            {
                var created = await _assetService.RecordMeterReadingAsync(id, req, CurrentUserId, CurrentUserRoles);
                return Ok(created);
            }
            catch (Exception ex)
            {
                return HandleDomainException(ex);
            }
        }

        // ── COMPONENT HIERARCHY & PHYSICAL UNIT LINEAGE ───────────────────────

        [HttpGet("{id:int}/components")]
        public async Task<ActionResult<List<EquipmentComponentDto>>> GetComponents(int id)
        {
            try
            {
                return Ok(await _assetService.GetComponentsAsync(id));
            }
            catch (Exception ex)
            {
                return HandleDomainException(ex);
            }
        }

        [HttpPost("{id:int}/components")]
        [Authorize(Roles = "Admin,Supervisor,Planner")]
        public async Task<ActionResult<EquipmentComponentDto>> CreateComponent(int id, [FromBody] CreateComponentRequest req)
        {
            try
            {
                return Ok(await _assetService.CreateComponentAsync(id, req, CurrentUserId));
            }
            catch (Exception ex)
            {
                return HandleDomainException(ex);
            }
        }

        [HttpPost("{id:int}/components/seed-standard")]
        [Authorize(Roles = "Admin,Supervisor,Planner")]
        public async Task<ActionResult<List<EquipmentComponentDto>>> SeedStandardComponents(int id)
        {
            try
            {
                return Ok(await _assetService.SeedStandardComponentsAsync(id, CurrentUserId));
            }
            catch (Exception ex)
            {
                return HandleDomainException(ex);
            }
        }

        [HttpPut("{id:int}/components/{componentId:int}")]
        [Authorize(Roles = "Admin,Supervisor,Planner")]
        public async Task<ActionResult<EquipmentComponentDto>> UpdateComponent(int id, int componentId, [FromBody] UpdateComponentRequest req)
        {
            try
            {
                return Ok(await _assetService.UpdateComponentAsync(id, componentId, req, CurrentUserId));
            }
            catch (Exception ex)
            {
                return HandleDomainException(ex);
            }
        }

        [HttpPost("{id:int}/components/{componentId:int}/replace-unit")]
        [Authorize(Roles = "Admin,Supervisor,Planner")]
        public async Task<ActionResult<ComponentHistoryRecordDto>> ReplaceComponentUnit(int id, int componentId, [FromBody] ReplaceComponentUnitRequest req)
        {
            try
            {
                return Ok(await _assetService.ReplaceComponentUnitAsync(id, componentId, req, CurrentUserId));
            }
            catch (Exception ex)
            {
                return HandleDomainException(ex);
            }
        }

        [HttpGet("{id:int}/components/{componentId:int}/history")]
        public async Task<ActionResult<List<ComponentHistoryRecordDto>>> GetComponentHistory(int id, int componentId)
        {
            try
            {
                return Ok(await _assetService.GetComponentHistoryAsync(id, componentId));
            }
            catch (Exception ex)
            {
                return HandleDomainException(ex);
            }
        }

        [HttpPost("{id:int}/components/{componentId:int}/history")]
        [Authorize(Roles = "Admin,Supervisor,Planner,Technician")]
        public async Task<ActionResult<ComponentHistoryRecordDto>> LogComponentHistory(int id, int componentId, [FromBody] LogComponentHistoryRequest req)
        {
            try
            {
                return Ok(await _assetService.LogComponentHistoryAsync(id, componentId, req, CurrentUserId));
            }
            catch (Exception ex)
            {
                return HandleDomainException(ex);
            }
        }

        [HttpGet("component-units/{unitId:int}/history")]
        public async Task<ActionResult<List<ComponentHistoryRecordDto>>> GetUnitHistory(int unitId)
        {
            try
            {
                return Ok(await _assetService.GetUnitHistoryAsync(unitId));
            }
            catch (Exception ex)
            {
                return HandleDomainException(ex);
            }
        }

        // ── PREVENTIVE MAINTENANCE PLANS ──────────────────────────────────────

        [HttpGet("{id:int}/maintenance-plans")]
        public async Task<ActionResult<List<MaintenancePlanDto>>> GetMaintenancePlans(int id)
        {
            try
            {
                return Ok(await _assetService.GetMaintenancePlansAsync(id));
            }
            catch (Exception ex)
            {
                return HandleDomainException(ex);
            }
        }

        [HttpPost("{id:int}/maintenance-plans")]
        [Authorize(Roles = "Admin,Supervisor,Planner")]
        public async Task<ActionResult<MaintenancePlanDto>> CreateMaintenancePlan(int id, [FromBody] UpsertMaintenancePlanRequest req)
        {
            try
            {
                return Ok(await _assetService.CreateMaintenancePlanAsync(id, req, CurrentUserId));
            }
            catch (Exception ex)
            {
                return HandleDomainException(ex);
            }
        }

        [HttpPut("{id:int}/maintenance-plans/{planId:int}")]
        [Authorize(Roles = "Admin,Supervisor,Planner")]
        public async Task<ActionResult<MaintenancePlanDto>> UpdateMaintenancePlan(int id, int planId, [FromBody] UpsertMaintenancePlanRequest req)
        {
            try
            {
                return Ok(await _assetService.UpdateMaintenancePlanAsync(id, planId, req, CurrentUserId));
            }
            catch (Exception ex)
            {
                return HandleDomainException(ex);
            }
        }

        [HttpPatch("{id:int}/maintenance-plans/{planId:int}/toggle")]
        [Authorize(Roles = "Admin,Supervisor,Planner")]
        public async Task<ActionResult<MaintenancePlanDto>> ToggleMaintenancePlan(int id, int planId, [FromQuery] bool isActive)
        {
            try
            {
                return Ok(await _assetService.ToggleMaintenancePlanAsync(id, planId, isActive, CurrentUserId));
            }
            catch (Exception ex)
            {
                return HandleDomainException(ex);
            }
        }

        [HttpDelete("{id:int}/maintenance-plans/{planId:int}")]
        [Authorize(Roles = "Admin,Supervisor")]
        public async Task<ActionResult> DeleteMaintenancePlan(int id, int planId)
        {
            try
            {
                await _assetService.DeleteMaintenancePlanAsync(id, planId);
                return NoContent();
            }
            catch (Exception ex)
            {
                return HandleDomainException(ex);
            }
        }

        [HttpPost("maintenance-plans/{planId:int}/generate-job")]
        [Authorize(Roles = "Admin,Supervisor,Planner")]
        public async Task<ActionResult> GenerateMaintenanceJob(int planId)
        {
            try
            {
                var job = await _assetService.GenerateMaintenanceJobCardAsync(planId, CurrentUserId);
                return Ok(new
                {
                    id = job.Id,
                    jobNumber = job.JobNumber,
                    description = job.Description,
                    status = job.Status,
                    priority = job.Priority,
                    equipmentId = job.EquipmentId,
                    jobTypeId = job.JobTypeId
                });
            }
            catch (Exception ex)
            {
                return HandleDomainException(ex);
            }
        }

        // ── EXISTING BULK IMPORT ──────────────────────────────────────────────

        [HttpPost("import")]
        [Authorize(Roles = "Admin,Supervisor,Planner")]
        public async Task<ActionResult> Import(Microsoft.AspNetCore.Http.IFormFile file)
        {
            if (file == null || file.Length == 0)
            {
                return BadRequest(new { message = "No file uploaded." });
            }

            try
            {
                string csvContent;
                var fileExtension = System.IO.Path.GetExtension(file.FileName).ToLower();

                if (fileExtension == ".xlsx")
                {
                    using var workbook = new ClosedXML.Excel.XLWorkbook(file.OpenReadStream());
                    var worksheet = workbook.Worksheets.First();
                    var lastCol = worksheet.LastColumnUsed()?.ColumnNumber() ?? 10;
                    var rows = worksheet.RowsUsed();
                    var csvBuilder = new System.Text.StringBuilder();

                    foreach (var row in rows)
                    {
                        var rowValues = new List<string>();
                        for (int col = 1; col <= lastCol; col++)
                        {
                            var cellValue = row.Cell(col).Value.ToString() ?? "";
                            if (cellValue.Contains(",") || cellValue.Contains("\"") || cellValue.Contains("\n") || cellValue.Contains("\r") || cellValue.Contains(";"))
                            {
                                cellValue = $"\"{cellValue.Replace("\"", "\"\"")}\"";
                            }
                            rowValues.Add(cellValue);
                        }
                        csvBuilder.AppendLine(string.Join(",", rowValues));
                    }
                    csvContent = csvBuilder.ToString();
                }
                else
                {
                    using var reader = new System.IO.StreamReader(file.OpenReadStream());
                    csvContent = await reader.ReadToEndAsync();
                }

                var result = await _service.ImportEquipmentFromCsvAsync(csvContent, CurrentUserId);
                return Ok(new { message = result });
            }
            catch (Exception ex)
            {
                var msg = ex.InnerException != null ? $"{ex.Message} -> {ex.InnerException.Message}" : ex.Message;
                return BadRequest(new { message = msg });
            }
        }
    }
}
