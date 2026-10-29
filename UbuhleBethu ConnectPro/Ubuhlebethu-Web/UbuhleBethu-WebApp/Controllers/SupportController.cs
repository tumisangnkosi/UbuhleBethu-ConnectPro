using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UbuhlebethuConnectPro.WebApp.ApiClient;

namespace UbuhlebethuConnectPro.WebApp.Controllers
{
    [Authorize]
    public class SupportController : Controller
    {
        private readonly IConnectProApiClient _apiClient;
        public SupportController(IConnectProApiClient apiClient) => _apiClient = apiClient;

        public async Task<IActionResult> Index()
        {
            return View(await _apiClient.GetSupportTicketsAsync());
        }

        [HttpGet]
        public IActionResult Create() => View();

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(string subject, string description)
        {
            if (string.IsNullOrWhiteSpace(subject) || string.IsNullOrWhiteSpace(description))
            {
                ModelState.AddModelError(string.Empty, "Subject and description are required.");
                return View();
            }
            await _apiClient.CreateSupportTicketAsync(subject, description);
            TempData["SuccessMessage"] = "Support ticket submitted.";
            return RedirectToAction(nameof(Index));
        }
    }
}
