using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UbuhlebethuConnectPro.Core.Models;
using UbuhlebethuConnectPro.Core.Services.AI;

namespace UbuhlebethuConnectPro.Api.Controllers.Api
{
    public class ChatAskRequest
    {
        public string Question { get; set; } = string.Empty;
        public string? Provider { get; set; }
    }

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

    [ApiController]
    [IgnoreAntiforgeryToken]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public class AiApiController : ControllerBase
    {
        private readonly IAIService _aiService;
        private readonly GeminiAIService? _gemini;
        private readonly GroqAIService? _groq;
        private readonly NvidiaAIService? _nvidia;

        public AiApiController(
            IAIService aiService,
            GeminiAIService? gemini = null,
            GroqAIService? groq = null,
            NvidiaAIService? nvidia = null)
        {
            _aiService = aiService;
            _gemini = gemini;
            _groq = groq;
            _nvidia = nvidia;
        }

        [HttpPost("api/v1/chat/ask")]
        [AllowAnonymous] // Allow flexible access if token is refreshing
        public async Task<IActionResult> AskChatbot([FromBody] ChatAskRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.Question))
            {
                return BadRequest(new ChatAskResponse { Answer = "Question is required." });
            }

            string context = "You are the Ubuhlebethu ConnectPro assistant. Here is how to navigate the system:\n" +
                             "- Quotations: Find, request, and manage quotes by navigating to the 'Quotations' tab on the dashboard.\n" +
                             "- Projects: To monitor ongoing projects, click on the 'Projects' section in the sidebar.\n" +
                             "- Invoices: Located under the 'Invoices' tab.\n" +
                             "- Site Reports: Site managers and field workers can view and submit site reports in the 'Site Reports' module.\n" +
                             "Be helpful, concise, and direct users to the right tabs based on their questions.";

            IAIService selectedService = _aiService;
            if (string.Equals(request.Provider, "gemini", StringComparison.OrdinalIgnoreCase) && _gemini != null)
                selectedService = _gemini;
            else if (string.Equals(request.Provider, "groq", StringComparison.OrdinalIgnoreCase) && _groq != null)
                selectedService = _groq;
            else if (string.Equals(request.Provider, "nvidia", StringComparison.OrdinalIgnoreCase) && _nvidia != null)
                selectedService = _nvidia;

            var result = await selectedService.AskAsync(
                request.Question,
                context,
                "Ubuhlebethu ConnectPro AI Assistant is currently processing tasks using standard estimates.");

            return Ok(new ChatAskResponse
            {
                Answer = result.Text,
                Suggestion = result.Text,
                Fallback = result.UsedFallback
            });
        }

        [HttpPost("api/v1/ai/estimate-materials")]
        public async Task<IActionResult> EstimateMaterials([FromBody] MaterialEstimateRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.Materials))
            {
                return Ok(new AiResponse { Suggestion = "Estimated Cost: R 0.00" });
            }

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
            {
                return Ok(new AiResponse { Suggestion = "Standard quote estimate applies." });
            }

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
