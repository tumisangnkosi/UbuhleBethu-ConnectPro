using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using UbuhlebethuConnectPro.Core.Models;
using UbuhlebethuConnectPro.Core.Repositories;
using UbuhlebethuConnectPro.Core.Services;

namespace UbuhlebethuConnectPro.Infrastructure.Services
{
    public class SiteReportService : ISiteReportService
    {
        private readonly ISiteReportRepository _reports;
        private readonly IProjectRepository _projects;
        private readonly IWebHostEnvironment _env;

        public SiteReportService(ISiteReportRepository reports, IProjectRepository projects, IWebHostEnvironment env)
        {
            _reports = reports;
            _projects = projects;
            _env = env;
        }

        public async Task<SiteReport> CreateAsync(SiteReportSubmission submission, string reportedBy, UploadedPhoto? photo, CancellationToken ct = default)
        {
            var project = await _projects.GetByIdAsync(submission.ProjectId, ct);
            if (project == null) throw new KeyNotFoundException("Project not found.");

            string? photoPath = null;
            if (photo != null)
            {
                var ext = Path.GetExtension(photo.FileName).ToLowerInvariant();
                if (ext != ".jpg" && ext != ".jpeg" && ext != ".png" && ext != ".webp")
                    throw new ArgumentException("Invalid photo extension. Only images are allowed.");

                var uploadsDir = Path.Combine(_env.WebRootPath ?? "wwwroot", "uploads", "sitereports");
                Directory.CreateDirectory(uploadsDir);
                var fileName = $"{Guid.NewGuid()}_{Path.GetFileName(photo.FileName)}";
                var filePath = Path.Combine(uploadsDir, fileName);

                await using var fs = new FileStream(filePath, FileMode.Create);
                await photo.Stream.CopyToAsync(fs, ct);
                photoPath = $"/uploads/sitereports/{fileName}";
            }

            var report = new SiteReport
            {
                ProjectId = submission.ProjectId,
                ReportedBy = reportedBy ?? string.Empty,
                Description = submission.Description ?? string.Empty,
                ProgressPercent = submission.ProgressPercent,
                ConstructionStage = submission.Stage ?? "General",
                PhotoPath = photoPath,
                Latitude = submission.Latitude,
                Longitude = submission.Longitude,
                LoggedAt = DateTime.UtcNow,
                Status = "Submitted"
            };

            project.ProgressPercent = submission.ProgressPercent;

            await _reports.AddAsync(report, ct);
            await _reports.SaveChangesAsync(ct);
            await _projects.SaveChangesAsync(ct);

            return report;
        }
    }
}

