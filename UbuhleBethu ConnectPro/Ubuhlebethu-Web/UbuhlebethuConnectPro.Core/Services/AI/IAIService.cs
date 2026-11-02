using Microsoft.Extensions.Logging;
using System.Linq;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using UbuhlebethuConnectPro.Core.Models;
using UbuhlebethuConnectPro.Core.Options;

namespace UbuhlebethuConnectPro.Core.Services.AI
{
    public record AIEstimateResult(decimal Amount, bool UsedFallback, string Source);
    public record AIChatResult(string Text, bool UsedFallback);

    public interface IAIService
    {
        Task<AIEstimateResult> EstimateAsync(QuoteRequest quote, CancellationToken ct = default);

        /// <summary>Simple single-turn chat (backward-compatible).</summary>
        Task<AIChatResult> AskAsync(string question, string context, string fallbackAnswer, CancellationToken ct = default);

        /// <summary>
        /// Multi-turn conversational chat with full history and optional tool calling.
        /// Implementations should forward the entire message history to the LLM.
        /// </summary>
        Task<AIChatResponse> AskWithHistoryAsync(
            AIChatRequest request,
            List<AITool>? tools = null,
            Func<AIToolCall, CancellationToken, Task<AIToolResult>>? toolExecutor = null,
            CancellationToken ct = default);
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

        public async Task<AIChatResponse> AskWithHistoryAsync(
            AIChatRequest request,
            List<AITool>? tools = null,
            Func<AIToolCall, CancellationToken, Task<AIToolResult>>? toolExecutor = null,
            CancellationToken ct = default)
        {
            var fallback = new AIChatResponse
            {
                Text = "I'm having trouble connecting to my AI provider. Please try again shortly.",
                UsedFallback = true,
                Source = "Rule-based fallback"
            };

            if (string.IsNullOrWhiteSpace(_opts.ApiKey)) return fallback;

            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(TimeSpan.FromSeconds(Math.Max(1, _opts.TimeoutSeconds)));

                var systemPrompt = AIContextBuilder.Build(request);

                // Build Gemini contents array from message history
                var contents = request.Messages
                    .Where(m => m.Role != "system")
                    .Select(m => (object)new
                    {
                        role = m.Role == "assistant" ? "model" : "user",
                        parts = new[] { new { text = m.Content } }
                    })
                    .ToArray();

                var toolsUsed = new List<string>();
                var url = $"https://generativelanguage.googleapis.com/v1beta/models/{_opts.Model}:generateContent";

                // ── Phase 1: Call Gemini with optional function declarations ──────────
                object body;
                if (tools != null && tools.Count > 0)
                {
                    var functionDeclarations = tools.Select(t => new
                    {
                        name = t.Name,
                        description = t.Description,
                        parameters = t.Parameters
                    }).ToArray();

                    body = new
                    {
                        systemInstruction = new { parts = new[] { new { text = systemPrompt } } },
                        contents,
                        tools = new[] { new { functionDeclarations } },
                        generationConfig = new { temperature = 0.3 }
                    };
                }
                else
                {
                    body = new
                    {
                        systemInstruction = new { parts = new[] { new { text = systemPrompt } } },
                        contents,
                        generationConfig = new { temperature = 0.3 }
                    };
                }

                using var msg1 = new HttpRequestMessage(HttpMethod.Post, url) { Content = System.Net.Http.Json.JsonContent.Create(body) };
                msg1.Headers.Add("x-goog-api-key", _opts.ApiKey);
                using var resp1 = await _http.SendAsync(msg1, cts.Token);
                if (!resp1.IsSuccessStatusCode) return fallback;

                using var stream1 = await resp1.Content.ReadAsStreamAsync(cts.Token);
                using var doc1 = await JsonDocument.ParseAsync(stream1, cancellationToken: cts.Token);

                if (!doc1.RootElement.TryGetProperty("candidates", out var cands) || cands.GetArrayLength() == 0)
                    return fallback;

                var candidate = cands[0];
                if (!candidate.TryGetProperty("content", out var content1)) return fallback;
                if (!content1.TryGetProperty("parts", out var parts1) || parts1.GetArrayLength() == 0)
                    return fallback;

                // ── Check for function calls in response ──────────────────────────────
                var functionCallParts = new List<(string name, Dictionary<string, string> args)>();
                foreach (var part in parts1.EnumerateArray())
                {
                    if (part.TryGetProperty("functionCall", out var fc))
                    {
                        var name = fc.GetProperty("name").GetString() ?? string.Empty;
                        var argsDict = new Dictionary<string, string>();
                        if (fc.TryGetProperty("args", out var argsEl))
                        {
                            foreach (var prop in argsEl.EnumerateObject())
                                argsDict[prop.Name] = prop.Value.ToString();
                        }
                        functionCallParts.Add((name, argsDict));
                    }
                }

                if (functionCallParts.Count > 0 && toolExecutor != null)
                {
                    // Execute each tool call
                    var toolResults = new List<AIToolResult>();
                    foreach (var (name, args) in functionCallParts)
                    {
                        toolsUsed.Add(name);
                        var toolCall = new AIToolCall { Name = name, Arguments = args };
                        var toolResult = await toolExecutor(toolCall, cts.Token);
                        toolResults.Add(toolResult);
                    }

                    // ── Phase 2: Feed tool results back to Gemini ─────────────────────
                    var toolResponseParts = toolResults.Select(r => (object)new
                    {
                        functionResponse = new
                        {
                            name = r.ToolName,
                            response = new { result = r.Result }
                        }
                    }).ToArray();

                    var contentsWithTools = contents
                        .Append((object)new
                        {
                            role = "model",
                            parts = parts1.EnumerateArray()
                                .Select(p => (object)new { functionCall = p.TryGetProperty("functionCall", out var fcPart) ? (object)fcPart : p })
                                .ToArray()
                        })
                        .Append((object)new { role = "user", parts = toolResponseParts })
                        .ToArray();

                    var body2 = new
                    {
                        systemInstruction = new { parts = new[] { new { text = systemPrompt } } },
                        contents = contentsWithTools,
                        generationConfig = new { temperature = 0.3 }
                    };

                    using var msg2 = new HttpRequestMessage(HttpMethod.Post, url) { Content = System.Net.Http.Json.JsonContent.Create(body2) };
                    msg2.Headers.Add("x-goog-api-key", _opts.ApiKey);
                    using var resp2 = await _http.SendAsync(msg2, cts.Token);

                    if (resp2.IsSuccessStatusCode)
                    {
                        using var stream2 = await resp2.Content.ReadAsStreamAsync(cts.Token);
                        using var doc2 = await JsonDocument.ParseAsync(stream2, cancellationToken: cts.Token);

                        if (doc2.RootElement.TryGetProperty("candidates", out var cands2) &&
                            cands2.GetArrayLength() > 0 &&
                            cands2[0].TryGetProperty("content", out var content2) &&
                            content2.TryGetProperty("parts", out var parts2) &&
                            parts2.GetArrayLength() > 0 &&
                            parts2[0].TryGetProperty("text", out var finalText))
                        {
                            return new AIChatResponse
                            {
                                Text = finalText.GetString()?.Trim() ?? string.Empty,
                                UsedFallback = false,
                                Source = "Gemini",
                                ToolsUsed = toolsUsed
                            };
                        }
                    }

                    // Phase 2 failed — synthesise answer from tool results directly
                    var synthesised = string.Join("\n\n", toolResults.Select(r => r.Result));
                    return new AIChatResponse
                    {
                        Text = synthesised,
                        UsedFallback = false,
                        Source = "Gemini (tool results)",
                        ToolsUsed = toolsUsed
                    };
                }

                // ── No tool calls — return plain text response ────────────────────────
                if (parts1[0].TryGetProperty("text", out var textEl))
                {
                    return new AIChatResponse
                    {
                        Text = textEl.GetString()?.Trim() ?? string.Empty,
                        UsedFallback = false,
                        Source = "Gemini"
                    };
                }

                return fallback;
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                _log.LogWarning(ex, "Gemini AskWithHistoryAsync failed; returning fallback.");
                return new AIChatResponse
                {
                    Text = "I'm having trouble connecting right now. Please try again.",
                    UsedFallback = true,
                    Source = "Fallback"
                };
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

            using var msg = new HttpRequestMessage(HttpMethod.Post, url) { Content = System.Net.Http.Json.JsonContent.Create(body) };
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
