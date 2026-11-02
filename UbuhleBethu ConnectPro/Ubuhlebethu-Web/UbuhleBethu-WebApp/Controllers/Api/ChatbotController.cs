using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UbuhlebethuConnectPro.Core.Services.AI;
using UbuhlebethuConnectPro.WebApp.Models.DTOs;
using System.Security.Claims;
using System.Threading.Tasks;

namespace UbuhlebethuConnectPro.WebApp.Controllers.Api
{
    [ApiController]
    [Route("api/[controller]")]
    public class ChatbotController : ControllerBase
    {
        private readonly IAIService _autoService;
        private readonly GeminiAIService _gemini;
        private readonly GroqAIService _groq;
        private readonly NvidiaAIService _nvidia;

        public ChatbotController(IAIService autoService, GeminiAIService gemini, GroqAIService groq, NvidiaAIService nvidia)
        {
            _autoService = autoService;
            _gemini = gemini;
            _groq = groq;
            _nvidia = nvidia;
        }

        [HttpPost("ask")]
        [Authorize]
        public async Task<IActionResult> Ask([FromBody] UbuhlebethuConnectPro.WebApp.Models.DTOs.ChatRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Question))
                return BadRequest("Question is required.");

            var userRole = User.FindFirstValue(ClaimTypes.Role) ?? "User";
            var userName = User.Identity?.Name ?? "User";

            var chatReq = new AIChatRequest
            {
                UserRole = userRole,
                UserName = userName
            };

            var dynamicContext = AIContextBuilder.Build(chatReq);

            IAIService selectedService = _autoService;
            if (request.Provider == "gemini") selectedService = _gemini;
            else if (request.Provider == "groq") selectedService = _groq;
            else if (request.Provider == "nvidia") selectedService = _nvidia;

            var result = await selectedService.AskAsync(
                request.Question, 
                dynamicContext, 
                "I'm sorry, I couldn't process your request right now. Please try again or navigate using the dashboard tabs.");

            return Ok(new { Answer = result.Text, Fallback = result.UsedFallback });
        }
    }
}
