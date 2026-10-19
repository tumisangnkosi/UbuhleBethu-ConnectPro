using System;
using System.Collections.Generic;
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
    public class CheckInRequestDto
    {
        public Guid ProjectId { get; set; }
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }
    }

    public class CheckOutRequestDto
    {
        public int AttendanceId { get; set; }
    }

    public class ApprovalRequestDto
    {
        public bool Approved { get; set; }
    }

    public class AttendanceRecordDto
    {
        public int Id { get; set; }
        public string WorkerName { get; set; } = string.Empty;
        public string Date { get; set; } = string.Empty;
        public bool IsPresent { get; set; }
        public double DailyRate { get; set; }
        public string CheckInTime { get; set; } = "Not Started";
        public string CheckOutTime { get; set; } = "Not Finished";
    }

    [ApiController]
    [IgnoreAntiforgeryToken]
    [Route("api/v1/attendance")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public class AttendanceApiController : ControllerBase
    {
        private readonly ApplicationDbContext _db;

        public AttendanceApiController(ApplicationDbContext db)
        {
            _db = db;
        }

        [HttpPost("check-in")]
        public async Task<IActionResult> CheckIn([FromBody] CheckInRequestDto req)
        {
            var user = await _db.Users.FirstOrDefaultAsync(u => u.UserName == User.Identity.Name);
            if (user == null) return Unauthorized();

            var att = new AttendanceRecord
            {
                UserId = user.Id,
                ProjectId = req.ProjectId,
                CheckInTime = DateTime.UtcNow,
                CheckInLatitude = req.Latitude,
                CheckInLongitude = req.Longitude,
                IsApproved = false
            };

            _db.AttendanceRecords.Add(att);
            await _db.SaveChangesAsync();

            return Ok(MapToDto(att, user));
        }

        [HttpPost("check-out")]
        public async Task<IActionResult> CheckOut([FromBody] CheckOutRequestDto req)
        {
            var att = await _db.AttendanceRecords.Include(a => a.User).FirstOrDefaultAsync(a => a.Id == req.AttendanceId);
            if (att == null) return NotFound();

            var currentUserName = User.Identity?.Name;
            var currentUser = await _db.Users.FirstOrDefaultAsync(u => u.UserName == currentUserName);
            if (currentUser == null) return Unauthorized();

            bool isManagerOrAdmin = User.IsInRole("SiteManager") || User.IsInRole("Manager") || User.IsInRole("Admin") || User.IsInRole("SystemAdmin");
            if (att.UserId != currentUser.Id && !isManagerOrAdmin)
            {
                return Forbid();
            }

            att.CheckOutTime = DateTime.UtcNow;
            await _db.SaveChangesAsync();

            return Ok(MapToDto(att, att.User!));
        }

        [HttpGet("")]
        public async Task<IActionResult> ListForProject([FromQuery] string projectId, [FromQuery] string? date)
        {
            if (!Guid.TryParse(projectId, out var projectGuid))
                return BadRequest(new { error = "Invalid projectId format." });

            var parsedDate = DateTime.TryParse(date, out var d) ? d.Date : DateTime.UtcNow.Date;
            var startOfDayUtc = DateTime.SpecifyKind(parsedDate, DateTimeKind.Utc);
            var endOfDayUtc = startOfDayUtc.AddDays(1);

            var records = await _db.AttendanceRecords
                .Include(a => a.User)
                .Where(a => a.ProjectId == projectGuid && a.CheckInTime >= startOfDayUtc && a.CheckInTime < endOfDayUtc)
                .ToListAsync();

            return Ok(records.Select(r => MapToDto(r, r.User!)));
        }

        [HttpPut("{id}/approval")]
        [Authorize(Roles = "SiteManager,Manager,Admin,SystemAdmin")]
        public async Task<IActionResult> Approve(int id, [FromBody] ApprovalRequestDto req)
        {
            if (!User.IsInRole("SiteManager") && !User.IsInRole("Manager") && !User.IsInRole("Admin") && !User.IsInRole("SystemAdmin"))
            {
                return Forbid();
            }

            var att = await _db.AttendanceRecords.FindAsync(id);
            if (att == null) return NotFound();

            att.IsApproved = req.Approved;
            await _db.SaveChangesAsync();
            return Ok();
        }

        private static AttendanceRecordDto MapToDto(AttendanceRecord att, ApplicationUser user)
        {
            return new AttendanceRecordDto
            {
                Id = att.Id,
                WorkerName = user.UserName ?? "Unknown",
                Date = att.CheckInTime.ToString("yyyy-MM-dd"),
                IsPresent = true,
                DailyRate = 500.00, // Placeholder
                CheckInTime = att.CheckInTime.ToString("HH:mm"),
                CheckOutTime = att.CheckOutTime?.ToString("HH:mm") ?? "Not Finished"
            };
        }
    }
}
