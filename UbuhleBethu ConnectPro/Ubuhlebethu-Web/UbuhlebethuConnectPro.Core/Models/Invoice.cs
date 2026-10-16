using System;

namespace UbuhlebethuConnectPro.WebApp.Models
{
    public class Invoice
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public bool IsDeleted { get; set; } = false;
        public Guid QuoteRequestId { get; set; }
        public decimal Amount { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public bool IsPaid { get; set; } = false;
        public string? DocumentUrl { get; set; }
    }
}

