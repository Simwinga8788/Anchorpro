using AnchorPro.Data.Entities;
using AnchorPro.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AnchorPro.Controllers
{
    [Route("api/[controller]")]
    [Authorize]
    [ApiController]
    public class JobTasksController : ControllerBase
    {
        private readonly IJobTaskService _taskService;

        public JobTasksController(IJobTaskService taskService)
        {
            _taskService = taskService;
        }

        [HttpGet("job/{jobId}")]
        public async Task<ActionResult<List<JobTask>>> GetByJobId(int jobId)
        {
            var result = await _taskService.GetTasksForJobCardAsync(jobId);
            return Ok(result);
        }

        /// <summary>
        /// GET /api/jobtasks/labour-log?days=30 — Task-level technician workshop labour log
        /// including start/end times, paused/resumed intervals, logged duration, and task status.
        /// </summary>
        [HttpGet("labour-log")]
        public async Task<ActionResult<List<LabourTimeEntryDto>>> GetLabourLog([FromQuery] int days = 30)
        {
            var result = await _taskService.GetLabourTimeLogsAsync(days);
            return Ok(result);
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<JobTask>> GetById(int id)
        {
            var result = await _taskService.GetTaskByIdAsync(id);
            if (result == null)
            {
                return NotFound();
            }
            return Ok(result);
        }

        [HttpPost]
        public async Task<ActionResult> Create([FromBody] JobTask task)
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "API_User";
            await _taskService.CreateTaskAsync(task, userId);
            return CreatedAtAction(nameof(GetById), new { id = task.Id }, task);
        }

        [HttpPut("{id}")]
        public async Task<ActionResult> Update(int id, [FromBody] JobTask task)
        {
            if (id != task.Id)
            {
                return BadRequest("ID mismatch");
            }
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "API_User";
            await _taskService.UpdateTaskAsync(task, userId);
            return NoContent();
        }

        [HttpPost("{id}/complete")]
        public async Task<ActionResult> Complete(int id, [FromQuery] bool isCompleted = true)
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "API_User";
            try
            {
                await _taskService.CompleteTaskAsync(id, userId, isCompleted);
                return NoContent();
            }
            catch (AnchorPro.Data.Models.ConflictDomainException ex)
            {
                return Conflict(new { message = ex.Message });
            }
        }

        [HttpDelete("{id}")]
        public async Task<ActionResult> Delete(int id)
        {
            await _taskService.DeleteTaskAsync(id);
            return NoContent();
        }

        public class UpdatePhotoRequest
        {
            public string? PhotoPath { get; set; }
        }

        [HttpPatch("{id}/photo")]
        public async Task<ActionResult> UpdatePhoto(int id, [FromBody] UpdatePhotoRequest req)
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "API_User";
            var task = await _taskService.GetTaskByIdAsync(id);
            if (task == null)
            {
                return NotFound();
            }
            await _taskService.UpdateTaskPhotoAsync(id, req.PhotoPath, userId);
            return NoContent();
        }
    }
}
