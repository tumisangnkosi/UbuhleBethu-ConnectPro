using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UbuhlebethuConnectPro.Core.Models;
using UbuhlebethuConnectPro.WebApp.Models;
using UbuhlebethuConnectPro.WebApp.Models.DTOs;

namespace UbuhlebethuConnectPro.WebApp.Controllers.Api
{
    [ApiController]
    [IgnoreAntiforgeryToken]
    [Route("api/dashboard")]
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
        public async Task<ActionResult<List<Job>>> GetJobs([FromServices] UbuhlebethuConnectPro.WebApp.Repositories.IProjectRepository projectRepo)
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
        [Authorize(Roles = "Office,Admin")]
        public async Task<IActionResult> UpdateJob(Guid id, [FromBody] UbuhlebethuConnectPro.WebApp.Models.Job model)
        {
            var job = await _dbContext.Set<UbuhlebethuConnectPro.WebApp.Models.Job>().FindAsync(id);
            if (job != null)
            {
                job.Notes = model.Notes ?? job.Notes;
                job.Description = model.Description ?? job.Description;
                job.Location = model.Location ?? job.Location;
                job.ClientName = model.ClientName ?? job.ClientName;
                await _dbContext.SaveChangesAsync();
                return Ok(job);
            }
            return NotFound();
        }
    }
}

