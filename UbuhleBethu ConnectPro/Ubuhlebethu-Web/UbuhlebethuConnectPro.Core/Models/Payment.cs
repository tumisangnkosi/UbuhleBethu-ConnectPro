using System;

namespace UbuhlebethuConnectPro.WebApp.Models
{
    public class Payment
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public bool IsDeleted { get; set; } = false;
        public Guid InvoiceId { get; set; }
        public decimal Amount { get; set; }
        public DateTime PaidAt { get; set; } = DateTime.UtcNow;
        public string? PaymentReference { get; set; }
    }
}

