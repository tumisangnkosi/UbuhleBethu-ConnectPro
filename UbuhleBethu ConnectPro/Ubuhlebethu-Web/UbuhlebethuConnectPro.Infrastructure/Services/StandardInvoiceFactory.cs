using System;
using UbuhlebethuConnectPro.Core.Services;
using UbuhlebethuConnectPro.WebApp.Models;

namespace UbuhlebethuConnectPro.Infrastructure.Services
{
    public class StandardInvoiceFactory : IInvoiceFactory
    {
        public Invoice CreateFromQuote(QuoteRequest quote)
        {
            return new Invoice
            {
                Id = Guid.NewGuid(),
                QuoteRequestId = quote.Id,
                Amount = quote.EstimatedBudget,
                CreatedAt = DateTime.UtcNow,
                IsPaid = false,
                DocumentUrl = "/invoices/" + Guid.NewGuid() + ".pdf"
            };
        }
    }
}
