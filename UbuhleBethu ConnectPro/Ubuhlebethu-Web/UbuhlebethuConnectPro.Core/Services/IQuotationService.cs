using System;
using System.Threading.Tasks;
using UbuhlebethuConnectPro.WebApp.Models;

namespace UbuhlebethuConnectPro.Core.Services
{
    public interface IQuotationService
    {
        Task<QuoteRequest> CreateQuoteAsync(QuoteRequest request, string username);
        Task<Invoice> MarkAsPaidAsync(Guid quoteId, string username, bool isSystemAdmin);
        void AttachObserver(INotificationObserver observer);
        
        // New Lifecycle Operations
        Task SubmitForReviewAsync(Guid quoteId, string clientUsername); // Client submits Draft -> Submitted
        Task BeginReviewAsync(Guid quoteId, string qsUsername); // Submitted -> UnderReview
        Task QSApproveAsync(Guid quoteId, string qsUsername); // UnderReview -> InternallyApproved
        Task QSRejectAsync(Guid quoteId, string qsUsername, string reason); // UnderReview -> Rejected
        Task QSSendToClientAsync(Guid quoteId, string qsUsername); // InternallyApproved -> (Stays InternallyApproved, notifies client)
        Task ClientRequestChangesAsync(Guid quoteId, string clientUsername, string changesRequested); // InternallyApproved -> Draft or UnderReview
        Task<Invoice> ClientAcceptAsync(Guid quoteId, string clientUsername); // InternallyApproved -> Approved -> Invoiced (creates project & invoice)
        Task ClientDeclineAsync(Guid quoteId, string clientUsername); // InternallyApproved -> Closed
        Task ExpireOrCancelAsync(Guid quoteId, string username); // Any active state -> Closed
    }
}
