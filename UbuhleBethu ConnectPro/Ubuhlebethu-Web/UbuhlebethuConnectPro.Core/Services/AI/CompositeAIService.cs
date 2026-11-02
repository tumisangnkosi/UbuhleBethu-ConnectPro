using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UbuhlebethuConnectPro.Core.Models;

namespace UbuhlebethuConnectPro.Core.Services.AI
{
    /// <summary>
    /// Composite AI service that cascades through Gemini → Nvidia → Groq with automatic fallback.
    /// Also handles rule-based fallback if all providers fail.
    /// </summary>
    public class CompositeAIService : IAIService
    {
        private readonly GeminiAIService _gemini;
        private readonly GroqAIService _groq;
        private readonly NvidiaAIService _nvidia;
        private readonly ILogger<CompositeAIService> _log;

        public CompositeAIService(GeminiAIService gemini, GroqAIService groq, NvidiaAIService nvidia, ILogger<CompositeAIService> log)
        {
            _gemini = gemini;
            _groq = groq;
            _nvidia = nvidia;
            _log = log;
        }

        public async Task<AIEstimateResult> EstimateAsync(QuoteRequest quote, CancellationToken ct = default)
        {
            var res = await _gemini.EstimateAsync(quote, ct);
            if (!res.UsedFallback) return res;
            
            _log.LogInformation("Gemini estimate fell back. Trying Nvidia...");
            var nvidiaRes = await _nvidia.EstimateAsync(quote, ct);
            if (!nvidiaRes.UsedFallback) return nvidiaRes;

            _log.LogInformation("Nvidia estimate fell back. Trying Groq...");
            var groqRes = await _groq.EstimateAsync(quote, ct);
            if (!groqRes.UsedFallback) return groqRes;

            return res; // Original fallback
        }

        public async Task<AIChatResult> AskAsync(string question, string context, string fallbackAnswer, CancellationToken ct = default)
        {
            var res = await _gemini.AskAsync(question, context, fallbackAnswer, ct);
            if (!res.UsedFallback) return res;

            _log.LogInformation("Gemini chat fell back. Trying Nvidia...");
            var nvidiaRes = await _nvidia.AskAsync(question, context, fallbackAnswer, ct);
            if (!nvidiaRes.UsedFallback) return nvidiaRes;

            _log.LogInformation("Nvidia chat fell back. Trying Groq...");
            var groqRes = await _groq.AskAsync(question, context, fallbackAnswer, ct);
            if (!groqRes.UsedFallback) return groqRes;

            return res; // Original fallback
        }

        public async Task<AIChatResponse> AskWithHistoryAsync(
            AIChatRequest request,
            List<AITool>? tools = null,
            Func<AIToolCall, CancellationToken, Task<AIToolResult>>? toolExecutor = null,
            CancellationToken ct = default)
        {
            // Try Gemini first (best tool calling support)
            var geminiRes = await _gemini.AskWithHistoryAsync(request, tools, toolExecutor, ct);
            if (!geminiRes.UsedFallback) return geminiRes;

            _log.LogInformation("Gemini conversational chat fell back. Trying Groq...");
            var groqRes = await _groq.AskWithHistoryAsync(request, tools, toolExecutor, ct);
            if (!groqRes.UsedFallback) return groqRes;

            _log.LogInformation("Groq conversational chat fell back. Trying Nvidia...");
            var nvidiaRes = await _nvidia.AskWithHistoryAsync(request, tools, toolExecutor, ct);
            if (!nvidiaRes.UsedFallback) return nvidiaRes;

            // All providers failed — return a helpful rule-based response
            _log.LogWarning("All AI providers fell back for AskWithHistoryAsync.");
            var lastQuestion = request.Messages.Count > 0
                ? request.Messages[^1].Content
                : string.Empty;

            return new AIChatResponse
            {
                Text = BuildRuleBasedResponse(lastQuestion, request.UserRole),
                UsedFallback = true,
                Source = "Rule-based fallback"
            };
        }

        /// <summary>
        /// Simple keyword-based fallback for when all AI providers fail.
        /// Returns navigation help and common answers.
        /// </summary>
        private static string BuildRuleBasedResponse(string question, string? userRole)
        {
            var q = question.ToLowerInvariant();

            if (q.Contains("budget") || q.Contains("remaining") || q.Contains("cost"))
                return "To check project budgets, navigate to **Projects** → select a project → **Budget & Expenses** tab. " +
                       "This shows the estimated cost, total approved expenses, and remaining balance.";

            if (q.Contains("expense") || q.Contains("spend"))
                return "To view or submit expenses, go to **Projects** → select a project → **Expenses** tab. " +
                       "Site managers can submit expenses for manager approval.";

            if (q.Contains("site report") || q.Contains("progress") || q.Contains("site"))
                return "Site reports are available under **Site Reports** in the sidebar. " +
                       "Field workers and site managers can submit and view progress reports per project.";

            if (q.Contains("quotat") || q.Contains("quote"))
                return "Quotations are managed under the **Quotations** tab. " +
                       "Clients can submit quote requests; office staff and managers can review and approve them.";

            if (q.Contains("invoice"))
                return "Invoices are found under the **Invoices** tab. " +
                       "They are generated automatically when a quotation is approved.";

            if (q.Contains("attendance") || q.Contains("clock"))
                return "Attendance is tracked under the **Attendance** module. " +
                       "Field workers can clock in/out and managers can review attendance records.";

            if (q.Contains("support") || q.Contains("help") || q.Contains("ticket"))
                return "For support tickets, navigate to **Support** in the sidebar. " +
                       "You can raise a new ticket or track an existing one.";

            return "I'm sorry, I'm currently unable to connect to my AI provider. " +
                   "Please try again in a moment, or navigate to the relevant section in the sidebar for what you need. " +
                   "Key sections: **Dashboard**, **Projects**, **Quotations**, **Invoices**, **Site Reports**, **Expenses**, **Support**.";
        }
    }
}
