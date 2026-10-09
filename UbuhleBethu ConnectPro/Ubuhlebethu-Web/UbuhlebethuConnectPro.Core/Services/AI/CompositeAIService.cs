using Microsoft.Extensions.Logging;
using System;
using System.Threading;
using System.Threading.Tasks;
using UbuhlebethuConnectPro.WebApp.Models;

namespace UbuhlebethuConnectPro.WebApp.Services.AI
{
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
    }
}
