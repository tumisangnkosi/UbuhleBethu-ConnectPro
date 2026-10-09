using System;

namespace UbuhlebethuConnectPro.WebApp.Models
{
    public class QuoteRequest
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public bool IsDeleted { get; set; } = false;
        public string ClientName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string ProjectType { get; set; } = string.Empty; // e.g., RDP, Social Housing, Civil Works
        public string SiteLocation { get; set; } = string.Empty;
        public decimal EstimatedBudget { get; set; }
        public string ProjectDescription { get; set; } = string.Empty;
        public DateTime RequestDate { get; set; } = DateTime.UtcNow;
        // Workflow fields
        public QuotationState Status { get; set; } = QuotationState.Draft;
        public string Reference { get; set; } = string.Empty;
        public string CreatedBy { get; set; } = string.Empty; // Identity username
        public bool IsPaid { get; set; } = false;
        public Guid? InvoiceId { get; set; }

        public string? RejectionReason { get; set; }

        // AI fields
        public string? AIEstimate { get; set; }
        public double? AIConfidence { get; set; }
        public string? AIStatus { get; set; }
        public string? AIProvider { get; set; }
        public string? AIReviewedBy { get; set; }
        public DateTime? AIReviewedAt { get; set; }

        [System.ComponentModel.DataAnnotations.Timestamp]
        public byte[]? RowVersion { get; set; }
    }
}
