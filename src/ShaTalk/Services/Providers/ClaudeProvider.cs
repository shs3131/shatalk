using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using ShaTalk.Models;

namespace ShaTalk.Services.Providers;

public sealed class ClaudeProvider : IAiProvider
{
    private readonly HttpClient _http;

    public ProviderType ProviderType => ProviderType.Claude;

    public ClaudeProvider(HttpClient http)
    {
        _http = http;
    }

    public async IAsyncEnumerable<string> StreamChatAsync(
        ProviderConfig config,
        string modelId,
        IReadOnlyList<ChatMessage> history,
        string userPrompt,
        IReadOnlyList<ImageAttachment> attachments,
        [EnumeratorCancellation] CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(config.ApiKey))
            throw new InvalidOperationException("Claude API key is missing.");

        string baseUrl = string.IsNullOrWhiteSpace(config.BaseUrl)
            ? "https://api.anthropic.com/v1"
            : config.BaseUrl.TrimEnd('/');

        var messages = new JsonArray();
        var recentHistory = history.TakeLast(12).ToList();
        int keepImagesFromIdx = Math.Max(0, recentHistory.Count - 4);
        for (int i = 0; i < recentHistory.Count; i++)
        {
            ChatMessage msg = recentHistory[i];
            if (string.IsNullOrWhiteSpace(msg.Content) && msg.Attachments.Count == 0) continue;

            if (i >= keepImagesFromIdx && msg.Attachments.Count > 0 && msg.Role != "assistant")
            {
                var histContent = new JsonArray();
                foreach (ImageAttachment histImg in msg.Attachments)
                {
                    string b64 = await histImg.ToBase64Async().ConfigureAwait(false);
                    if (!string.IsNullOrEmpty(b64))
                    {
                        histContent.Add(new JsonObject
                        {
                            ["type"] = "image",
                            ["source"] = new JsonObject
                            {
                                ["type"] = "base64",
                                ["media_type"] = histImg.MimeType,
                                ["data"] = b64
                            }
                        });
                    }
                }
                if (!string.IsNullOrWhiteSpace(msg.Content))
                    histContent.Add(new JsonObject { ["type"] = "text", ["text"] = msg.Content });

                messages.Add(new JsonObject
                {
                    ["role"] = "user",
                    ["content"] = histContent
                });
            }
            else if (!string.IsNullOrWhiteSpace(msg.Content))
            {
                messages.Add(new JsonObject
                {
                    ["role"] = msg.Role == "assistant" ? "assistant" : "user",
                    ["content"] = msg.Content
                });
            }
        }

        var contentArray = new JsonArray();
        foreach (ImageAttachment img in attachments)
        {
            string b64 = await img.ToBase64Async().ConfigureAwait(false);
            if (!string.IsNullOrEmpty(b64))
            {
                contentArray.Add(new JsonObject
                {
                    ["type"] = "image",
                    ["source"] = new JsonObject
                    {
                        ["type"] = "base64",
                        ["media_type"] = img.MimeType,
                        ["data"] = b64
                    }
                });
            }
        }

        if (!string.IsNullOrWhiteSpace(userPrompt))
        {
            contentArray.Add(new JsonObject
            {
                ["type"] = "text",
                ["text"] = userPrompt
            });
        }

        messages.Add(new JsonObject
        {
            ["role"] = "user",
            ["content"] = contentArray
        });

        var payload = new JsonObject
        {
            ["model"] = modelId,
            ["max_tokens"] = 4096,
            ["stream"] = true,
            ["messages"] = messages
        };

        using var req = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/messages")
        {
            Content = new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json")
        };
        req.Headers.Add("x-api-key", config.ApiKey.Trim());
        req.Headers.Add("anthropic-version", "2023-06-01");

        using HttpResponseMessage resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
        {
            string errBody = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            ThrowMappedError(resp, modelId, errBody);
        }

        await using Stream stream = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var reader = new StreamReader(stream);

        while (!reader.EndOfStream && !ct.IsCancellationRequested)
        {
            string? line = await reader.ReadLineAsync().ConfigureAwait(false);
            if (line == null) break;
            if (!line.StartsWith("data:", StringComparison.Ordinal)) continue;

            string jsonData = line[5..].Trim();
            if (string.IsNullOrEmpty(jsonData) || jsonData == "[DONE]") continue;

            string? text = ParseDeltaOrThrow(jsonData, modelId);
            if (!string.IsNullOrEmpty(text))
                yield return text;
        }
    }

    public async Task<(bool Success, string Message)> TestConnectionAsync(ProviderConfig config, string modelId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(config.ApiKey))
            return (false, "API key is required.");

        string baseUrl = string.IsNullOrWhiteSpace(config.BaseUrl)
            ? "https://api.anthropic.com/v1"
            : config.BaseUrl.TrimEnd('/');

        var payload = new JsonObject
        {
            ["model"] = string.IsNullOrWhiteSpace(modelId) ? "claude-3-5-haiku-20241022" : modelId,
            ["max_tokens"] = 8,
            ["messages"] = new JsonArray
            {
                new JsonObject { ["role"] = "user", ["content"] = "ping" }
            }
        };

        using var req = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/messages")
        {
            Content = new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json")
        };
        req.Headers.Add("x-api-key", config.ApiKey.Trim());
        req.Headers.Add("anthropic-version", "2023-06-01");

        using HttpResponseMessage resp = await _http.SendAsync(req, ct).ConfigureAwait(false);
        if (resp.IsSuccessStatusCode)
            return (true, "Claude API connected.");

        string body = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        return (false, $"HTTP {(int)resp.StatusCode}: {ExtractApiMessage(body)}");
    }

    public Task<IReadOnlyList<AiModelConfig>> FetchModelsAsync(ProviderConfig config, CancellationToken ct)
        => Task.FromResult<IReadOnlyList<AiModelConfig>>(config.Models);

    private static string? ParseDeltaOrThrow(string json, string modelId)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;
            if (!root.TryGetProperty("type", out JsonElement typeEl)) return null;
            string? eventType = typeEl.GetString();

            if (eventType == "content_block_delta" &&
                root.TryGetProperty("delta", out JsonElement delta) &&
                delta.TryGetProperty("text", out JsonElement textEl))
            {
                return textEl.GetString();
            }

            if (eventType == "error" && root.TryGetProperty("error", out JsonElement err))
            {
                string errType = err.TryGetProperty("type", out JsonElement et) ? et.GetString() ?? "" : "";
                string errMsg = err.TryGetProperty("message", out JsonElement em) ? em.GetString() ?? "Claude stream error" : "Claude stream error";
                if (errType is "rate_limit_error" or "overloaded_error")
                    throw new QuotaExceededException("Claude", modelId, errMsg);
                throw new ProviderApiException(500, errMsg);
            }
        }
        catch (QuotaExceededException) { throw; }
        catch (ProviderApiException) { throw; }
        catch { }

        return null;
    }

    private static void ThrowMappedError(HttpResponseMessage resp, string modelId, string body)
    {
        string msg = ExtractApiMessage(body);
        int? retry = resp.Headers.RetryAfter?.Delta is TimeSpan ts ? (int)Math.Ceiling(ts.TotalSeconds) : null;

        if (resp.StatusCode == HttpStatusCode.TooManyRequests ||
            (int)resp.StatusCode == 529 ||
            body.Contains("rate_limit_error", StringComparison.OrdinalIgnoreCase) ||
            body.Contains("credit", StringComparison.OrdinalIgnoreCase))
        {
            throw new QuotaExceededException("Claude", modelId, msg, retry);
        }

        throw new ProviderApiException((int)resp.StatusCode, msg);
    }

    private static string ExtractApiMessage(string body)
    {
        try
        {
            JsonNode? node = JsonNode.Parse(body);
            string? m = node?["error"]?["message"]?.GetValue<string>();
            if (!string.IsNullOrWhiteSpace(m)) return m;
        }
        catch { }
        return string.IsNullOrWhiteSpace(body) ? "Unknown Claude error" : body[..Math.Min(body.Length, 240)];
    }
}
