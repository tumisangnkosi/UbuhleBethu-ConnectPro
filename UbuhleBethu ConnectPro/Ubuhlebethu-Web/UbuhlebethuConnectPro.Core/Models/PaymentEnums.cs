namespace UbuhlebethuConnectPro.WebApp.Models
{
    public enum PaymentMethod
    {
        EFT,
        Card,
        Cash,
        Other
    }

    public enum PaymentStatus
    {
        Pending,
        Verified,
        Rejected
    }

    public enum InvoiceStatus
    {
        Unpaid,
        PartiallyPaid,
        Paid,
        Overdue
    }
}
