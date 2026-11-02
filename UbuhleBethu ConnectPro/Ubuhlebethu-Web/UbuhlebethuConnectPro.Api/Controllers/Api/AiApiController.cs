using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UbuhlebethuConnectPro.Core.Models;
using UbuhlebethuConnectPro.Core.Services.AI;

namespace UbuhlebethuConnectPro.Api.Controllers.Api
{
    // ─── Request / Response DTOs ──────────────────────────────────────────────

    /// <summary>Legacy single-turn request (backward compatible with mobile).</summary>
    public class ChatAskRequest
    {
        public string Question { get; set; } = string.Empty;
        public string? Provider { get; set; }
    }

    /// <summary>Legacy single-turn response.</summary>
    public class ChatAskResponse
    {
        public string? Answer { get; set; }
        public string? Suggestion { get; set; }
        public bool Fallback { get; set; }
    }

    public class MaterialEstimateRequest
    {
        public string Materials { get; set; } = string.Empty;
    }

    public class QuoteSuggestionRequest
    {
        public string Context { get; set; } = string.Empty;
    }

    public class AiResponse
    {
        public string Suggestion { get; set; } = string.Empty;
    }

    // ─── Multi-turn conversation DTOs ─────────────────────────────────────────

    /// <summary>
    /// Rich multi-turn conversation request.  The client sends the FULL message history
    /// on every request; the server has no session state.
    /// </summary>
    public class ConversationRequest
    {
        /// <summary>Full message history — [system?, user, assistant, user, …].</summary>
        public List<ConversationMessage> Messages { get; set; } = new();

        /// <summary>Optional project context (fills tool definitions automatically).</summary>
        public Guid? ProjectId { get; set; }

        /// <summary>Preferred provider: "gemini" | "groq" | "nvidia" | null (auto).</summary>
        public string? Provider { get; set; }
    }

    public class ConversationMessage
    {
        public string Role { get; set; } = "user";    // "user" | "assistant" | "system"
        public string Content { get; set; } = string.Empty;
    }

    public class ConversationResponse
    {
        public string Answer { get; set; } = string.Empty;
        public bool UsedFallback { get; set; }
        public string Source { get; set; } = string.Empty;
        public List<string> ToolsUsed { get; set; } = new();
    }

    // ─── Controller ───────────────────────────────────────────────────────────

    [ApiController]
    [IgnoreAntiforgeryToken]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public class AiApiController : ControllerBase
    {
        private readonly IAIService _aiService;
        private readonly GeminiAIService? _gemini;
        private readonly GroqAIService? _groq;
        private readonly NvidiaAIService? _nvidia;
        private readonly AIToolExecutor _toolExecutor;

        public AiApiController(
            IAIService aiService,
            AIToolExecutor toolExecutor,
            GeminiAIService? gemini = null,
            GroqAIService? groq = null,
            NvidiaAIService? nvidia = null)
        {
            _aiService = aiService;
            _toolExecutor = toolExecutor;
            _gemini = gemini;
            _groq = groq;
            _nvidia = nvidia;
        }

        // ─── Phase 3A+3B: Multi-turn conversation with tool calling ───────────

        /// <summary>
        /// POST api/v1/chat/conversation
        /// Accepts full message history; uses tool calling to look up live project data.
        /// </summary>
        [HttpPost("api/v1/chat/conversation")]
        [AllowAnonymous]
        public async Task<IActionResult> Conversation([FromBody] ConversationRequest request)
        {
            if (request?.Messages == null || !request.Messages.Any(m => m.Role == "user"))
                return BadRequest(new { error = "At least one user message is required." });

            var userRole = User.IsInRole("Admin") ? "Admin"
                : User.IsInRole("Manager") ? "Manager"
                : User.IsInRole("Management") ? "Management"
                : User.IsInRole("SiteManager") ? "SiteManager"
                : User.IsInRole("FieldWorker") ? "FieldWorker"
                : User.IsInRole("Office") ? "Office"
                : User.IsInRole("Client") ? "Client"
                : "User";

            var userName = User.Identity?.Name;

            var aiRequest = new AIChatRequest
            {
                Messages = request.Messages.Select(m => new AIChatMessage
                {
                    Role = m.Role,
                    Content = m.Content
                }).ToList(),
                ProjectId = request.ProjectId,
                UserRole = userRole,
                UserName = userName,
                Provider = request.Provider
            };

            // Pick the right service based on provider preference
            IAIService selectedService = _aiService;
            if (string.Equals(request.Provider, "gemini", StringComparison.OrdinalIgnoreCase) && _gemini != null)
                selectedService = _gemini;
            else if (string.Equals(request.Provider, "groq", StringComparison.OrdinalIgnoreCase) && _groq != null)
                selectedService = _groq;
            else if (string.Equals(request.Provider, "nvidia", StringComparison.OrdinalIgnoreCase) && _nvidia != null)
                selectedService = _nvidia;

            var tools = AIToolExecutor.GetAvailableTools();
            var result = await selectedService.AskWithHistoryAsync(
                aiRequest,
                tools,
                (toolCall, ct) => _toolExecutor.ExecuteAsync(toolCall, ct));

            return Ok(new ConversationResponse
            {
                Answer = result.Text,
                UsedFallback = result.UsedFallback,
                Source = result.Source,
                ToolsUsed = result.ToolsUsed
            });
        }

        // ─── Legacy single-turn endpoint (backward compatible with mobile) ────

        /// <summary>
        /// POST api/v1/chat/ask
        /// Legacy single-turn endpoint — forwards to multi-turn pipeline with history of 1.
        /// </summary>
        [HttpPost("api/v1/chat/ask")]
        [AllowAnonymous]
        public async Task<IActionResult> AskChatbot([FromBody] ChatAskRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.Question))
                return BadRequest(new ChatAskResponse { Answer = "Question is required." });

            var userRole = User.Identity?.IsAuthenticated == true
                ? (User.IsInRole("Admin") ? "Admin"
                    : User.IsInRole("Manager") ? "Manager"
                    : User.IsInRole("SiteManager") ? "SiteManager"
                    : User.IsInRole("FieldWorker") ? "FieldWorker"
                    : User.IsInRole("Office") ? "Office"
                    : User.IsInRole("Client") ? "Client"
                    : "User")
                : "User";

            var aiRequest = new AIChatRequest
            {
                Messages = new List<AIChatMessage>
                {
                    new AIChatMessage { Role = "user", Content = request.Question }
                },
                UserRole = userRole,
                UserName = User.Identity?.Name,
                Provider = request.Provider
            };

            IAIService selectedService = _aiService;
            if (string.Equals(request.Provider, "gemini", StringComparison.OrdinalIgnoreCase) && _gemini != null)
                selectedService = _gemini;
            else if (string.Equals(request.Provider, "groq", StringComparison.OrdinalIgnoreCase) && _groq != null)
                selectedService = _groq;
            else if (string.Equals(request.Provider, "nvidia", StringComparison.OrdinalIgnoreCase) && _nvidia != null)
                selectedService = _nvidia;

            var tools = AIToolExecutor.GetAvailableTools();
            var result = await selectedService.AskWithHistoryAsync(
                aiRequest,
                tools,
                (toolCall, ct) => _toolExecutor.ExecuteAsync(toolCall, ct));

            return Ok(new ChatAskResponse
            {
                Answer = result.Text,
                Suggestion = result.Text,
                Fallback = result.UsedFallback
            });
        }

        // ─── Estimate & Quote endpoints (unchanged) ───────────────────────────

        [HttpPost("api/v1/ai/estimate-materials")]
        public async Task<IActionResult> EstimateMaterials([FromBody] MaterialEstimateRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.Materials))
                return Ok(new AiResponse { Suggestion = "Estimated Cost: R 0.00" });

            var quoteReq = new QuoteRequest
            {
                ProjectDescription = request.Materials,
                ProjectType = "Material Estimation"
            };

            var result = await _aiService.EstimateAsync(quoteReq);
            var text = $"Estimated Cost: R {result.Amount:N2}. Source: {result.Source}";
            return Ok(new AiResponse { Suggestion = text });
        }

        [HttpPost("api/v1/ai/suggest-quote")]
        public async Task<IActionResult> SuggestQuote([FromBody] QuoteSuggestionRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.Context))
                return Ok(new AiResponse { Suggestion = "Standard quote estimate applies." });

            var quoteReq = new QuoteRequest
            {
                ProjectDescription = request.Context,
                ProjectType = "General Construction"
            };

            var result = await _aiService.EstimateAsync(quoteReq);
            var text = $"Suggested Quote: R {result.Amount:N2} based on scope: {request.Context} ({result.Source})";
            return Ok(new AiResponse { Suggestion = text });
        }
    }
}
