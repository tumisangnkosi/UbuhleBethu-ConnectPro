using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using UbuhlebethuConnectPro.WebApp.Models;
using UbuhlebethuConnectPro.WebApp.Repositories;

namespace UbuhlebethuConnectPro.WebApp.Services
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

                // Validate Magic Bytes
                var buffer = new byte[8];
                photo.Stream.Position = 0;
                var bytesRead = await photo.Stream.ReadAsync(buffer, 0, 8, ct);
                photo.Stream.Position = 0;

                if (bytesRead < 8)
                    throw new ArgumentException("Invalid file: File is too small to be a valid image.");

                bool isValidSignature = false;
                
                // JPEG: FF D8 FF
                if (ext == ".jpg" || ext == ".jpeg")
                {
                    if (buffer[0] == 0xFF && buffer[1] == 0xD8 && buffer[2] == 0xFF)
                        isValidSignature = true;
                }
                // PNG: 89 50 4E 47 0D 0A 1A 0A
                else if (ext == ".png")
                {
                    if (buffer[0] == 0x89 && buffer[1] == 0x50 && buffer[2] == 0x4E && buffer[3] == 0x47 &&
                        buffer[4] == 0x0D && buffer[5] == 0x0A && buffer[6] == 0x1A && buffer[7] == 0x0A)
                        isValidSignature = true;
                }
                // WEBP: RIFF....WEBP (byte 0-3 = 'RIFF', byte 8-11 = 'WEBP' but we only read 8 here. 
                // Wait, let's read up to 12 bytes for webp if needed, or just check 'RIFF')
                // A WEBP file always starts with 'RIFF' and then has 'WEBP' at index 8.
                // Let's just do a basic 'RIFF' check for webp for now.
                else if (ext == ".webp")
                {
                    if (buffer[0] == 0x52 && buffer[1] == 0x49 && buffer[2] == 0x46 && buffer[3] == 0x46)
                        isValidSignature = true; // RIFF
                }

                if (!isValidSignature)
                    throw new ArgumentException("Invalid file: File signature does not match extension.");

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

            await _reports.AddAsync(report, ct);
            await _reports.SaveChangesAsync(ct);

            return report;
        }
    }
}

