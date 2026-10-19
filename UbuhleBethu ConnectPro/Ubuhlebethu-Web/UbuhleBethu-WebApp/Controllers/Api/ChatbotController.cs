using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UbuhlebethuConnectPro.Core.Services.AI;
using UbuhlebethuConnectPro.WebApp.Models.DTOs;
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

            string context = "You are the Ubuhlebethu ConnectPro assistant. Here is how to navigate the system:\n" +
                             "- Quotations: Find, request, and manage quotes by navigating to the 'Quotations' tab on the dashboard.\n" +
                             "- Projects: To monitor ongoing projects, click on the 'Projects' section in the sidebar.\n" +
                             "- Invoices: Located under the 'Invoices' tab.\n" +
                             "- Site Reports: Site managers and field workers can view and submit site reports in the 'Site Reports' module.\n" +
                             "Be helpful, concise, and direct users to the right tabs based on their questions.";
            
            IAIService selectedService = _autoService;
            if (request.Provider == "gemini") selectedService = _gemini;
            else if (request.Provider == "groq") selectedService = _groq;
            else if (request.Provider == "nvidia") selectedService = _nvidia;

            var result = await selectedService.AskAsync(request.Question, context, "I'm sorry, I couldn't process your request right now.");
            
            return Ok(new { Answer = result.Text, Fallback = result.UsedFallback });
        }
    }
}
