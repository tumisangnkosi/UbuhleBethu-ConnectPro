using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UbuhlebethuConnectPro.WebApp.ApiClient;
using UbuhlebethuConnectPro.WebApp.Models.DTOs;
using System.Threading.Tasks;

namespace UbuhlebethuConnectPro.WebApp.Controllers
{
    [Authorize(Roles = "Manager,Admin")]
    public class ManagerController : Controller
    {
        private readonly IConnectProApiClient _apiClient;

        public ManagerController(IConnectProApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        public async Task<IActionResult> Index()
        {
            var viewModel = await _apiClient.GetDashboardStats();
            return View(viewModel);
        }

        [HttpGet]
        public async Task<IActionResult> Proposals(string? status = null)
        {
            var quotes = await _apiClient.GetQuotesAsync();
            if (!string.IsNullOrEmpty(status))
            {
                quotes = quotes.Where(q => q.Status.Equals(status, StringComparison.OrdinalIgnoreCase)).ToList();
            }
            ViewData["Status"] = status ?? "";
            return View(quotes);
        }
    }
}
