using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UbuhlebethuConnectPro.WebApp.ApiClient;

namespace UbuhlebethuConnectPro.WebApp.Controllers
{
    [Authorize(Roles = "Office,Admin")]
    public class OfficeController : Controller
    {
        private readonly IConnectProApiClient _apiClient;

        public OfficeController(IConnectProApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        public async Task<IActionResult> PendingQuotes()
        {
            var quotes = await _apiClient.GetPendingQuotesAsync();
            return View(quotes);
        }

        public async Task<IActionResult> PreviewQuote(Guid id)
        {
            var quote = await _apiClient.GetQuoteAsync(id);
            if (quote == null) return NotFound();
            return View(quote);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SendToManager(Guid id, decimal? estimatedBudget)
        {
            try
            {
                await _apiClient.SendToManagerAsync(id, estimatedBudget);
                TempData["SuccessMessage"] = "Quotation sent to Manager for sign-off. Client and Management notified.";
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = "Failed to send to manager: " + ex.Message;
            }
            return RedirectToAction("Details", "Quotation", new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SendFeedback(Guid id, string feedback)
        {
            try
            {
                await _apiClient.SendFeedbackAsync(id, feedback);
                TempData["SuccessMessage"] = "Invoice generated according to estimate and delivered to client.";
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = "Failed to finalize invoice: " + ex.Message;
            }
            return RedirectToAction("Details", "Quotation", new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> GenerateDraftEstimate(Guid id)
        {
            var quote = await _apiClient.GenerateDraftEstimateAsync(id);
            if (quote == null) return NotFound();

            TempData["SuccessMessage"] = "Draft estimate generated successfully.";
            return RedirectToAction("Details", "Quotation", new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SendInvoice(Guid id)
        {
            var result = await _apiClient.SendInvoiceAsync(id);
            TempData["SuccessMessage"] = result ?? "Invoice generated and sent to client.";
            return RedirectToAction("Details", "Quotation", new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ApproveQuote(Guid id)
        {
            var quote = await _apiClient.ApproveQuoteAsync(id);
            if (quote == null) return NotFound();

            TempData["SuccessMessage"] = "Quote approved and project created.";
            return RedirectToAction("Details", "Quotation", new { id });
        }

        [HttpGet]
        public async Task<IActionResult> AllProposals(string? status = null)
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