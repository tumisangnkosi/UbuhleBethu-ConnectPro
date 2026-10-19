using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UbuhlebethuConnectPro.Core.Models;
using UbuhlebethuConnectPro.Core.Models.DTOs;
using UbuhlebethuConnectPro.WebApp.Data;
using UbuhlebethuConnectPro.Core.Repositories;

namespace UbuhlebethuConnectPro.Api.Controllers.Api
{
    [ApiController]
    [IgnoreAntiforgeryToken]
    [Route("api/v1/dashboard")]
    [Authorize(AuthenticationSchemes = "Bearer")]
    public class DashboardApiController : ControllerBase
    {
        private readonly UbuhlebethuConnectPro.WebApp.Data.ApplicationDbContext _dbContext;

        public DashboardApiController(UbuhlebethuConnectPro.WebApp.Data.ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        // GET: api/dashboard/stats
        [HttpGet("stats")]
        [HttpGet("dashboard")]
        [HttpGet("/api/manager/dashboard")]
        public async Task<ActionResult<ManagerDashboardViewModel>> GetDashboardStats()
        {
            var totalProjects = await _dbContext.Projects.CountAsync();
            var totalValue = await _dbContext.Projects.SumAsync(p => p.EstimatedCost);
            var totalInvoiced = await _dbContext.Invoices.SumAsync(i => i.Amount);
            var totalPaid = await _dbContext.Invoices.Where(i => i.IsPaid).SumAsync(i => i.Amount);
            
            var recentInvoices = await _dbContext.Invoices
                .OrderByDescending(i => i.CreatedAt)
                .Take(10)
                .Select(i => new InvoiceViewModel
                {
                    Id = i.Id,
                    Amount = i.Amount,
                    IsPaid = i.IsPaid,
                    QuoteRequestId = i.QuoteRequestId,
                    CreatedAt = i.CreatedAt
                })
                .ToListAsync();

            return Ok(new ManagerDashboardViewModel
            {
                TotalProjects = totalProjects,
                TotalValue = totalValue,
                TotalInvoiced = totalInvoiced,
                TotalPaid = totalPaid,
                RecentInvoices = recentInvoices
            });
        }

        // GET: api/dashboard/jobs
        [HttpGet("jobs")]
        public async Task<ActionResult<List<Job>>> GetJobs([FromServices] UbuhlebethuConnectPro.Core.Repositories.IProjectRepository projectRepo)
        {
            var jobs = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync(
                projectRepo.Query().Select(p => new Job
                {
                    Id = p.Id,
                    JobNumber = p.QuoteReference,
                    Description = p.Title,
                    BuildingType = p.ProjectType,
                    ClientName = p.ClientName,
                    Location = p.Location,
                    Progress = p.ProgressPercent,
                    Variance = p.VariancePercent,
                    EstimatedCost = p.EstimatedCost,
                    InvoicedAmount = p.InvoicedToDate,
                    SiteManager = p.SiteManagerName,
                    NhbrcCompliant = p.NhbrcCompliant,
                    Status = p.Status
                })
            );
            return Ok(jobs);
        }

        [HttpPost("jobs/{id}")]
        public async Task<IActionResult> UpdateJob(string id, [FromBody] Job updatedJob)
        {
            if (!Guid.TryParse(id, out var projectGuid))
            {
                return BadRequest(new { error = "Invalid job/project ID format." });
            }

            var project = await _dbContext.Projects.FindAsync(projectGuid);
            if (project == null)
            {
                return NotFound();
            }

            if (!string.IsNullOrEmpty(updatedJob.Notes)) project.Notes = updatedJob.Notes;
            if (!string.IsNullOrEmpty(updatedJob.Description)) project.Title = updatedJob.Description;
            if (!string.IsNullOrEmpty(updatedJob.Location)) project.Location = updatedJob.Location;
            if (!string.IsNullOrEmpty(updatedJob.ClientName)) project.ClientName = updatedJob.ClientName;
            if (!string.IsNullOrEmpty(updatedJob.Status)) project.Status = updatedJob.Status;
            if (!string.IsNullOrEmpty(updatedJob.SiteManager)) project.SiteManagerName = updatedJob.SiteManager;
            if (updatedJob.Progress >= 0) project.ProgressPercent = updatedJob.Progress;
            project.VariancePercent = updatedJob.Variance;
            if (updatedJob.EstimatedCost > 0) project.EstimatedCost = updatedJob.EstimatedCost;
            project.NhbrcCompliant = updatedJob.NhbrcCompliant;

            await _dbContext.SaveChangesAsync();

            var job = new Job
            {
                Id = project.Id,
                JobNumber = project.QuoteReference,
                Description = project.Title,
                BuildingType = project.ProjectType,
                ClientName = project.ClientName,
                Location = project.Location,
                Progress = project.ProgressPercent,
                Variance = project.VariancePercent,
                EstimatedCost = project.EstimatedCost,
                InvoicedAmount = project.InvoicedToDate,
                SiteManager = project.SiteManagerName,
                NhbrcCompliant = project.NhbrcCompliant,
                Status = project.Status,
                Notes = project.Notes
            };

            return Ok(job);
        }
    }
}

