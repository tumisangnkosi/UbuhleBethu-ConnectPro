using Microsoft.AspNetCore.Mvc;
using System.Collections.Generic;
using System;

namespace UbuhlebethuConnectPro.WebApp.Controllers.Api
{
    [ApiController]
    [Route("api/v1/expenses")]
    public class ExpenseApiController : ControllerBase
    {
        public class ExpenseItem
        {
            public string ManagerName { get; set; } = string.Empty;
            public string ItemDescription { get; set; } = string.Empty;
            public decimal Amount { get; set; }
            public string Status { get; set; } = "PENDING";
            public string Id { get; set; } = Guid.NewGuid().ToString();
        }

        private static List<ExpenseItem> _expenses = new List<ExpenseItem>
        {
            new ExpenseItem { ManagerName = "Site Manager", ItemDescription = "Shri Material Supply", Amount = 3500.00M, Status = "PENDING" },
            new ExpenseItem { ManagerName = "Site Manager", ItemDescription = "Field Refreshments", Amount = 300.00M, Status = "PENDING" },
            new ExpenseItem { ManagerName = "Site Manager", ItemDescription = "Casual Labor Wage", Amount = 500.00M, Status = "PENDING" }
        };

        [HttpGet]
        public IActionResult GetExpenses([FromQuery] string? projectId = null)
        {
            return Ok(_expenses);
        }

        [HttpPost]
        public IActionResult SubmitExpense([FromBody] ExpenseItem expense)
        {
            var existing = _expenses.Find(e => e.Id == expense.Id || (e.ItemDescription == expense.ItemDescription && e.Amount == expense.Amount));
            if (existing != null)
            {
                existing.Status = expense.Status;
                return Ok(existing);
            }
            if (string.IsNullOrEmpty(expense.Id)) expense.Id = Guid.NewGuid().ToString();
            _expenses.Add(expense);
            return Ok(expense);
        }
    }
}
