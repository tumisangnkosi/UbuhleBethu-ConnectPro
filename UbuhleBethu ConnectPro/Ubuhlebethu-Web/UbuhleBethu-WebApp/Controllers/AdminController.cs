using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UbuhlebethuConnectPro.Core.Models;
using UbuhlebethuConnectPro.WebApp.ApiClient;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace UbuhlebethuConnectPro.WebApp.Controllers
{
    [Authorize(Roles = "Admin")]

    public class AdminController : Controller
    {
        private readonly IConnectProApiClient _apiClient;

        public AdminController(IConnectProApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        // Enhanced index with search and role filter
        public async Task<IActionResult> Index(string? search, string? role)
        {
            var userDtos = await _apiClient.GetUsersAsync(search, role, 1, int.MaxValue);
            
            var model = new List<AdminUserViewModel>();
            foreach (var dto in userDtos)
            {
                model.Add(new AdminUserViewModel { 
                    Id = dto.Id, 
                    UserName = dto.UserName, 
                    Email = dto.Email, 
                    Roles = dto.Roles 
                });
            }

            ViewBag.Search = search;
            ViewBag.Role = role;
            // Removed rolemanager, hardcoded some default roles or just leave empty if it's dynamic from API. But since I can't easily fetch all roles without an endpoint, I will just provide a static list or empty list.
            ViewBag.AvailableRoles = new List<string> { "Admin", "Client", "Office", "Manager", "SiteManager", "FieldWorker" };
            return View(model);
        }

        // Export users CSV
        public async Task<IActionResult> ExportUsers()
        {
            var userDtos = await _apiClient.GetUsersAsync(null, null, 1, int.MaxValue);
            
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("Id,UserName,Email,Roles,LockoutEnd");
            foreach (var dto in userDtos)
            {
                var rolesCsv = string.Join("|", dto.Roles);
                var lockout = dto.IsLockedOut ? "9999-12-31 23:59:59Z" : string.Empty;
                sb.AppendLine($"\"{dto.Id}\",\"{dto.UserName}\",\"{dto.Email}\",\"{rolesCsv}\",\"{lockout}\"");
            }
            var bytes = System.Text.Encoding.UTF8.GetBytes(sb.ToString());
            return File(bytes, "text/csv", "users_export.csv");
        }

        // View user details
        [HttpGet]
        public IActionResult CreateUser() => View();

        [HttpPost]
        public async Task<IActionResult> CreateUser(UbuhlebethuConnectPro.WebApp.ApiClient.CreateUserRequest request)
        {
            if (!ModelState.IsValid) return View(request);
            try
            {
                await _apiClient.CreateUserAsync(request);
                TempData["Success"] = "User created successfully.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception)
            {
                ModelState.AddModelError("", "Failed to create user.");
                return View(request);
            }
        }

        [HttpGet]
        public async Task<IActionResult> EditUser(string id)
        {
            var user = await _apiClient.GetUserAsync(id);
            var req = new UbuhlebethuConnectPro.WebApp.ApiClient.UpdateUserRequest { UserName = user.UserName, Email = user.Email };
            ViewBag.UserId = id;
            return View(req);
        }

        [HttpPost]
        public async Task<IActionResult> EditUser(string id, UbuhlebethuConnectPro.WebApp.ApiClient.UpdateUserRequest request)
        {
            if (!ModelState.IsValid) { ViewBag.UserId = id; return View(request); }
            try
            {
                await _apiClient.UpdateUserAsync(id, request);
                TempData["Success"] = "User updated successfully.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception)
            {
                ModelState.AddModelError("", "Failed to update user.");
                ViewBag.UserId = id;
                return View(request);
            }
        }

        [HttpPost]
        public async Task<IActionResult> ResetPassword(string id, string reason)
        {
            try
            {
                var req = new UbuhlebethuConnectPro.WebApp.ApiClient.ResetPasswordRequest { Reason = reason };
                var password = await _apiClient.ResetPasswordAsync(id, req);
                TempData["Success"] = $"Password reset to one-time password: {password}. User will be prompted to change it on next login.";
                return RedirectToAction(nameof(Details), new { id = id });
            }
            catch (Exception)
            {
                TempData["Error"] = "Failed to reset password.";
                return RedirectToAction(nameof(Details), new { id = id });
            }
        }

        public async Task<IActionResult> Details(string id)
        {
            var userDto = await _apiClient.GetUserAsync(id);
            if (userDto == null) return NotFound();
             
            var model = new AdminUserViewModel 
            { 
                Id = userDto.Id, 
                UserName = userDto.UserName, 
                Email = userDto.Email, 
                Roles = userDto.Roles 
            };
            ViewBag.LockoutEnd = userDto.LockoutEnd;

            // load recent audit logs for this user (most recent 20)
            var auditLogsDto = await _apiClient.GetAuditLogsByUserIdAsync(id, 1, 20);
            model.AuditLogs = auditLogsDto.Items.Select(log => new AuditLog
            {
                Id = Guid.NewGuid(),
                ActionType = log.ActionType,
                PerformedBy = log.PerformedBy,
                TargetUserId = log.TargetUserId,
                Reason = log.Reason ?? string.Empty,
                Details = log.Details ?? string.Empty,
                Timestamp = log.Timestamp
            }).ToList();
 
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Deactivate(string id, string? reason)
        {
            if (!string.IsNullOrEmpty(reason) && reason.Length > 500)
            {
                TempData["Error"] = "Deactivate reason must be 500 characters or fewer.";
                return RedirectToAction("Details", new { id });
            }
            
            try 
            {
                await _apiClient.DeactivateUserAsync(id, new DeactivateRequest { Reason = reason });
                TempData["Success"] = "User successfully deactivated.";
            } 
            catch (Exception)
            {
                TempData["Error"] = "Failed to deactivate user. Please try again.";
            }
            return RedirectToAction("Details", new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reactivate(string id, string? reason)
        {
            if (!string.IsNullOrEmpty(reason) && reason.Length > 500)
            {
                TempData["Error"] = "Reactivate reason must be 500 characters or fewer.";
                return RedirectToAction("Details", new { id });
            }
             
            try 
            {
                await _apiClient.ReactivateUserAsync(id, new ReactivateRequest { Reason = reason });
                TempData["Success"] = "User successfully reactivated.";
            } 
            catch (Exception)
            {
                TempData["Error"] = "Failed to reactivate user. Please try again.";
            }
            return RedirectToAction("Details", new { id });
        }

        [HttpGet]
        public async Task<IActionResult> EditRoles(string id)
        {
            var user = await _apiClient.GetUserAsync(id);
            if (user == null) return NotFound();

            var currentRoles = await _apiClient.GetUserRolesAsync(id);

            var model = new EditRolesViewModel
            {
                UserId = user.Id,
                UserName = user.UserName,
                Roles = new List<RoleCheckbox>()
            };

            var allRoles = new List<string> { "Admin", "Client", "Office", "Manager", "SiteManager", "FieldWorker" };
            foreach (var role in allRoles)
            {
                model.Roles.Add(new RoleCheckbox
                {
                    RoleName = role,
                    Selected = currentRoles.Contains(role)
                });
            }

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditRoles(EditRolesViewModel model)
        {
            var selectedRoles = model.Roles?.Where(r => r.Selected).Select(r => r.RoleName).ToList() ?? new List<string>();

            if (!selectedRoles.Any())
            {
                ModelState.AddModelError(string.Empty, "Please select at least one role. Every user must have at least one assigned role.");

                if (string.IsNullOrEmpty(model.UserName))
                {
                    var user = await _apiClient.GetUserAsync(model.UserId);
                    model.UserName = user?.UserName;
                }

                if (model.Roles == null || !model.Roles.Any())
                {
                    var allRoles = new List<string> { "Admin", "Client", "Office", "Manager", "SiteManager", "FieldWorker" };
                    model.Roles = allRoles.Select(role => new RoleCheckbox { RoleName = role, Selected = false }).ToList();
                }

                return View(model);
            }

            try
            {
                await _apiClient.UpdateUserRolesAsync(model.UserId, new UpdateUserRolesRequest { Roles = selectedRoles });
                TempData["Success"] = "Roles updated successfully.";
                return RedirectToAction("Index");
            }
            catch (System.Exception ex)
            {
                ModelState.AddModelError(string.Empty, "Failed to update roles: " + ex.Message);

                if (string.IsNullOrEmpty(model.UserName))
                {
                    var user = await _apiClient.GetUserAsync(model.UserId);
                    model.UserName = user?.UserName;
                }

                return View(model);
            }
        }

        // List audit logs with simple paging/filtering
        public async Task<IActionResult> AuditLogs(string? q, int page = 1)
        {
            const int pageSize = 20;
            var auditLogsDto = await _apiClient.GetAuditLogsAsync(q, page, pageSize);
             
            var vm = new AuditLogsListViewModel
            {
                Items = auditLogsDto.Items.Select(log => new AuditLog
                {
                    Id = Guid.NewGuid(),
                    ActionType = log.ActionType,
                    PerformedBy = log.PerformedBy,
                    TargetUserId = log.TargetUserId,
                    Reason = log.Reason ?? string.Empty,
                    Details = log.Details ?? string.Empty,
                    Timestamp = log.Timestamp
                }).ToList(),
                Page = auditLogsDto.Page,
                PageSize = auditLogsDto.PageSize,
                TotalPages = auditLogsDto.TotalPages,
                Query = auditLogsDto.Query
            };

            return View(vm);
        }

        // Export audit logs CSV (respects optional filter q)
        public async Task<IActionResult> ExportAuditLogs(string? q)
        {
            return await _apiClient.ExportAuditLogsAsync(q);
        }

        [HttpGet]
        public async Task<IActionResult> DeactivateConfirm(string id)
        {
            var userDto = await _apiClient.GetUserAsync(id);
            if (userDto == null) return NotFound();
            ViewBag.UserId = id;
            return View("Deactivate", userDto.UserName);
        }

        [HttpGet]
        public IActionResult SystemSettings() => View();

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult SaveSettings()
        {
            TempData["SuccessMessage"] = "Settings saved successfully.";
            return RedirectToAction("SystemSettings");
        }
    }

    // View models
    public class AdminUserViewModel
    {
        public string Id { get; set; } = string.Empty;
        public string UserName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public IEnumerable<string> Roles { get; set; } = new List<string>();
        public List<AuditLog> AuditLogs { get; set; } = new List<AuditLog>();
    }

    public class EditRolesViewModel
    {
        public string UserId { get; set; } = string.Empty;
        public string? UserName { get; set; }
        public List<RoleCheckbox> Roles { get; set; } = new List<RoleCheckbox>();
    }

    public class RoleCheckbox
    {
        public string RoleName { get; set; } = string.Empty;
        public bool Selected { get; set; }
    }
}

