using System;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace UbuhlebethuConnectPro.WebApp.Models.DTOs
{
    public class LoginViewModel
    {
        [Required]
        [Display(Name = "Username")]
        public string Username { get; set; } = string.Empty;

        [Required]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;
    }

    public class InvoiceViewModel
    {
        public Guid Id { get; set; }
        public decimal Amount { get; set; }
        public DateTime CreatedAt { get; set; }
        public Guid QuoteRequestId { get; set; }
        public bool IsPaid { get; set; }
        
        // Quote Info
        public string QuoteProjectDescription { get; set; } = string.Empty;
        public string QuoteClientName { get; set; } = string.Empty;
        public string QuoteReference { get; set; } = string.Empty;
        public string QuoteSiteLocation { get; set; } = string.Empty;
        public string QuoteProjectType { get; set; } = string.Empty;
    }

    public class ManagerDashboardViewModel
    {
        public int TotalProjects { get; set; }
        public decimal TotalValue { get; set; }
        public decimal TotalInvoiced { get; set; }
        public decimal TotalPaid { get; set; }
        public System.Collections.Generic.List<InvoiceViewModel> RecentInvoices { get; set; } = new();
    }

    public class ChatRequest
    {
        public string Question { get; set; } = string.Empty;
        public string Provider { get; set; } = string.Empty;
    }

    public class SiteReportForm
    {
        [Required] public Guid ProjectId { get; set; }
        [Required, StringLength(2000)] public string Description { get; set; } = string.Empty;
        [Range(0, 100)] public int ProgressPercent { get; set; }
        [Range(-90, 90)] public double? Latitude { get; set; }
        [Range(-180, 180)] public double? Longitude { get; set; }
        [StringLength(50)] public string? Stage { get; set; }
        public IFormFile? Photo { get; set; }
    }
}
public class RegisterViewModel
{
    [Required]
    [EmailAddress]
    [Display(Name = "Email address")]
    public string Email { get; set; } = string.Empty;

    [Required]
    [StringLength(100, ErrorMessage = "The {0} must be at least {2} and at max {1} characters long.", MinimumLength = 6)]
    [DataType(DataType.Password)]
    [Display(Name = "Password")]
    public string Password { get; set; } = string.Empty;

    [DataType(DataType.Password)]
    [Display(Name = "Confirm password")]
    [Compare("Password", ErrorMessage = "The password and confirmation password do not match.")]
    public string ConfirmPassword { get; set; } = string.Empty;
}
}
