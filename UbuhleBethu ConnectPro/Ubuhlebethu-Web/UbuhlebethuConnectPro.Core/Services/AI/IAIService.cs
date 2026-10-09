using Microsoft.Extensions.Logging;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using UbuhlebethuConnectPro.WebApp.Models;
using UbuhlebethuConnectPro.WebApp.Options;

namespace UbuhlebethuConnectPro.WebApp.Services.AI
{
    public record AIEstimateResult(decimal Amount, bool UsedFallback, string Source);
    public record AIChatResult(string Text, bool UsedFallback);

    public interface IAIService
    {
        Task<AIEstimateResult> EstimateAsync(QuoteRequest quote, CancellationToken ct = default);
        Task<AIChatResult> AskAsync(string question, string context, string fallbackAnswer, CancellationToken ct = default);
    }

    /// <summary>
    /// Google Gemini integration. The API key lives only on the server. Any timeout, error or
    /// low-confidence answer returns a fallback so core business flows never depend on the AI (NFR-06).
    /// </summary>
    public class GeminiAIService : IAIService
    {
        private readonly HttpClient _http;
        private readonly GeminiOptions _opts;
        private readonly AIRequestFactory _factory = new();
        private readonly ILogger<GeminiAIService> _log;

        public GeminiAIService(HttpClient http, IOptions<GeminiOptions> opts, ILogger<GeminiAIService> log)
        {
            _http = http; _opts = opts.Value; _log = log;
        }

        public async Task<AIEstimateResult> EstimateAsync(QuoteRequest quote, CancellationToken ct = default)
        {
            var fallback = new AIEstimateResult(RuleBasedEstimator.Estimate(quote), true, "Rule-based fallback");
            if (string.IsNullOrWhiteSpace(_opts.ApiKey)) return fallback;

            try
            {
                var req = _factory.Create(AIRequestType.QuotationEstimate, quote);
                var text = await CallGeminiAsync(req, ct);
                if (text == null) return fallback;

                using var doc = JsonDocument.Parse(text);
                var root = doc.RootElement;
                var amount = root.GetProperty("estimate").GetDecimal();
                var confidence = root.TryGetProperty("confidence", out var c) ? c.GetDouble() : 0.5;
                if (amount <= 0 || confidence < 0.5) return fallback; // low-confidence -> fallback
                return new AIEstimateResult(decimal.Round(amount, 2), false, "Gemini");
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                _log.LogWarning(ex, "AI estimate failed; using rule-based fallback.");
                return fallback;
            }
        }

        public async Task<AIChatResult> AskAsync(string question, string context, string fallbackAnswer, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(_opts.ApiKey)) return new AIChatResult(fallbackAnswer, true);
            try
            {
                var req = _factory.Create(AIRequestType.ChatbotQuery, (question, context));
                var text = await CallGeminiAsync(req, ct, expectJson: false);
                return string.IsNullOrWhiteSpace(text) ? new AIChatResult(fallbackAnswer, true) : new AIChatResult(text.Trim(), false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                _log.LogWarning(ex, "AI chat failed; using fallback answer.");
                return new AIChatResult(fallbackAnswer, true);
            }
        }

        private async Task<string?> CallGeminiAsync(AIRequest req, CancellationToken ct, bool expectJson = true)
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(Math.Max(1, _opts.TimeoutSeconds)));

            var url = $"https://generativelanguage.googleapis.com/v1beta/models/{_opts.Model}:generateContent";
            var body = new
            {
                systemInstruction = new { parts = new[] { new { text = req.Context } } },
                contents = new[] { new { role = "user", parts = new[] { new { text = req.Prompt } } } },
                generationConfig = expectJson
                    ? (object)new { responseMimeType = "application/json", temperature = 0.2 }
                    : new { temperature = 0.3 }
            };

            using var msg = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) };
            msg.Headers.Add("x-goog-api-key", _opts.ApiKey); // key sent in a header, never in the URL/logs
            using var resp = await _http.SendAsync(msg, cts.Token);
            if (!resp.IsSuccessStatusCode) return null;

            using var stream = await resp.Content.ReadAsStreamAsync(cts.Token);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cts.Token);
            
            if (!doc.RootElement.TryGetProperty("candidates", out var candidates) || candidates.GetArrayLength() == 0)
                return null;
                
            if (!candidates[0].TryGetProperty("content", out var content) || 
                !content.TryGetProperty("parts", out var parts) || 
                parts.GetArrayLength() == 0 ||
                !parts[0].TryGetProperty("text", out var text))
            {
                return null;
            }
            
            return text.GetString();
        }
    }
}
