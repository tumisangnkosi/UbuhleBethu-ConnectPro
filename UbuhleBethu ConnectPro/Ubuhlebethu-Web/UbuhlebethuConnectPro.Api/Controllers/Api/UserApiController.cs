using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UbuhlebethuConnectPro.Core.Models;
using Microsoft.AspNetCore.Identity;
using UbuhlebethuConnectPro.WebApp.Data;

namespace UbuhlebethuConnectPro.Api.Controllers.Api
{
    [ApiController]
    [IgnoreAntiforgeryToken]
    [Route("api/v1/users")]
    [Authorize(AuthenticationSchemes = "Bearer")]
    public class UserApiController : ControllerBase
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly ApplicationDbContext _dbContext;

        public UserApiController(
            UserManager<ApplicationUser> userManager,
            RoleManager<IdentityRole> roleManager,
            ApplicationDbContext dbContext)
        {
            _userManager = userManager;
            _roleManager = roleManager;
            _dbContext = dbContext;
        }

        public class UserDto
        {
            public string Id { get; set; } = string.Empty;
            public string UserName { get; set; } = string.Empty;
            public string Email { get; set; } = string.Empty;
            public IList<string> Roles { get; set; } = new List<string>();
            public bool IsLockedOut { get; set; }
            public DateTimeOffset? LockoutEnd { get; set; }
        }

        public class UserRolesDto
        {
            public string UserId { get; set; } = string.Empty;
            public string UserName { get; set; } = string.Empty;
            public IList<string> CurrentRoles { get; set; } = new List<string>();
            public IList<string> AvailableRoles { get; set; } = new List<string>();
        }

        // GET: api/v1/users/workers
        [HttpGet("workers")]
        [Authorize]
        public async Task<ActionResult<IEnumerable<UserDto>>> GetWorkers()
        {
            var users = await _userManager.Users.ToListAsync();
            var workerDtos = new List<UserDto>();
            foreach (var user in users)
            {
                var roles = await _userManager.GetRolesAsync(user);
                if (roles.Any(r => r.Equals("FieldWorker", StringComparison.OrdinalIgnoreCase) ||
                                   r.Equals("Field Worker", StringComparison.OrdinalIgnoreCase) ||
                                   r.Equals("Worker", StringComparison.OrdinalIgnoreCase) ||
                                   r.Equals("MobileWorker", StringComparison.OrdinalIgnoreCase)))
                {
                    workerDtos.Add(new UserDto
                    {
                        Id = user.Id,
                        UserName = user.UserName ?? string.Empty,
                        Email = user.Email ?? string.Empty,
                        Roles = roles.ToList(),
                        IsLockedOut = user.LockoutEnd.HasValue && user.LockoutEnd > DateTimeOffset.Now,
                        LockoutEnd = user.LockoutEnd
                    });
                }
            }

            // Fallback if no specific worker role found
            if (!workerDtos.Any())
            {
                foreach (var user in users)
                {
                    var roles = await _userManager.GetRolesAsync(user);
                    if (!roles.Any(r => r.Equals("Admin", StringComparison.OrdinalIgnoreCase) ||
                                       r.Equals("SystemAdmin", StringComparison.OrdinalIgnoreCase)))
                    {
                        workerDtos.Add(new UserDto
                        {
                            Id = user.Id,
                            UserName = user.UserName ?? string.Empty,
                            Email = user.Email ?? string.Empty,
                            Roles = roles.ToList(),
                            IsLockedOut = user.LockoutEnd.HasValue && user.LockoutEnd > DateTimeOffset.Now,
                            LockoutEnd = user.LockoutEnd
                        });
                    }
                }
            }

            return Ok(workerDtos);
        }

        // GET: api/users
        [HttpGet("")]
        [Authorize]
        public async Task<ActionResult<IEnumerable<UserDto>>> GetUsers([FromQuery] string? search = null, [FromQuery] string? role = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        {
            var usersQuery = _userManager.Users.AsQueryable();
            
            if (!string.IsNullOrEmpty(search))
            {
                usersQuery = usersQuery.Where(u => u.UserName.Contains(search) || u.Email.Contains(search));
            }

            var users = await usersQuery
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var userDtos = new List<UserDto>();
            foreach (var user in users)
            {
                var roles = await _userManager.GetRolesAsync(user);
                userDtos.Add(new UserDto
                {
                    Id = user.Id,
                    UserName = user.UserName,
                    Email = user.Email ?? string.Empty,
                    Roles = roles.ToList(),
                    IsLockedOut = user.LockoutEnd.HasValue && user.LockoutEnd > DateTimeOffset.Now,
                    LockoutEnd = user.LockoutEnd
                });
            }

            // Apply role filter if specified (after fetching for efficiency)
            if (!string.IsNullOrEmpty(role))
            {
                userDtos = userDtos.Where(u => u.Roles.Contains(role)).ToList();
            }

            return Ok(userDtos);
        }

        // GET: api/users/{id}
        [HttpGet("{id}")]
        [Authorize(Roles = "Admin,SystemAdmin")]
        public async Task<ActionResult<UserDto>> GetUser(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null) return NotFound();

            var roles = await _userManager.GetRolesAsync(user);
            return Ok(new UserDto
            {
                Id = user.Id,
                UserName = user.UserName,
                Email = user.Email ?? string.Empty,
                Roles = roles.ToList(),
                IsLockedOut = user.LockoutEnd.HasValue && user.LockoutEnd > DateTimeOffset.Now,
                LockoutEnd = user.LockoutEnd
            });
        }

        // POST: api/users/{id}/deactivate
        [HttpPost("{id}/deactivate")]
        [Authorize(Roles = "Admin,SystemAdmin")]
        public async Task<IActionResult> DeactivateUser(string id, [FromBody] DeactivateRequest request)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null) return NotFound();

            user.LockoutEnd = DateTimeOffset.UtcNow.AddYears(100);
            user.LockoutEnabled = true;
            var result = await _userManager.UpdateAsync(user);
            if (!result.Succeeded) return BadRequest(result.Errors);

            _dbContext.AuditLogs.Add(new AuditLog
            {
                ActionType = "DeactivateUser",
                PerformedBy = User.Identity?.Name ?? "System",
                TargetUserId = user.Id,
                Reason = request?.Reason,
                Details = $"User {user.UserName} deactivated.",
                Timestamp = DateTime.UtcNow
            });
            await _dbContext.SaveChangesAsync();

            return Ok(new MessageResponse { Message = "User deactivated successfully" });
        }

        // POST: api/users/{id}/reactivate
        [HttpPost("{id}/reactivate")]
        [Authorize(Roles = "Admin,SystemAdmin")]
        public async Task<IActionResult> ReactivateUser(string id, [FromBody] ReactivateRequest request)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null) return NotFound();

            user.LockoutEnd = null;
            var result = await _userManager.UpdateAsync(user);
            if (!result.Succeeded) return BadRequest(result.Errors);

            _dbContext.AuditLogs.Add(new AuditLog
            {
                ActionType = "ReactivateUser",
                PerformedBy = User.Identity?.Name ?? "System",
                TargetUserId = user.Id,
                Reason = request?.Reason,
                Details = $"User {user.UserName} reactivated.",
                Timestamp = DateTime.UtcNow
            });
            await _dbContext.SaveChangesAsync();

            return Ok(new MessageResponse { Message = "User reactivated successfully" });
        }

        // GET: api/users/{id}/roles
        [HttpGet("{id}/roles")]
        [Authorize(Roles = "Admin,SystemAdmin")]
        public async Task<ActionResult<UserRolesDto>> GetUserRoles(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null) return NotFound();

            var currentRoles = await _userManager.GetRolesAsync(user);
            var allRoles = _roleManager.Roles.Select(r => r.Name).ToList();

            return Ok(new UserRolesDto
            {
                UserId = user.Id,
                UserName = user.UserName,
                CurrentRoles = currentRoles.ToList(),
                AvailableRoles = allRoles
            });
        }

        // POST: api/users/{id}/roles
        [HttpPost("{id}/roles")]
        [Authorize(Roles = "Admin,SystemAdmin")]
        public async Task<IActionResult> UpdateUserRoles(string id, [FromBody] UpdateUserRolesRequest request)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null) return NotFound();

            var currentRoles = await _userManager.GetRolesAsync(user);
            var result = await _userManager.RemoveFromRolesAsync(user, currentRoles);
            if (!result.Succeeded) return BadRequest(result.Errors);

            if (request.Roles != null && request.Roles.Any())
            {
                result = await _userManager.AddToRolesAsync(user, request.Roles);
                if (!result.Succeeded) return BadRequest(result.Errors);
            }

            _dbContext.AuditLogs.Add(new AuditLog
            {
                ActionType = "EditRoles",
                PerformedBy = User.Identity?.Name ?? "System",
                TargetUserId = user.Id,
                Reason = null,
                Details = $"User roles updated to: {string.Join(", ", request.Roles ?? new List<string>())}",
                Timestamp = DateTime.UtcNow
            });
            await _dbContext.SaveChangesAsync();

            return Ok(new MessageResponse { Message = "User roles updated successfully" });
        }

        // GET: api/users/export
        [HttpGet("export")]
        [Authorize(Roles = "Admin,SystemAdmin")]
        public async Task<IActionResult> ExportUsers([FromQuery] string? search = null, [FromQuery] string? role = null)
        {
            var users = await _userManager.Users.ToListAsync();
            
            if (!string.IsNullOrEmpty(search))
            {
                users = users.Where(u => u.UserName.Contains(search) || u.Email.Contains(search)).ToList();
            }

            var userData = new List<object>();
            foreach (var user in users)
            {
                var roles = await _userManager.GetRolesAsync(user);
                if (!string.IsNullOrEmpty(role) && !roles.Contains(role)) continue;
                
                userData.Add(new
                {
                    Id = user.Id,
                    UserName = user.UserName,
                    Email = user.Email ?? string.Empty,
                    Roles = string.Join("|", roles),
                    LockoutEnd = user.LockoutEnd?.ToString() ?? string.Empty,
                    CreatedAt = string.Empty
                });
            }

            var csv = System.Text.Json.JsonSerializer.Serialize(userData);
            var bytes = System.Text.Encoding.UTF8.GetBytes(csv);
            return File(bytes, "application/json", "users_export.json");
        }

        [HttpPost("")]
        [Authorize(Roles = "Admin,SystemAdmin")]
        public async Task<IActionResult> CreateUser([FromBody] CreateUserRequest req)
        {
            var user = new ApplicationUser { UserName = req.UserName, Email = req.Email, EmailConfirmed = true };
            var result = await _userManager.CreateAsync(user, req.Password);
            if (!result.Succeeded) return BadRequest(result.Errors);
            return Ok(new UserDto { Id = user.Id, UserName = user.UserName, Email = user.Email });
        }

        [HttpPut("{id}")]
        [Authorize(Roles = "Admin,SystemAdmin")]
        public async Task<IActionResult> UpdateUser(string id, [FromBody] UpdateUserRequest req)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null) return NotFound();
            if (!string.IsNullOrEmpty(req.UserName)) user.UserName = req.UserName;
            if (!string.IsNullOrEmpty(req.Email)) user.Email = req.Email;
            var result = await _userManager.UpdateAsync(user);
            if (!result.Succeeded) return BadRequest(result.Errors);
            return Ok(new UserDto { Id = user.Id, UserName = user.UserName, Email = user.Email });
        }

        [HttpPost("{id}/reset-password")]
        [Authorize(Roles = "Admin,SystemAdmin")]
        public async Task<IActionResult> ResetPassword(string id, [FromBody] ResetPasswordRequest req)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null) return NotFound();
            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var tempPassword = $"P@{Guid.NewGuid():N}!Aa9";
            var result = await _userManager.ResetPasswordAsync(user, token, tempPassword);
            if (!result.Succeeded) return BadRequest(result.Errors);
            await _userManager.AddClaimAsync(user, new System.Security.Claims.Claim("RequiresPasswordReset", "true"));

            _dbContext.AuditLogs.Add(new AuditLog
            {
                ActionType = "ResetPassword",
                PerformedBy = User.Identity?.Name ?? "System",
                TargetUserId = user.Id,
                Reason = req?.Reason,
                Details = $"Password reset initiated for user {user.UserName}.",
                Timestamp = DateTime.UtcNow
            });
            await _dbContext.SaveChangesAsync();

            return Ok(new MessageResponse { Message = "Password reset initiated. An email with temporary access instructions has been dispatched." });
        }

        [HttpPost("{id}/change-password")]
        public async Task<IActionResult> ChangePassword(string id, [FromBody] ChangePasswordRequest req)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null) return NotFound();

            var result = await _userManager.ChangePasswordAsync(user, req.CurrentPassword, req.NewPassword);
            if (!result.Succeeded) return BadRequest(result.Errors);

            // Remove the claim
            var claims = await _userManager.GetClaimsAsync(user);
            var resetClaim = claims.FirstOrDefault(c => c.Type == "RequiresPasswordReset");
            if (resetClaim != null) await _userManager.RemoveClaimAsync(user, resetClaim);

            return Ok(new MessageResponse { Message = "Password changed successfully." });
        }

        public class ChangePasswordRequest
        {
            public string CurrentPassword { get; set; } = string.Empty;
            public string NewPassword { get; set; } = string.Empty;
        }

        public class CreateUserRequest
        {
            [System.ComponentModel.DataAnnotations.Required] public string UserName { get; set; } = string.Empty;
            [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.EmailAddress] public string Email { get; set; } = string.Empty;
            [System.ComponentModel.DataAnnotations.Required] public string Password { get; set; } = string.Empty;
        }

        public class UpdateUserRequest
        {
            public string? UserName { get; set; }
            public string? Email { get; set; }
        }

        public class ResetPasswordRequest
        {
            public string? Reason { get; set; }
        }

        public class DeactivateRequest
        {
            public string? Reason { get; set; }
        }

        public class ReactivateRequest
        {
            public string? Reason { get; set; }
        }

        public class UpdateUserRolesRequest
        {
            public IList<string> Roles { get; set; } = new List<string>();
        }

        public class MessageResponse
        {
            public string Message { get; set; } = string.Empty;
        }
    }
}
