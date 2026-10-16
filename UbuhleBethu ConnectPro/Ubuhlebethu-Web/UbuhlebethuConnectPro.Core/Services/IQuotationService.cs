using System;
using System.Threading.Tasks;
using UbuhlebethuConnectPro.WebApp.Models;

namespace UbuhlebethuConnectPro.Core.Services
{
    public interface IQuotationService
    {
        Task<QuoteRequest> CreateQuoteAsync(QuoteRequest request, string username);
        Task<Invoice> MarkAsPaidAsync(Guid quoteId, string username, bool isSystemAdmin);
        Task ApproveQuoteAsync(Guid quoteId, string approverUsername);
        Task<Invoice> ApproveQuoteAtomicAsync(Guid quoteId, string approverUsername);
        void AttachObserver(INotificationObserver observer);
    }
}
