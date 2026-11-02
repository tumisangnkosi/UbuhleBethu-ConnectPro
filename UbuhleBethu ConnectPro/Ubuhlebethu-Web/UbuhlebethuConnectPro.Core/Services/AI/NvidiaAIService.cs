using Microsoft.Extensions.Logging;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using UbuhlebethuConnectPro.Core.Models;
using UbuhlebethuConnectPro.Core.Options;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using System;

namespace UbuhlebethuConnectPro.Core.Services.AI
{
    public class NvidiaAIService : IAIService
    {
        private readonly HttpClient _http;
        private readonly NvidiaOptions _opts;
        private readonly AIRequestFactory _factory = new();
        private readonly ILogger<NvidiaAIService> _log;

        public NvidiaAIService(HttpClient http, IOptions<NvidiaOptions> opts, ILogger<NvidiaAIService> log)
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
                var body = new {
                    model = _opts.Model,
                    messages = new[] {
                        new { role = "system", content = req.Context + " Please return a JSON object with 'estimate' (number) and 'confidence' (0.0 to 1.0). Do not include markdown blocks." },
                        new { role = "user", content = req.Prompt }
                    },
                    temperature = 0.2
                };

                var url = "https://integrate.api.nvidia.com/v1/chat/completions";
                using var msg = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) };
                msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _opts.ApiKey);
                
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(TimeSpan.FromSeconds(3));
                using var resp = await _http.SendAsync(msg, cts.Token);
                if (!resp.IsSuccessStatusCode) return fallback;

                using var stream = await resp.Content.ReadAsStreamAsync(cts.Token);
                using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cts.Token);
                
                var contentStr = doc.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString();
                if (string.IsNullOrWhiteSpace(contentStr)) return fallback;

                using var innerDoc = JsonDocument.Parse(contentStr);
                var amount = innerDoc.RootElement.GetProperty("estimate").GetDecimal();
                var confidence = innerDoc.RootElement.TryGetProperty("confidence", out var c) ? c.GetDouble() : 0.5;
                if (amount <= 0 || confidence < 0.5) return fallback; 
                return new AIEstimateResult(decimal.Round(amount, 2), false, "Nvidia");
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Nvidia AI estimate failed.");
                return fallback;
            }
        }

        public async Task<AIChatResult> AskAsync(string question, string context, string fallbackAnswer, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(_opts.ApiKey)) return new AIChatResult(fallbackAnswer, true);
            try
            {
                var req = _factory.Create(AIRequestType.ChatbotQuery, (question, context));
                var body = new {
                    model = _opts.Model,
                    messages = new[] {
                        new { role = "system", content = req.Context },
                        new { role = "user", content = req.Prompt }
                    },
                    temperature = 0.3
                };

                var url = "https://integrate.api.nvidia.com/v1/chat/completions";
                using var msg = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) };
                msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _opts.ApiKey);
                
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(TimeSpan.FromSeconds(10)); // longer timeout for chatbot
                using var resp = await _http.SendAsync(msg, cts.Token);
                if (!resp.IsSuccessStatusCode) {
                    var err = await resp.Content.ReadAsStringAsync();
                    _log.LogWarning("Nvidia API returned non-success: {0}", err);
                    return new AIChatResult(fallbackAnswer, true);
                }

                using var stream = await resp.Content.ReadAsStreamAsync(cts.Token);
                using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cts.Token);
                var contentStr = doc.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString();
                
                return string.IsNullOrWhiteSpace(contentStr) ? new AIChatResult(fallbackAnswer, true) : new AIChatResult(contentStr.Trim(), false);
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Nvidia AI chat failed.");
                return new AIChatResult(fallbackAnswer, true);
            }
        }

        public async Task<AIChatResponse> AskWithHistoryAsync(
            AIChatRequest request,
            List<AITool>? tools = null,
            Func<AIToolCall, CancellationToken, Task<AIToolResult>>? toolExecutor = null,
            CancellationToken ct = default)
        {
            var fallback = new AIChatResponse
            {
                Text = "I'm having trouble connecting. Please try again.",
                UsedFallback = true,
                Source = "Fallback"
            };

            if (string.IsNullOrWhiteSpace(_opts.ApiKey)) return fallback;

            try
            {
                var systemPrompt = AIContextBuilder.Build(request);

                var messages = new List<object>
                {
                    new { role = "system", content = systemPrompt }
                };
                foreach (var m in request.Messages.Where(m => m.Role != "system"))
                    messages.Add(new { role = m.Role, content = m.Content });

                var body = new { model = _opts.Model, messages, temperature = 0.3 };
                var url = "https://integrate.api.nvidia.com/v1/chat/completions";

                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(TimeSpan.FromSeconds(20));

                using var msg1 = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) };
                msg1.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _opts.ApiKey);
                using var resp1 = await _http.SendAsync(msg1, cts.Token);
                if (!resp1.IsSuccessStatusCode) return fallback;

                using var stream1 = await resp1.Content.ReadAsStreamAsync(cts.Token);
                using var doc1 = await JsonDocument.ParseAsync(stream1, cancellationToken: cts.Token);
                var contentStr = doc1.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString();

                if (!string.IsNullOrWhiteSpace(contentStr))
                    return new AIChatResponse { Text = contentStr.Trim(), UsedFallback = false, Source = "Nvidia" };

                return fallback;
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Nvidia AskWithHistoryAsync failed.");
                return fallback;
            }
        }
    }
}
