using System;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UbuhlebethuConnectPro.Core.Models;
using UbuhlebethuConnectPro.WebApp.Models;

namespace UbuhlebethuConnectPro.WebApp.Controllers.Api
{
    [ApiController]
    [IgnoreAntiforgeryToken]
    [Route("api/invoices")]
    [Authorize(AuthenticationSchemes = "Bearer")]
    public class InvoiceApiController : ControllerBase
    {
        private readonly UbuhlebethuConnectPro.WebApp.Data.ApplicationDbContext _dbContext;

        public InvoiceApiController(UbuhlebethuConnectPro.WebApp.Data.ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public class InvoiceDto
        {
            public Guid Id { get; set; }
            public decimal Amount { get; set; }
            public DateTime CreatedAt { get; set; }
            public bool IsPaid { get; set; }
            public Guid QuoteRequestId { get; set; }
            
            // Quote Info
            public string QuoteProjectDescription { get; set; } = string.Empty;
            public string QuoteClientName { get; set; } = string.Empty;
            public string QuoteReference { get; set; } = string.Empty;
            public string QuoteSiteLocation { get; set; } = string.Empty;
            public string QuoteProjectType { get; set; } = string.Empty;
        }

        // GET: api/invoices/{id}
        [HttpGet("{id}")]
        public async Task<ActionResult<InvoiceDto>> GetInvoice(Guid id)
        {
            var invoice = await _dbContext.Invoices.FindAsync(id);
            if (invoice == null) return NotFound();
            
            var quote = await _dbContext.QuoteRequests.FindAsync(invoice.QuoteRequestId);
            if (quote == null) return NotFound("Associated quote not found");

            return Ok(new InvoiceDto
            {
                Id = invoice.Id,
                Amount = invoice.Amount,
                CreatedAt = invoice.CreatedAt,
                IsPaid = invoice.IsPaid,
                QuoteRequestId = invoice.QuoteRequestId,
                QuoteProjectDescription = quote.ProjectDescription ?? string.Empty,
                QuoteClientName = quote.ClientName ?? string.Empty,
                QuoteReference = quote.Reference ?? string.Empty,
                QuoteSiteLocation = quote.SiteLocation ?? string.Empty,
                QuoteProjectType = quote.ProjectType ?? string.Empty
            });
        }

        // GET: api/invoices/{id}/html
        [HttpGet("{id}/html")]
        public async Task<IActionResult> GetInvoiceHtml(Guid id)
        {
            var invoice = await _dbContext.Invoices.FindAsync(id);
            if (invoice == null) return NotFound();
            
            var quote = await _dbContext.QuoteRequests.FindAsync(invoice.QuoteRequestId);
            if (quote == null) return NotFound("Associated quote not found");

            var html = RenderInvoiceHtml(invoice, quote);
            var bytes = Encoding.UTF8.GetBytes(html);
            return File(bytes, "text/html", $"invoice-{id}.html");
        }

        private string RenderInvoiceHtml(UbuhlebethuConnectPro.WebApp.Models.Invoice invoice, UbuhlebethuConnectPro.WebApp.Models.QuoteRequest quote)
        {
            var client = quote.ClientName ?? "Unknown";
            var reference = quote.Reference ?? "N/A";
            var amount = invoice.Amount.ToString("C");
            var created = invoice.CreatedAt.ToLocalTime().ToString("g");

            return $@"<!doctype html>
<html>
<head><meta charset='utf-8'><title>Invoice {invoice.Id}</title></head>
<body>
<h2>Ubuhlebethu ConnectPro - Invoice #{invoice.Id}</h2>
<p><strong>Client:</strong> {client}</p>
<p><strong>Reference:</strong> {reference}</p>
<p><strong>Amount:</strong> {amount}</p>
<p><strong>Date:</strong> {created}</p>
<hr />
<p>This is a prototype invoice (HTML). For production, deliver PDF or signed invoice.</p>
</body></html>";
        }
    }
}
