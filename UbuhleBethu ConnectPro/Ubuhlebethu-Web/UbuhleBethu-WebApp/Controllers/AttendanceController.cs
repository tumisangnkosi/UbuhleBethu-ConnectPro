using System;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UbuhlebethuConnectPro.WebApp.ApiClient;

namespace UbuhlebethuConnectPro.WebApp.Controllers
{
    [Authorize(Roles = "Manager,Admin,SystemAdmin,Management,Office,Executive,SiteManager")]
    public class AttendanceController : Controller
    {
        private readonly IConnectProApiClient _apiClient;

        public AttendanceController(IConnectProApiClient apiClient) => _apiClient = apiClient;

        public async Task<IActionResult> Project(Guid id, DateTime? date = null)
        {
            try
            {
                ViewBag.ProjectId = id;
                ViewBag.Date = date ?? DateTime.Today;
                return View(await _apiClient.GetAttendanceAsync(id, date));
            }
            catch (HttpRequestException)
            {
                return StatusCode(502, "Attendance is temporarily unavailable.");
            }
        }
    }
}
