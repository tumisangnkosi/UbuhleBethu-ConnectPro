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
    public class GroqAIService : IAIService
    {
        private readonly HttpClient _http;
        private readonly GroqOptions _opts;
        private readonly AIRequestFactory _factory = new();
        private readonly ILogger<GroqAIService> _log;

        public GroqAIService(HttpClient http, IOptions<GroqOptions> opts, ILogger<GroqAIService> log)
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
                // Groq expects standard OpenAI format
                var body = new {
                    model = _opts.Model,
                    messages = new[] {
                        new { role = "system", content = req.Context + " Please return a JSON object with 'estimate' (number) and 'confidence' (0.0 to 1.0). Do not include markdown blocks." },
                        new { role = "user", content = req.Prompt }
                    },
                    response_format = new { type = "json_object" },
                    temperature = 0.2
                };

                var url = "https://api.groq.com/openai/v1/chat/completions";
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
                return new AIEstimateResult(decimal.Round(amount, 2), false, "Groq");
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Groq AI estimate failed.");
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

                var url = "https://api.groq.com/openai/v1/chat/completions";
                using var msg = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) };
                msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _opts.ApiKey);
                
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(TimeSpan.FromSeconds(3));
                using var resp = await _http.SendAsync(msg, cts.Token);
                if (!resp.IsSuccessStatusCode) return new AIChatResult(fallbackAnswer, true);

                using var stream = await resp.Content.ReadAsStreamAsync(cts.Token);
                using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cts.Token);
                var contentStr = doc.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString();
                
                return string.IsNullOrWhiteSpace(contentStr) ? new AIChatResult(fallbackAnswer, true) : new AIChatResult(contentStr.Trim(), false);
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Groq AI chat failed.");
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

                // Build OpenAI-compatible message list from history
                var messages = new List<object>
                {
                    new { role = "system", content = systemPrompt }
                };

                foreach (var m in request.Messages.Where(m => m.Role != "system"))
                    messages.Add(new { role = m.Role, content = m.Content });

                // Groq supports OpenAI tool use format
                object body;
                if (tools != null && tools.Count > 0)
                {
                    var toolDefs = tools.Select(t => new
                    {
                        type = "function",
                        function = new
                        {
                            name = t.Name,
                            description = t.Description,
                            parameters = t.Parameters
                        }
                    }).ToArray();

                    body = new { model = _opts.Model, messages, tools = toolDefs, temperature = 0.3 };
                }
                else
                {
                    body = new { model = _opts.Model, messages, temperature = 0.3 };
                }

                var url = "https://api.groq.com/openai/v1/chat/completions";
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(TimeSpan.FromSeconds(15));

                using var msg1 = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) };
                msg1.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _opts.ApiKey);
                using var resp1 = await _http.SendAsync(msg1, cts.Token);
                if (!resp1.IsSuccessStatusCode) return fallback;

                using var stream1 = await resp1.Content.ReadAsStreamAsync(cts.Token);
                using var doc1 = await JsonDocument.ParseAsync(stream1, cancellationToken: cts.Token);

                var choice = doc1.RootElement.GetProperty("choices")[0];
                var message = choice.GetProperty("message");
                var finishReason = choice.TryGetProperty("finish_reason", out var fr) ? fr.GetString() : null;
                var toolsUsed = new List<string>();

                // Check if the model wants to call tools
                if (finishReason == "tool_calls" && message.TryGetProperty("tool_calls", out var toolCallsEl) && toolExecutor != null)
                {
                    var toolResults = new List<AIToolResult>();
                    foreach (var tc in toolCallsEl.EnumerateArray())
                    {
                        var funcEl = tc.GetProperty("function");
                        var name = funcEl.GetProperty("name").GetString() ?? string.Empty;
                        var argsStr = funcEl.GetProperty("arguments").GetString() ?? "{}";
                        toolsUsed.Add(name);

                        var argsDict = new Dictionary<string, string>();
                        try
                        {
                            using var argsDoc = JsonDocument.Parse(argsStr);
                            foreach (var prop in argsDoc.RootElement.EnumerateObject())
                                argsDict[prop.Name] = prop.Value.ToString();
                        }
                        catch { /* ignore parse failures */ }

                        var toolCall = new AIToolCall { Name = name, Arguments = argsDict };
                        var result = await toolExecutor(toolCall, cts.Token);
                        toolResults.Add(result);

                        messages.Add(new { role = "tool", content = result.Result, tool_call_id = tc.GetProperty("id").GetString() ?? name });
                    }

                    // Second call with tool results
                    var body2 = new { model = _opts.Model, messages, temperature = 0.3 };
                    using var msg2 = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body2) };
                    msg2.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _opts.ApiKey);
                    using var resp2 = await _http.SendAsync(msg2, cts.Token);

                    if (resp2.IsSuccessStatusCode)
                    {
                        using var stream2 = await resp2.Content.ReadAsStreamAsync(cts.Token);
                        using var doc2 = await JsonDocument.ParseAsync(stream2, cancellationToken: cts.Token);
                        var finalContent = doc2.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString();
                        if (!string.IsNullOrWhiteSpace(finalContent))
                        {
                            return new AIChatResponse { Text = finalContent.Trim(), UsedFallback = false, Source = "Groq", ToolsUsed = toolsUsed };
                        }
                    }

                    // Fallback: synthesise from tool results
                    return new AIChatResponse
                    {
                        Text = string.Join("\n\n", toolResults.Select(r => r.Result)),
                        UsedFallback = false,
                        Source = "Groq (tool results)",
                        ToolsUsed = toolsUsed
                    };
                }

                // Plain text response
                var contentStr = message.TryGetProperty("content", out var contentEl) ? contentEl.GetString() : null;
                if (!string.IsNullOrWhiteSpace(contentStr))
                    return new AIChatResponse { Text = contentStr.Trim(), UsedFallback = false, Source = "Groq" };

                return fallback;
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Groq AskWithHistoryAsync failed.");
                return fallback;
            }
        }
    }
}

