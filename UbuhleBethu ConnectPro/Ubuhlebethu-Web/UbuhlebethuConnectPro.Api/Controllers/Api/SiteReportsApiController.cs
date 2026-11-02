using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UbuhlebethuConnectPro.Core.Repositories;
using UbuhlebethuConnectPro.Core.Services; 
using UbuhlebethuConnectPro.Infrastructure.Services;
using UbuhlebethuConnectPro.Core.Models;

namespace UbuhlebethuConnectPro.Api.Controllers.Api
{
    public class SiteReportForm
    {
        // Optional ID supplied by Android for offline synchronization.
        public Guid? ClientReportId { get; set; }
        [Required] public Guid ProjectId { get; set; }
        [Required, StringLength(2000)] public string Description { get; set; } = string.Empty;
        [Range(0, 100)] public int ProgressPercent { get; set; }
        [Range(-90, 90)] public double? Latitude { get; set; }
        [Range(-180, 180)] public double? Longitude { get; set; }
        [StringLength(50)] public string? Stage { get; set; }
        public IFormFile? Photo { get; set; }
    }

    /// <summary>REST API consumed by the Android app (field workers) - JWT bearer authentication only.</summary>
    [ApiController]
    [IgnoreAntiforgeryToken]
    [Route("api/v1")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = "Client,FieldWorker,MobileWorker,Manager,SiteManager,Admin,SystemAdmin,Management")]
    public class SiteReportsApiController : ControllerBase
    {
        private readonly ISiteReportService _service;
        private readonly ISiteReportRepository _reports;
        private readonly IProjectRepository _projects;

        public SiteReportsApiController(ISiteReportService service, ISiteReportRepository reports, IProjectRepository projects)
        {
            _service = service; _reports = reports; _projects = projects;
        }

        [HttpGet("sitereports/project/{projectId:guid}")]
        public async Task<IActionResult> ProjectReports(Guid projectId, CancellationToken ct)
        {
            var project = await _projects.GetByIdAsync(projectId, ct);
            if (project == null) return NotFound();
            if (User.IsInRole("Client") && !string.Equals(project.ClientUserName, User.Identity?.Name, StringComparison.OrdinalIgnoreCase))
                return Forbid();

            var reports = await _reports.GetByProjectAsync(projectId, 50, ct);
            return Ok(reports.Where(r => !r.IsDeleted).Select(r => new
            {
                r.Id, r.ProjectId, r.ReportedBy, r.Description, r.ProgressPercent,
                constructionStage = r.ConstructionStage, r.PhotoPath, r.Latitude, r.Longitude,
                r.LoggedAt, r.Status
            }));
        }

        [HttpGet("projects")]
        public async Task<IActionResult> Projects()
        {
            var all = await _projects.GetAllAsync();
            return Ok(all.Where(p => p.Status != "Completed")
                .Select(p => new { p.Id, p.Title, p.Location, p.ProgressPercent, p.Status }));
        }

        [HttpGet("sitereports/mine")]
        public async Task<IActionResult> Mine()
        {
            var list = await _reports.GetByUserAsync(User.Identity?.Name ?? string.Empty);
            return Ok(list.Select(r => new { r.Id, r.ProjectId, r.Description, r.ProgressPercent, r.ConstructionStage, r.Status, r.LoggedAt, hasPhoto = r.PhotoPath != null }));
        }


        [HttpPost("sitereports")]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(6 * 1024 * 1024)]
        public async Task<IActionResult> Create(
            [FromForm] SiteReportForm form,
            CancellationToken ct)
        {
            try
            {
                UploadedPhoto? photo = null;

                if (form.Photo != null)
                {
                    await using var ms = new MemoryStream();
                    await form.Photo.CopyToAsync(ms, ct);
                    ms.Position = 0;

                    photo = new UploadedPhoto(
                        ms,
                        form.Photo.FileName,
                        form.Photo.Length
                    );

                    var reportWithPhoto = await _service.CreateAsync(
                        new SiteReportSubmission(
                            form.ProjectId,
                            form.Description,
                            form.ProgressPercent,
                            form.Latitude,
                            form.Longitude,
                            form.Stage
                        ),
                        User.Identity?.Name ?? string.Empty,
                        photo,
                        ct,
                        form.ClientReportId
                    );

                    return CreatedAtAction(
                        nameof(Mine),
                        new { id = reportWithPhoto.Id },
                        new
                        {
                            reportWithPhoto.Id,
                            reportWithPhoto.ConstructionStage,
                            reportWithPhoto.Status
                        }
                    );
                }

                var report = await _service.CreateAsync(
                    new SiteReportSubmission(
                        form.ProjectId,
                        form.Description,
                        form.ProgressPercent,
                        form.Latitude,
                        form.Longitude,
                        form.Stage
                    ),
                    User.Identity?.Name ?? string.Empty,
                    null,
                    ct,
                    form.ClientReportId
                );

                return CreatedAtAction(
                    nameof(Mine),
                    new { id = report.Id },
                    new
                    {
                        report.Id,
                        report.ConstructionStage,
                        report.Status
                    }
                );
            }
            catch (KeyNotFoundException)
            {
                return NotFound(new { error = "Project not found." });
            }
            catch (ValidationFailedException ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

    }
}



