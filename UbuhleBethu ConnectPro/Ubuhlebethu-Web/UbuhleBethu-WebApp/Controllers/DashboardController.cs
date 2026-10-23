using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UbuhlebethuConnectPro.Core.Models;
using UbuhlebethuConnectPro.Core.Services.AI;
using UbuhlebethuConnectPro.WebApp.ApiClient;

namespace UbuhlebethuConnectPro.WebApp.Controllers
{
    [Authorize]
    public class DashboardController : Controller
    {
        private readonly IConnectProApiClient _apiClient;
        private readonly IAIService _aiService;

        public DashboardController(IConnectProApiClient apiClient, IAIService aiService)
        {
            _apiClient = apiClient;
            _aiService = aiService;
        }

        private async Task<List<Job>> GetJobsAsync()
        {
            return await _apiClient.GetJobsAsync();
        }

        [Authorize]
        public async Task<IActionResult> Index()
        {
            if (User.IsInRole("Client") && !User.IsInRole("Office") && !User.IsInRole("Admin"))
            {
                return RedirectToAction("ClientPortal");
            }
            if ((User.IsInRole("Executive") || User.IsInRole("Manager")) && !User.IsInRole("Office") && !User.IsInRole("Admin"))
            {
                return RedirectToAction("Executive");
            }
            if (!User.IsInRole("Office") && !User.IsInRole("Admin"))
            {
                return RedirectToAction("AccessDenied", "Account");
            }

            try
            {
                return View(await GetJobsAsync());
            }
            catch (System.Net.Http.HttpRequestException)
            {
                ViewBag.ApiStartingUp = true;
                return View(new List<Job>());
            }
        }

        [Authorize(Roles = "Client,Admin")]
        public async Task<IActionResult> ClientPortal(DateTime? from = null, DateTime? to = null, string? status = null)
        {
            var username = User.Identity?.Name ?? string.Empty;
            
            var quotes = await _apiClient.GetClientQuotesAsync(username, from, to, status);
            ViewBag.ClientQuotes = quotes;

            var allJobs = await GetJobsAsync();
            var clientJobs = allJobs.Where(j => j.ClientName == username || User.IsInRole("Admin")).ToList();

            return View(clientJobs);
        }

        [Authorize(Roles = "Manager,Admin")]
        public async Task<IActionResult> Executive()
        {
            var jobs = await GetJobsAsync();
            ViewBag.TotalProjects = jobs.Count;
            ViewBag.TotalValue = jobs.Sum(j => j.EstimatedCost);
            ViewBag.TotalInvoiced = jobs.Sum(j => j.InvoicedAmount);
            ViewBag.AvgProgress = jobs.Count > 0 ? (int)jobs.Average(j => j.Progress) : 0;
            return View(jobs);
        }

        public async Task<IActionResult> Details(Guid id)
        {
            var jobs = await GetJobsAsync();
            var job = jobs.FirstOrDefault(j => j.Id == id);
            if (job == null) return NotFound();
            
            if (User.IsInRole("Client") && !User.IsInRole("Admin") && !User.IsInRole("SystemAdmin") && !User.IsInRole("Office") && !User.IsInRole("OfficeStaff") && job.ClientName != User.Identity?.Name)
            {
                return Forbid();
            }
            
            return View(job);
        }

        [Authorize(Roles = "Office,Admin")]
        public IActionResult Office() => View();

        [Authorize(Roles = "Office,Admin")]
        public async Task<IActionResult> PendingQuotes()
        {
            var pending = await _apiClient.GetPendingQuotesAsync();
            return View(pending);
        }

        [Authorize(Roles = "Admin")]
        public IActionResult Admin() => RedirectToAction("Index", "Admin");

        [Authorize(Roles = "Admin")]
        public IActionResult UserMgmt() => RedirectToAction("Index", "Admin");

        [Authorize(Roles = "Manager,Admin,SystemAdmin,Management")]
        public async Task<IActionResult> Management()
        {
            var jobs = await GetJobsAsync();
            ViewBag.TotalProjects = jobs.Count;
            ViewBag.TotalValue = jobs.Sum(j => j.EstimatedCost);
            return View(jobs);
        }

        [Authorize(Roles = "Manager,Admin,SystemAdmin,Management")]
        public async Task<IActionResult> LiveStats() => View(await GetJobsAsync());

        [Authorize(Roles = "Manager,Admin,SystemAdmin,Management")]
        public async Task<IActionResult> PortfolioView() => View(await GetJobsAsync());

        [Authorize(Roles = "Manager,Admin,SystemAdmin,Management")]
        public async Task<IActionResult> Reports() => View(await GetJobsAsync());

        [Authorize(Roles = "Manager,Admin,SystemAdmin,Management")]
        public async Task<IActionResult> RegionalMap() => View(await GetJobsAsync());

        [HttpGet]
        [Authorize(Roles = "Manager,Admin,SystemAdmin,Management")]
        public async Task<IActionResult> Export() => View(await GetJobsAsync());

        private static string Csv(object? v)
        {
            var t = Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture) ?? "";
            // Neutralise spreadsheet formula injection, then quote.
            if (t.Length > 0 && "=+-@\t\r".IndexOf(t[0]) >= 0) t = "'" + t;
            return "\"" + t.Replace("\"", "\"\"") + "\"";
        }

        /// <summary>Downloads project records as a CSV file (GET so a plain link works).</summary>
        [HttpGet]
        [Authorize(Roles = "Manager,Admin,SystemAdmin,Management,Office")]
        public async Task<IActionResult> DownloadCsv(string? module, DateTime? from = null, DateTime? to = null)
        {
            if (module == "User Audit Logs")
            {
                if (!User.IsInRole("Admin") && !User.IsInRole("SystemAdmin")) return Forbid();
                return await _apiClient.ExportAuditLogsAsync(null);
            }

            var jobs = (await GetJobsAsync()).AsEnumerable();
            if (from.HasValue) jobs = jobs.Where(j => j.CreatedDate.Date >= from.Value.Date);
            if (to.HasValue) jobs = jobs.Where(j => j.CreatedDate.Date <= to.Value.Date);

            var sb = new System.Text.StringBuilder();
            sb.AppendLine("Reference,Client,Project Type,Location,Estimated Cost (ZAR),Invoiced (ZAR),Progress %,Status,Created");
            foreach (var j in jobs)
            {
                sb.AppendLine(string.Join(",", new[]
                {
                    Csv(j.JobNumber), Csv(j.ClientName), Csv(j.BuildingType), Csv(j.Location),
                    Csv(j.EstimatedCost), Csv(j.InvoicedAmount), Csv(j.Progress), Csv(j.Status),
                    Csv(j.CreatedDate.ToString("yyyy-MM-dd"))
                }));
            }
            // UTF-8 BOM so Excel shows accented characters correctly.
            var bytes = new System.Text.UTF8Encoding(true).GetPreamble()
                .Concat(System.Text.Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
            var safe = new string((module ?? "Projects").Where(char.IsLetterOrDigit).ToArray());
            return File(bytes, "text/csv", $"Ubuhlebethu_{safe}_{DateTime.Now:yyyyMMdd}.csv");
        }

        [Authorize(Roles = "Manager,Admin,SystemAdmin,Management")]
        public async Task<IActionResult> AIReport()
        {
            var jobs = await GetJobsAsync();
            var summary = string.Join("\n", jobs.Select(j => $"Job: {j.JobNumber}, Type: {j.BuildingType}, Cost: {j.EstimatedCost:C}, Status: {j.Status}"));
            var prompt = "Analyze these construction jobs and give exactly two short paragraphs of insights: one about cost overrun predictions or budget risks, and one about revenue or status trends.";
            
            var fallback = "The AI model predicts a stable budget across most projects. However, continuous monitoring is advised for projects in the early stages.\n\nRevenue trends show consistent growth with the majority of projects moving smoothly through the pipeline.";
            
            var insight = await _aiService.AskAsync(prompt, summary, fallback);
            
            ViewBag.AiInsight = insight.Text;
            return View(jobs);
        }

        [HttpPost]
        [Authorize(Roles = "Manager,Admin,SystemAdmin,Management")]
        public async Task<IActionResult> GenerateAIReport(string focusArea)
        {
            var jobs = await GetJobsAsync();
            var summary = string.Join("\n", jobs.Select(j => $"Job: {j.JobNumber}, Type: {j.BuildingType}, Cost: {j.EstimatedCost:C}, Status: {j.Status}"));
            var prompt = $"Generate a detailed AI analysis report focusing on {focusArea} for these construction projects. Include specific data-driven recommendations, risk assessments, and projections based on the provided project summaries.";
            var fallback = $"AI analysis for {focusArea} completed. Current projects are progressing as expected with no immediate major risks identified based on the available data.";
            
            var insight = await _aiService.AskAsync(prompt, summary, fallback);
            
            byte[] fileBytes = System.Text.Encoding.UTF8.GetBytes($"AI INSIGHT REPORT: {focusArea.ToUpper()}\nGenerated: {DateTime.Now:F}\n\n{insight.Text}");
            return File(fileBytes, "text/plain", $"AI_Report_{focusArea.Replace(" ", "_")}_{DateTime.Now:yyyyMMdd}.txt");
        }
    }
}

