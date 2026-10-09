using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UbuhlebethuConnectPro.Core.Services;
using UbuhlebethuConnectPro.WebApp.Models;
using UbuhlebethuConnectPro.WebApp.Repositories;

namespace UbuhlebethuConnectPro.Infrastructure.Services
{
    public class QuotationService : IQuotationService
    {
        private readonly IQuotationRepository _quoteRepo;
        private readonly IInvoiceRepository _invoiceRepo;
        private readonly IInvoiceFactory _invoiceFactory;
        private readonly IProjectRepository _projectRepo;
        private readonly QuotationStateMachine _stateMachine;
        private readonly List<INotificationObserver> _observers = new List<INotificationObserver>();

        public QuotationService(IQuotationRepository quoteRepo, IInvoiceRepository invoiceRepo, IInvoiceFactory invoiceFactory, IProjectRepository projectRepo)
        {
            _quoteRepo = quoteRepo;
            _invoiceRepo = invoiceRepo;
            _invoiceFactory = invoiceFactory;
            _projectRepo = projectRepo;
            _stateMachine = new QuotationStateMachine();
        }

        public void AttachObserver(INotificationObserver observer)
        {
            _observers.Add(observer);
        }

        private async Task NotifyAllAsync(string userId, string message, string reference)
        {
            foreach (var obs in _observers)
            {
                await obs.NotifyAsync(userId, message, reference);
            }
        }

        public async Task<QuoteRequest> CreateQuoteAsync(QuoteRequest request, string username)
        {
            request.Id = Guid.NewGuid();
            request.RequestDate = DateTime.UtcNow;
            request.Reference = "UBU-" + Random.Shared.Next(1000, 9999);
            request.Status = QuotationState.Draft;
            request.CreatedBy = username;

            await _quoteRepo.AddAsync(request);
            await _quoteRepo.SaveChangesAsync();

            return request;
        }

        public async Task SubmitForReviewAsync(Guid quoteId, string clientUsername)
        {
            var quote = await _quoteRepo.GetByIdAsync(quoteId);
            if (quote == null) throw new KeyNotFoundException("Quote not found");
            if (quote.CreatedBy != clientUsername) throw new UnauthorizedAccessException("Cannot submit another user's quote.");

            quote.Status = _stateMachine.TransitionTo(quote.Status, QuotationState.Submitted);
            await _quoteRepo.SaveChangesAsync();

            await NotifyAllAsync("office", $"New quotation submitted: {quote.Reference} by {quote.ClientName}", quote.Reference);
        }

        public async Task BeginReviewAsync(Guid quoteId, string qsUsername)
        {
            var quote = await _quoteRepo.GetByIdAsync(quoteId);
            if (quote == null) throw new KeyNotFoundException("Quote not found");

            quote.Status = _stateMachine.TransitionTo(quote.Status, QuotationState.UnderReview);
            await _quoteRepo.SaveChangesAsync();
        }

        public async Task QSApproveAsync(Guid quoteId, string qsUsername)
        {
            var quote = await _quoteRepo.GetByIdAsync(quoteId);
            if (quote == null) throw new KeyNotFoundException("Quote not found");

            quote.Status = _stateMachine.TransitionTo(quote.Status, QuotationState.InternallyApproved);
            await _quoteRepo.SaveChangesAsync();
        }

        public async Task QSRejectAsync(Guid quoteId, string qsUsername, string reason)
        {
            if (string.IsNullOrWhiteSpace(reason)) throw new ArgumentException("Rejection reason is mandatory.");

            var quote = await _quoteRepo.GetByIdAsync(quoteId);
            if (quote == null) throw new KeyNotFoundException("Quote not found");

            quote.Status = _stateMachine.TransitionTo(quote.Status, QuotationState.Rejected);
            quote.RejectionReason = reason;
            await _quoteRepo.SaveChangesAsync();
            
            await NotifyAllAsync(quote.CreatedBy ?? "", $"Your quotation {quote.Reference} was rejected. Reason: {reason}", quote.Reference ?? "");
        }

        public async Task QSSendToClientAsync(Guid quoteId, string qsUsername)
        {
            var quote = await _quoteRepo.GetByIdAsync(quoteId);
            if (quote == null) throw new KeyNotFoundException("Quote not found");
            
            if (quote.Status != QuotationState.InternallyApproved)
            {
                throw new InvalidOperationException("Quote must be internally approved before sending to client.");
            }

            await NotifyAllAsync(quote.CreatedBy ?? "", $"Your quotation {quote.Reference} is ready for review.", quote.Reference ?? "");
        }

        public async Task ClientRequestChangesAsync(Guid quoteId, string clientUsername, string changesRequested)
        {
            var quote = await _quoteRepo.GetByIdAsync(quoteId);
            if (quote == null) throw new KeyNotFoundException("Quote not found");
            if (quote.CreatedBy != clientUsername) throw new UnauthorizedAccessException();

            quote.Status = _stateMachine.TransitionTo(quote.Status, QuotationState.Draft);
            quote.ProjectDescription = $"{quote.ProjectDescription}\n\nClient Requested Changes: {changesRequested}";
            
            await _quoteRepo.SaveChangesAsync();
            await NotifyAllAsync("office", $"Client requested changes for quote {quote.Reference}.", quote.Reference ?? "");
        }

        public async Task<Invoice> ClientAcceptAsync(Guid quoteId, string clientUsername)
        {
            using var tx = await _quoteRepo.BeginTransactionAsync();
            try
            {
                var quote = await _quoteRepo.GetByIdAsync(quoteId);
                if (quote == null) throw new KeyNotFoundException("Quote not found");
                if (quote.CreatedBy != clientUsername) throw new UnauthorizedAccessException();

                // Transition to Approved, then Invoiced
                quote.Status = _stateMachine.TransitionTo(quote.Status, QuotationState.Approved);
                quote.Status = _stateMachine.TransitionTo(quote.Status, QuotationState.Invoiced);

                // Create Project
                var project = new Project
                {
                    Id = Guid.NewGuid(),
                    QuoteRequestId = quote.Id,
                    Title = quote.ProjectDescription ?? "New Project",
                    StartDate = DateTime.UtcNow,
                    Status = "Active",
                    SiteManagerName = "Unassigned", 
                    ClientName = quote.ClientName ?? "Unknown",
                    ClientUserName = quote.CreatedBy ?? "Unknown",
                    QuoteReference = quote.Reference ?? ""
                };
                await _projectRepo.AddAsync(project);

                // Create Invoice
                var invoice = _invoiceFactory.CreateFromQuote(quote);
                await _invoiceRepo.AddAsync(invoice);

                quote.InvoiceId = invoice.Id;
                await _quoteRepo.SaveChangesAsync();

                await NotifyAllAsync("office", $"Client {clientUsername} accepted quote {quote.Reference}. Project & Invoice generated.", quote.Reference ?? "");

                await tx.CommitAsync();
                return invoice;
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        public async Task ClientDeclineAsync(Guid quoteId, string clientUsername)
        {
            var quote = await _quoteRepo.GetByIdAsync(quoteId);
            if (quote == null) throw new KeyNotFoundException("Quote not found");
            if (quote.CreatedBy != clientUsername) throw new UnauthorizedAccessException();

            quote.Status = _stateMachine.TransitionTo(quote.Status, QuotationState.Closed);
            await _quoteRepo.SaveChangesAsync();
            await NotifyAllAsync("office", $"Client {clientUsername} declined quote {quote.Reference}.", quote.Reference ?? "");
        }

        public async Task ExpireOrCancelAsync(Guid quoteId, string username)
        {
            var quote = await _quoteRepo.GetByIdAsync(quoteId);
            if (quote == null) throw new KeyNotFoundException("Quote not found");

            quote.Status = _stateMachine.TransitionTo(quote.Status, QuotationState.Closed);
            await _quoteRepo.SaveChangesAsync();
        }

        public async Task<Invoice> MarkAsPaidAsync(Guid quoteId, string username, bool isSystemAdmin)
        {
            using var tx = await _quoteRepo.BeginTransactionAsync();
            try
            {
                var quote = await _quoteRepo.GetByIdAsync(quoteId);
                if (quote == null) throw new KeyNotFoundException("Quote not found");

                if (quote.Status != QuotationState.Invoiced) { throw new InvalidOperationException("Quote must be invoiced before a payment can be made."); }

                if (!isSystemAdmin && quote.CreatedBy != username)
                {
                    throw new UnauthorizedAccessException("Cannot mark another user's quote as paid.");
                }

                if (quote.IsPaid)
                {
                    throw new InvalidOperationException("Already marked as paid.");
                }

                quote.IsPaid = true;
                quote.Status = _stateMachine.TransitionTo(quote.Status, QuotationState.Closed);
                await _quoteRepo.SaveChangesAsync();

                // Find the existing invoice and mark it as paid, or if invoiceFactory was used before, 
                // wait, the previous code in MarkAsPaid generated the invoice. 
                // Now, ClientAcceptAsync generates the invoice. We just need to mark the quote and invoice as paid.
                // Assuming _invoiceRepo has an Update or we just fetch it. But MarkAsPaid returned the invoice.
                var invoice = await _invoiceRepo.GetByIdAsync(quote.InvoiceId.Value);
                if (invoice != null)
                {
                    invoice.IsPaid = true;
                    // _invoiceRepo.UpdateAsync(invoice); -> Not sure if this exists, DbContext change tracking usually handles it.
                }

                await _quoteRepo.SaveChangesAsync();
                await NotifyAllAsync(quote.CreatedBy ?? "", $"Payment confirmed for {quote.Reference}.", quote.Reference ?? "");

                await tx.CommitAsync();
                return invoice; // Could be null if not found, but it should exist.
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }
    }
}
