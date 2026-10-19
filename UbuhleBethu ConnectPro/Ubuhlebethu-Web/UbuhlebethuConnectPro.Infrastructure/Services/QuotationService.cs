using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UbuhlebethuConnectPro.Core.Models;
using UbuhlebethuConnectPro.Core.Repositories;
using UbuhlebethuConnectPro.Core.Services;

namespace UbuhlebethuConnectPro.Infrastructure.Services
{
    public class QuotationService : IQuotationService
    {
        private readonly IQuotationRepository _quoteRepo;
        private readonly IInvoiceRepository _invoiceRepo;
        private readonly IInvoiceFactory _invoiceFactory;
        private readonly IProjectRepository _projectRepo;
        private readonly List<INotificationObserver> _observers = new List<INotificationObserver>();

        public QuotationService(IQuotationRepository quoteRepo, IInvoiceRepository invoiceRepo, IInvoiceFactory invoiceFactory, IProjectRepository projectRepo)
        {
            _quoteRepo = quoteRepo;
            _invoiceRepo = invoiceRepo;
            _invoiceFactory = invoiceFactory;
            _projectRepo = projectRepo;
            _stateMachine = new QuotationStateMachine();
        }

        private readonly QuotationStateMachine _stateMachine;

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
            request.Status = "Draft";
            request.CreatedBy = username;

            await _quoteRepo.AddAsync(request);
            await _quoteRepo.SaveChangesAsync();

            await NotifyAllAsync("office", $"New quotation submitted: {request.Reference} by {request.ClientName}", request.Reference);

            return request;
        }

        public async Task<Invoice> MarkAsPaidAsync(Guid quoteId, string username, bool isSystemAdmin)
        {
            using var tx = await _quoteRepo.BeginTransactionAsync();
            try
            {
                var quote = await _quoteRepo.GetByIdAsync(quoteId);
                if (quote == null) throw new KeyNotFoundException("Quote not found");

                // State Machine check
                if (!_stateMachine.CanTransition(quote.Status, "Paid"))
                {
                    throw new InvalidOperationException($"Quote must be in Invoiced state before a payment can be made. Current state: {quote.Status}");
                }

                if (!isSystemAdmin && quote.CreatedBy != username)
                {
                    throw new UnauthorizedAccessException("Cannot mark another user's quote as paid.");
                }

                if (quote.IsPaid)
                {
                    throw new InvalidOperationException("Already marked as paid.");
                }

                var invoice = _invoiceFactory.CreateFromQuote(quote);
                invoice.IsPaid = true;

                await _invoiceRepo.AddAsync(invoice);
                // Since IInvoiceRepository doesn't have SaveChangesAsync, we call the DbContext indirectly or rely on quoteRepo's save.
                // Wait, quoteRepo.SaveChangesAsync() will save the invoice too since they share DbContext.

                quote.IsPaid = true;
                quote.InvoiceId = invoice.Id;
                quote.Status = _stateMachine.TransitionTo(quote.Status, "Paid");

                await _quoteRepo.SaveChangesAsync();

                await NotifyAllAsync(quote.CreatedBy ?? "", $"Payment received for {quote.Reference}. Invoice #{invoice.Id.ToString()} generated.", quote.Reference ?? "");

                await tx.CommitAsync();
                return invoice;
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        public async Task ApproveQuoteAsync(Guid quoteId, string approverUsername)
        {
            var quote = await _quoteRepo.GetByIdAsync(quoteId);
            if (quote == null) throw new KeyNotFoundException("Quote not found");
            
            // State Machine check
            if (!_stateMachine.CanTransition(quote.Status, "Approved"))
            {
                throw new InvalidOperationException($"Invalid state transition from {quote.Status} to Approved. Only Submitted or Reviewed quotes can be approved.");
            }

            quote.Status = _stateMachine.TransitionTo(quote.Status, "Approved");
            await _quoteRepo.SaveChangesAsync();

            await NotifyAllAsync(quote.CreatedBy ?? "", $"Your quotation {quote.Reference} has been approved by {approverUsername}.", quote.Reference ?? "");
        }
        
        public async Task<Invoice> ApproveQuoteAtomicAsync(Guid quoteId, string approverUsername)
        {
            using var tx = await _quoteRepo.BeginTransactionAsync();
            try
            {
                var quote = await _quoteRepo.GetByIdAsync(quoteId);
                if (quote == null) throw new KeyNotFoundException("Quote not found");
                
                // State Machine check
                if (!_stateMachine.CanTransition(quote.Status, "Approved"))
                {
                    throw new InvalidOperationException($"Invalid state transition from {quote.Status} to Approved. Only Submitted or Reviewed quotes can be approved.");
                }

                // Step 1: Update quote status to Approved using state machine
                quote.Status = _stateMachine.TransitionTo(quote.Status, "Approved");
                
                // Step 2: Generate the Invoice using the approved amount (quote's EstimatedBudget)
                var invoice = _invoiceFactory.CreateFromQuote(quote);
                // The invoice amount will be quote.EstimatedBudget (approved amount, not client's budget)
                
                await _invoiceRepo.AddAsync(invoice);
                
                // Link invoice to quote
                quote.InvoiceId = invoice.Id;
                
                // Step 3: Create the Project record
                var project = new Project
                {
                    Id = Guid.NewGuid(),
                    QuoteRequestId = quote.Id,
                    Title = quote.ProjectDescription ?? "New Project",
                    StartDate = DateTime.UtcNow,
                    Status = "Active",
                    SiteManagerName = approverUsername, // Using approver as site manager for now
                    ClientName = quote.ClientName ?? "Unknown",
                    ClientUserName = quote.CreatedBy ?? "Unknown",
                    QuoteReference = quote.Reference ?? ""
                };

                await _projectRepo.AddAsync(project);
                
                // Save all changes
                await _quoteRepo.SaveChangesAsync();

                await NotifyAllAsync(quote.CreatedBy ?? "", $"Your quotation {quote.Reference} has been approved by {approverUsername}.", quote.Reference ?? "");

                await tx.CommitAsync();
                return invoice;
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }
    }
}





