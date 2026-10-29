using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UbuhlebethuConnectPro.Core.Models;
using UbuhlebethuConnectPro.WebApp.Data;

namespace UbuhlebethuConnectPro.Api.Controllers.Api
{
    public class TicketRequest
    {
        public string Subject { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
    }

    [ApiController]
    [IgnoreAntiforgeryToken]
    [Route("api/v1/support/tickets")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public class SupportTicketsApiController : ControllerBase
    {
        private readonly ApplicationDbContext _db;
        public SupportTicketsApiController(ApplicationDbContext db) => _db = db;

        [HttpGet]
        public async Task<IActionResult> List()
        {
            var isStaff = User.IsInRole("Admin") || User.IsInRole("Manager") || User.IsInRole("Management") || User.IsInRole("Office") || User.IsInRole("Executive");
            var query = _db.SupportTickets.AsNoTracking();
            if (!isStaff) query = query.Where(t => t.CreatedBy == User.Identity!.Name);
            return Ok(await query.OrderByDescending(t => t.CreatedAt).ToListAsync());
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] TicketRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.Subject) || string.IsNullOrWhiteSpace(request.Description))
                return BadRequest(new { error = "Subject and description are required." });
            if (request.Subject.Length > 160 || request.Description.Length > 4000)
                return BadRequest(new { error = "Subject or description is too long." });
            var ticket = new SupportTicket
            {
                CreatedBy = User.Identity?.Name ?? string.Empty,
                Subject = request.Subject.Trim(),
                Description = request.Description.Trim()
            };
            _db.SupportTickets.Add(ticket);
            await _db.SaveChangesAsync();
            return Ok(ticket);
        }

        [HttpPut("{id:guid}/status")]
        [Authorize(Roles = "Admin,Manager,Management,Office,Executive")]
        public async Task<IActionResult> UpdateStatus(Guid id, [FromBody] TicketStatusRequest request)
        {
            if (request == null || !new[] { "Open", "In Progress", "Resolved", "Closed" }.Contains(request.Status))
                return BadRequest(new { error = "Invalid ticket status." });
            var ticket = await _db.SupportTickets.FindAsync(id);
            if (ticket == null) return NotFound();
            ticket.Status = request.Status;
            ticket.Response = request.Response?.Trim();
            ticket.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            return Ok(ticket);
        }
    }

    public class TicketStatusRequest
    {
        public string Status { get; set; } = string.Empty;
        public string? Response { get; set; }
    }
}
