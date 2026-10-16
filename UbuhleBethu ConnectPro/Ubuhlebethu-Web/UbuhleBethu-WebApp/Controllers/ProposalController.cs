using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using UbuhlebethuConnectPro.Core.Validation;
using UbuhlebethuConnectPro.WebApp.ApiClient;
using UbuhlebethuConnectPro.WebApp.Models.Forms;
using UbuhlebethuConnectPro.WebApp.Models.Portfolio;

namespace UbuhlebethuConnectPro.WebApp.Controllers
{
    /// <summary>
    /// "Submit a proposal" for a completed building: the visitor enters personal information and uploads a
    /// business proposal document. No account needed; Office staff pick it up from their queue.
    /// </summary>
    [AllowAnonymous]
    public class ProposalController : Controller
    {
        private readonly IConnectProApiClient _api;
        private readonly ILogger<ProposalController> _log;

        public ProposalController(IConnectProApiClient api, ILogger<ProposalController> log)
        {
            _api = api;
            _log = log;
        }

        [HttpGet]
        public IActionResult Submit(string? project)
        {
            var p = PortfolioCatalog.Find(project);
            var form = new ProposalForm { ProjectSlug = p?.Slug, ProjectType = p?.ProjectType ?? string.Empty };
            return ShowForm(form);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("proposals")]
        [RequestSizeLimit(11 * 1024 * 1024)]
        public async Task<IActionResult> Submit(ProposalForm form, CancellationToken ct)
        {
            // honeypot: pretend it worked so bots learn nothing
            if (!string.IsNullOrEmpty(form.Website))
                return RedirectToAction(nameof(Confirmation), new { reference = "UBU-RECEIVED" });

            byte[] bytes = Array.Empty<byte>();
            string safeName = "proposal";
            string contentType = "application/octet-stream";

            if (form.Document == null || form.Document.Length == 0)
            {
                ModelState.AddModelError(nameof(form.Document), "Please attach your business proposal (PDF, DOC or DOCX).");
            }
            else if (form.Document.Length > ProposalFileValidator.MaxBytes)
            {
                ModelState.AddModelError(nameof(form.Document), "The file is larger than 10 MB.");
            }
            else
            {
                await using var ms = new MemoryStream();
                await form.Document.CopyToAsync(ms, ct);
                bytes = ms.ToArray();
                var check = ProposalFileValidator.Validate(form.Document.FileName, bytes);
                if (!check.IsValid) ModelState.AddModelError(nameof(form.Document), check.Error!);
                safeName = check.SafeFileName;
                contentType = check.ContentType;
            }

            if (!ModelState.IsValid) return ShowForm(form);

            var project = PortfolioCatalog.Find(form.ProjectSlug);
            ApiResult<ProposalReceipt> result;
            try
            {
                result = await _api.SubmitProposalAsync(new ProposalSubmission
                {
                    FullName = form.FullName.Trim(),
                    Email = form.Email.Trim(),
                    Phone = form.Phone.Trim(),
                    Company = form.Company?.Trim(),
                    SiteLocation = form.SiteLocation.Trim(),
                    ProjectType = form.ProjectType,
                    ReferenceProject = project?.Name,
                    Budget = form.Budget,
                    Description = form.Description.Trim(),
                    Consent = form.Consent,
                    DocumentName = safeName,
                    DocumentContentType = contentType,
                    DocumentBytes = bytes
                });
            }
            catch (HttpRequestException ex)
            {
                _log.LogWarning(ex, "API unreachable while submitting a proposal");
                ModelState.AddModelError(string.Empty, "Our system is temporarily unavailable. Nothing was lost – please try again in a few minutes, or call 011 887 7240.");
                return ShowForm(form);
            }

            if (!result.Success)
            {
                ModelState.AddModelError(string.Empty, result.Error ?? "We could not submit your proposal.");
                return ShowForm(form);
            }

            TempData["ProposalEmail"] = form.Email.Trim();
            return RedirectToAction(nameof(Confirmation), new { reference = result.Value!.Reference });
        }

        [HttpGet]
        public IActionResult Confirmation(string reference)
        {
            ViewData["Reference"] = reference;
            ViewData["Email"] = TempData["ProposalEmail"];
            return View();
        }

        [HttpGet]
        public IActionResult Track(string? reference) => View(new TrackForm { Reference = reference ?? string.Empty });

        [HttpPost]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("track")]
        public async Task<IActionResult> Track(TrackForm form)
        {
            if (!ModelState.IsValid) return View(form);
            try
            {
                var status = await _api.TrackProposalAsync(form.Reference.Trim(), form.Email.Trim());
                if (status == null)
                {
                    ModelState.AddModelError(string.Empty, "We could not find a proposal with those details. Check the reference and the email you used.");
                    return View(form);
                }
                ViewData["Status"] = status;
                return View(form);
            }
            catch (HttpRequestException)
            {
                ModelState.AddModelError(string.Empty, "Tracking is temporarily unavailable. Please try again shortly.");
                return View(form);
            }
        }

        private IActionResult ShowForm(ProposalForm form)
        {
            ViewData["Project"] = PortfolioCatalog.Find(form.ProjectSlug);
            return View("Submit", form);
        }
    }
}
