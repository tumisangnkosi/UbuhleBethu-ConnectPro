using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UbuhlebethuConnectPro.Core.Options;
using UbuhlebethuConnectPro.Core.Repositories;

namespace UbuhlebethuConnectPro.Core.Services.AI
{
    /// <summary>
    /// Live data tool executor — resolves tool calls requested by the LLM by querying
    /// the real repository layer.  The AI controller injects the repositories; this class
    /// runs the calls and returns plain-text results the LLM can embed in its answer.
    /// </summary>
    public class AIToolExecutor
    {
        private readonly IProjectRepository _projects;
        private readonly IExpenseRepository _expenses;
        private readonly ISiteReportRepository _siteReports;
        private readonly ILogger<AIToolExecutor> _log;

        public AIToolExecutor(
            IProjectRepository projects,
            IExpenseRepository expenses,
            ISiteReportRepository siteReports,
            ILogger<AIToolExecutor> log)
        {
            _projects = projects;
            _expenses = expenses;
            _siteReports = siteReports;
            _log = log;
        }

        /// <summary>Returns the tool definitions the LLM should know about.</summary>
        public static List<AITool> GetAvailableTools() => new()
        {
            new AITool
            {
                Name = "get_project_status",
                Description = "Get the current status, progress, estimated cost and notes for a specific project by its ID.",
                Parameters = new Dictionary<string, object>
                {
                    ["type"] = "object",
                    ["properties"] = new Dictionary<string, object>
                    {
                        ["project_id"] = new Dictionary<string, object>
                        {
                            ["type"] = "string",
                            ["description"] = "The UUID of the project"
                        }
                    },
                    ["required"] = new[] { "project_id" }
                }
            },
            new AITool
            {
                Name = "get_project_budget",
                Description = "Get the estimated cost, total approved expenses, and remaining budget for a specific project.",
                Parameters = new Dictionary<string, object>
                {
                    ["type"] = "object",
                    ["properties"] = new Dictionary<string, object>
                    {
                        ["project_id"] = new Dictionary<string, object>
                        {
                            ["type"] = "string",
                            ["description"] = "The UUID of the project"
                        }
                    },
                    ["required"] = new[] { "project_id" }
                }
            },
            new AITool
            {
                Name = "get_expenses",
                Description = "List all expenses (description, amount, status) for a specific project.",
                Parameters = new Dictionary<string, object>
                {
                    ["type"] = "object",
                    ["properties"] = new Dictionary<string, object>
                    {
                        ["project_id"] = new Dictionary<string, object>
                        {
                            ["type"] = "string",
                            ["description"] = "The UUID of the project"
                        }
                    },
                    ["required"] = new[] { "project_id" }
                }
            },
            new AITool
            {
                Name = "get_site_reports",
                Description = "Get the most recent site reports (description, progress, stage, date) for a specific project.",
                Parameters = new Dictionary<string, object>
                {
                    ["type"] = "object",
                    ["properties"] = new Dictionary<string, object>
                    {
                        ["project_id"] = new Dictionary<string, object>
                        {
                            ["type"] = "string",
                            ["description"] = "The UUID of the project"
                        }
                    },
                    ["required"] = new[] { "project_id" }
                }
            },
            new AITool
            {
                Name = "list_projects",
                Description = "List all active projects with their title, status, progress, and estimated cost.",
                Parameters = new Dictionary<string, object>
                {
                    ["type"] = "object",
                    ["properties"] = new Dictionary<string, object>(),
                    ["required"] = Array.Empty<string>()
                }
            }
        };

        /// <summary>Execute a single tool call and return its result.</summary>
        public async Task<AIToolResult> ExecuteAsync(AIToolCall call, CancellationToken ct = default)
        {
            try
            {
                return call.Name switch
                {
                    "get_project_status" => await GetProjectStatusAsync(call, ct),
                    "get_project_budget" => await GetProjectBudgetAsync(call, ct),
                    "get_expenses"       => await GetExpensesAsync(call, ct),
                    "get_site_reports"   => await GetSiteReportsAsync(call, ct),
                    "list_projects"      => await ListProjectsAsync(ct),
                    _ => new AIToolResult { ToolName = call.Name, Result = $"Unknown tool: {call.Name}", Success = false }
                };
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Tool execution failed for {Tool}", call.Name);
                return new AIToolResult { ToolName = call.Name, Result = $"Error executing {call.Name}: {ex.Message}", Success = false };
            }
        }

        private async Task<AIToolResult> GetProjectStatusAsync(AIToolCall call, CancellationToken ct)
        {
            if (!call.Arguments.TryGetValue("project_id", out var idStr) || !Guid.TryParse(idStr, out var id))
                return new AIToolResult { ToolName = call.Name, Result = "Invalid project_id provided.", Success = false };

            var project = await _projects.GetByIdAsync(id, ct);
            if (project == null)
                return new AIToolResult { ToolName = call.Name, Result = $"No project found with ID {idStr}.", Success = false };

            var result = $"Project: {project.Title}\n" +
                         $"Status: {project.Status}\n" +
                         $"Progress: {project.ProgressPercent}%\n" +
                         $"Client: {project.ClientName}\n" +
                         $"Location: {project.Location}\n" +
                         $"Site Manager: {project.SiteManagerName}\n" +
                         $"Start Date: {project.StartDate:yyyy-MM-dd}\n" +
                         $"Estimated Cost: R{project.EstimatedCost:N2}\n" +
                         $"NHBRC Compliant: {(project.NhbrcCompliant ? "Yes" : "No")}\n" +
                         $"Notes: {(string.IsNullOrWhiteSpace(project.Notes) ? "None" : project.Notes)}";

            return new AIToolResult { ToolName = call.Name, Result = result };
        }

        private async Task<AIToolResult> GetProjectBudgetAsync(AIToolCall call, CancellationToken ct)
        {
            if (!call.Arguments.TryGetValue("project_id", out var idStr) || !Guid.TryParse(idStr, out var id))
                return new AIToolResult { ToolName = call.Name, Result = "Invalid project_id provided.", Success = false };

            var project = await _projects.GetByIdAsync(id, ct);
            if (project == null)
                return new AIToolResult { ToolName = call.Name, Result = $"No project found with ID {idStr}.", Success = false };

            var totalExpenses = await _expenses.GetTotalApprovedExpensesAsync(id, ct);
            var remaining = project.EstimatedCost - totalExpenses;
            var usedPercent = project.EstimatedCost > 0
                ? Math.Round(totalExpenses / project.EstimatedCost * 100, 1)
                : 0;

            var result = $"Project: {project.Title}\n" +
                         $"Estimated Budget: R{project.EstimatedCost:N2}\n" +
                         $"Total Approved Expenses: R{totalExpenses:N2} ({usedPercent}% used)\n" +
                         $"Remaining Budget: R{remaining:N2}\n" +
                         $"Budget Status: {(remaining < 0 ? "OVER BUDGET by R" + Math.Abs(remaining).ToString("N2") : "Within budget")}";

            return new AIToolResult { ToolName = call.Name, Result = result };
        }

        private async Task<AIToolResult> GetExpensesAsync(AIToolCall call, CancellationToken ct)
        {
            if (!call.Arguments.TryGetValue("project_id", out var idStr) || !Guid.TryParse(idStr, out var id))
                return new AIToolResult { ToolName = call.Name, Result = "Invalid project_id provided.", Success = false };

            var expenses = await _expenses.GetByProjectAsync(id, ct);
            if (!expenses.Any())
                return new AIToolResult { ToolName = call.Name, Result = "No expenses found for this project." };

            var lines = expenses.Select(e =>
                $"- [{e.Status}] {e.ItemDescription}: R{e.Amount:N2} (logged {e.CreatedAt:yyyy-MM-dd})");

            var total = expenses.Sum(e => e.Amount);
            var approved = expenses.Where(e => e.Status == "APPROVED").Sum(e => e.Amount);
            var pending = expenses.Where(e => e.Status == "PENDING").Sum(e => e.Amount);

            var result = $"Expenses for project ({expenses.Count} items):\n" +
                         string.Join("\n", lines) +
                         $"\n\nTotal: R{total:N2}  |  Approved: R{approved:N2}  |  Pending: R{pending:N2}";

            return new AIToolResult { ToolName = call.Name, Result = result };
        }

        private async Task<AIToolResult> GetSiteReportsAsync(AIToolCall call, CancellationToken ct)
        {
            if (!call.Arguments.TryGetValue("project_id", out var idStr) || !Guid.TryParse(idStr, out var id))
                return new AIToolResult { ToolName = call.Name, Result = "Invalid project_id provided.", Success = false };

            var reports = await _siteReports.GetByProjectAsync(id, 5, ct);
            if (!reports.Any())
                return new AIToolResult { ToolName = call.Name, Result = "No site reports found for this project." };

            var lines = reports
                .Where(r => !r.IsDeleted)
                .OrderByDescending(r => r.LoggedAt)
                .Select(r =>
                    $"- {r.LoggedAt:yyyy-MM-dd} by {r.ReportedBy}: {r.Description} " +
                    $"(Stage: {r.ConstructionStage}, Progress: {r.ProgressPercent}%)");

            return new AIToolResult
            {
                ToolName = call.Name,
                Result = $"Recent site reports:\n{string.Join("\n", lines)}"
            };
        }

        private async Task<AIToolResult> ListProjectsAsync(CancellationToken ct)
        {
            var projects = await _projects.GetAllAsync(ct);
            var active = projects.Where(p => !p.IsDeleted).OrderBy(p => p.Title).ToList();

            if (!active.Any())
                return new AIToolResult { ToolName = "list_projects", Result = "No active projects found." };

            var lines = active.Select(p =>
                $"- [{p.Status}] {p.Title} (ID: {p.Id}, Progress: {p.ProgressPercent}%, Budget: R{p.EstimatedCost:N2})");

            return new AIToolResult
            {
                ToolName = "list_projects",
                Result = $"Active projects ({active.Count}):\n{string.Join("\n", lines)}"
            };
        }
    }

    // ─── Dynamic system prompt builder ────────────────────────────────────────

    /// <summary>Builds a rich, role-aware system prompt with live data context.</summary>
    public static class AIContextBuilder
    {
        /// <summary>
        /// Builds a dynamic system prompt. When <paramref name="projectContext"/> is provided it
        /// is embedded directly into the prompt so the LLM can reference it in its answer.
        /// </summary>
        public static string Build(AIChatRequest req, string? projectContext = null)
        {
            var roleDescription = req.UserRole switch
            {
                "Admin"       => "a system administrator with full access to all modules",
                "Manager"     => "a project manager overseeing budgets, quotes, and field teams",
                "Management"  => "a senior management user with oversight of all operations",
                "SiteManager" => "a site manager responsible for on-site progress and reporting",
                "FieldWorker" => "a field worker who submits site reports and attends to tasks",
                "Office"      => "an office staff member handling quotations, invoices, and clients",
                "Client"      => "a client tracking the progress of their construction project",
                _             => "a user"
            };

            var sb = new System.Text.StringBuilder();
            sb.AppendLine("You are the Ubuhlebethu ConnectPro AI Assistant — an intelligent construction management assistant.");
            sb.AppendLine($"You are speaking with {req.UserName ?? "a user"}, who is {roleDescription}.");
            sb.AppendLine();
            sb.AppendLine("## System Navigation");
            sb.AppendLine("- **Quotations**: Request, review, and manage quotes under the Quotations tab.");
            sb.AppendLine("- **Projects**: Monitor active construction projects in the Projects section.");
            sb.AppendLine("- **Invoices**: Find and manage invoices under the Invoices tab.");
            sb.AppendLine("- **Site Reports**: Submit and view on-site progress reports in the Site Reports module.");
            sb.AppendLine("- **Expenses**: Log and approve project expenses under Project > Expenses.");
            sb.AppendLine("- **Attendance**: Mark and review attendance via the Attendance module.");
            sb.AppendLine("- **Support**: Raise and track support tickets under the Support tab.");
            sb.AppendLine();

            if (!string.IsNullOrWhiteSpace(projectContext))
            {
                sb.AppendLine("## Live Project Data");
                sb.AppendLine(projectContext);
                sb.AppendLine();
            }

            sb.AppendLine("## Tools Available");
            sb.AppendLine("You have access to the following tools to look up live data:");
            sb.AppendLine("- `get_project_status` — current status, progress, and notes for a project");
            sb.AppendLine("- `get_project_budget` — budget, total expenses, remaining balance");
            sb.AppendLine("- `get_expenses` — itemised expense list for a project");
            sb.AppendLine("- `get_site_reports` — recent site reports for a project");
            sb.AppendLine("- `list_projects` — all active projects");
            sb.AppendLine();
            sb.AppendLine("## Behaviour Rules");
            sb.AppendLine("1. When asked about specific project data (budget, expenses, progress), ALWAYS use the appropriate tool first.");
            sb.AppendLine("2. If you cannot find a project ID in the conversation, ask the user which project they mean.");
            sb.AppendLine("3. Answer concisely and professionally. Use bullet points for lists.");
            sb.AppendLine("4. If a tool call fails or returns no data, say so clearly rather than guessing.");
            sb.AppendLine("5. Never fabricate financial figures — only report what the tools return.");

            return sb.ToString();
        }
    }
}
