using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UbuhlebethuConnectPro.Core.Models;
using UbuhlebethuConnectPro.WebApp.Models;
using UbuhlebethuConnectPro.WebApp.Data;

namespace UbuhlebethuConnectPro.Api.Controllers.Api
{
    public class AssignedTaskDto
    {
        public string Id { get; set; } = string.Empty;
        public string ProjectId { get; set; } = string.Empty;
        public string TaskTitle { get; set; } = string.Empty;
        public string AssignedWorker { get; set; } = string.Empty;
        public bool IsCompleted { get; set; } = false;
    }

    [ApiController]
    [IgnoreAntiforgeryToken]
    [Route("api/v1/tasks")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public class TasksApiController : ControllerBase
    {
        private readonly ApplicationDbContext _db;

        public TasksApiController(ApplicationDbContext db)
        {
            _db = db;
        }

        [HttpGet("")]
        public async Task<IActionResult> GetTasks([FromQuery] string? projectId)
        {
            var query = _db.AssignedWorkTasks.AsQueryable();
            if (!string.IsNullOrWhiteSpace(projectId))
            {
                query = query.Where(t => t.ProjectId == projectId);
            }

            var list = await query.OrderByDescending(t => t.AssignedAt).ToListAsync();
            return Ok(list.Select(t => new AssignedTaskDto
            {
                Id = t.Id.ToString(),
                ProjectId = t.ProjectId,
                TaskTitle = t.TaskTitle,
                AssignedWorker = t.AssignedWorker,
                IsCompleted = t.IsCompleted
            }));
        }

        [HttpPost("")]
        public async Task<IActionResult> AssignTask([FromBody] AssignedTaskDto dto)
        {
            var task = new AssignedWorkTask
            {
                Id = Guid.TryParse(dto.Id, out var parsedId) ? parsedId : Guid.NewGuid(),
                ProjectId = dto.ProjectId ?? "",
                TaskTitle = dto.TaskTitle,
                AssignedWorker = dto.AssignedWorker,
                IsCompleted = dto.IsCompleted,
                AssignedAt = DateTime.UtcNow
            };

            _db.AssignedWorkTasks.Add(task);
            await _db.SaveChangesAsync();

            return Ok(new AssignedTaskDto
            {
                Id = task.Id.ToString(),
                ProjectId = task.ProjectId,
                TaskTitle = task.TaskTitle,
                AssignedWorker = task.AssignedWorker,
                IsCompleted = task.IsCompleted
            });
        }

        [HttpPut("{id}/complete")]
        public async Task<IActionResult> CompleteTask(string id)
        {
            if (!Guid.TryParse(id, out var taskGuid)) return BadRequest();

            var task = await _db.AssignedWorkTasks.FindAsync(taskGuid);
            if (task == null) return NotFound();

            task.IsCompleted = true;
            await _db.SaveChangesAsync();

            return Ok(new AssignedTaskDto
            {
                Id = task.Id.ToString(),
                ProjectId = task.ProjectId,
                TaskTitle = task.TaskTitle,
                AssignedWorker = task.AssignedWorker,
                IsCompleted = task.IsCompleted
            });
        }
    }
}
