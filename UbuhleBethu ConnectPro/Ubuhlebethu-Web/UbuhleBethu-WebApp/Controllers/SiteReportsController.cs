using System;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UbuhlebethuConnectPro.WebApp.ApiClient;

namespace UbuhlebethuConnectPro.WebApp.Controllers
{
    [Authorize]
    public class SiteReportsController : Controller
    {
        private readonly IConnectProApiClient _apiClient;

        public SiteReportsController(IConnectProApiClient apiClient) => _apiClient = apiClient;

        public async Task<IActionResult> Project(Guid id)
        {
            try
            {
                ViewBag.ProjectId = id;
                return View(await _apiClient.GetSiteReportsAsync(id));
            }
            catch (HttpRequestException)
            {
                return StatusCode(502, "Site reports are temporarily unavailable.");
            }
        }
    }
}
