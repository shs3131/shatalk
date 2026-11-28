using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using ShaTalk.Models;

namespace ShaTalk.Services.Providers;

public sealed class OpenAiCompatibleProvider : IAiProvider
{
    private readonly HttpClient _http;
    private readonly string _providerLabel;

    public ProviderType ProviderType { get; }

    public OpenAiCompatibleProvider(HttpClient http, ProviderType providerType)
    {
        _http = http;
        ProviderType = providerType;
        _providerLabel = providerType == ProviderType.LocalAi ? "Local AI" : "OpenCode";
    }

    public async IAsyncEnumerable<string> StreamChatAsync(
        ProviderConfig config,
        string modelId,
        IReadOnlyList<ChatMessage> history,
        string userPrompt,
        IReadOnlyList<ImageAttachment> attachments,
        [EnumeratorCancellation] CancellationToken ct)
    {
        string baseUrl = GetBaseUrl(config);
        if (ProviderType == ProviderType.OpenCode && string.IsNullOrWhiteSpace(config.ApiKey))
            throw new InvalidOperationException("OpenCode API key is missing.");

        var messages = new JsonArray();
        foreach (ChatMessage msg in history.TakeLast(12))
        {
            if (string.IsNullOrWhiteSpace(msg.Content)) continue;
            messages.Add(new JsonObject
            {
                ["role"] = msg.Role == "assistant" ? "assistant" : "user",
                ["content"] = msg.Content
            });
        }

        if (attachments.Count > 0)
        {
            var contentArr = new JsonArray();
            if (!string.IsNullOrWhiteSpace(userPrompt))
            {
                contentArr.Add(new JsonObject
                {
                    ["type"] = "text",
                    ["text"] = userPrompt
                });
            }

            foreach (ImageAttachment img in attachments)
            {
                string b64 = await img.ToBase64Async().ConfigureAwait(false);
                if (!string.IsNullOrEmpty(b64))
                {
                    contentArr.Add(new JsonObject
                    {
                        ["type"] = "image_url",
                        ["image_url"] = new JsonObject
                        {
                            ["url"] = $"data:{img.MimeType};base64,{b64}"
                        }
                    });
                }
            }

            messages.Add(new JsonObject
            {
                ["role"] = "user",
                ["content"] = contentArr
            });
        }
        else
        {
            messages.Add(new JsonObject
            {
                ["role"] = "user",
                ["content"] = userPrompt
            });
        }

        var payload = new JsonObject
        {
            ["model"] = modelId,
            ["stream"] = true,
            ["messages"] = messages
        };

        using var req = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/chat/completions")
        {
            Content = new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json")
        };
        if (!string.IsNullOrWhiteSpace(config.ApiKey))
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", config.ApiKey.Trim());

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
            if (string.IsNullOrEmpty(jsonData)) continue;
            if (jsonData == "[DONE]") break;

            string? chunk = ExtractDeltaText(jsonData);
            if (!string.IsNullOrEmpty(chunk))
                yield return chunk;
        }
    }

    public async Task<(bool Success, string Message)> TestConnectionAsync(ProviderConfig config, string modelId, CancellationToken ct)
    {
        string baseUrl = GetBaseUrl(config);
        using var req = new HttpRequestMessage(HttpMethod.Get, $"{baseUrl}/models");
        if (!string.IsNullOrWhiteSpace(config.ApiKey))
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", config.ApiKey.Trim());

        using HttpResponseMessage resp = await _http.SendAsync(req, ct).ConfigureAwait(false);
        if (resp.IsSuccessStatusCode)
            return (true, $"{_providerLabel} endpoint reachable.");

        string body = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        return (false, $"HTTP {(int)resp.StatusCode}: {ExtractApiMessage(body)}");
    }

    public async Task<IReadOnlyList<AiModelConfig>> FetchModelsAsync(ProviderConfig config, CancellationToken ct)
    {
        var result = new List<AiModelConfig>();
        string baseUrl = GetBaseUrl(config);

        using var req = new HttpRequestMessage(HttpMethod.Get, $"{baseUrl}/models");
        if (!string.IsNullOrWhiteSpace(config.ApiKey))
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", config.ApiKey.Trim());

        using HttpResponseMessage resp = await _http.SendAsync(req, ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
            return result;

        string json = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        JsonNode? root = JsonNode.Parse(json);
        JsonArray? data = root?["data"]?.AsArray();
        if (data == null) return result;

        foreach (JsonNode? item in data)
        {
            string? id = item?["id"]?.GetValue<string>();
            if (string.IsNullOrWhiteSpace(id)) continue;

            bool likelyVision =
                id.Contains("vision", StringComparison.OrdinalIgnoreCase) ||
                id.Contains("llava", StringComparison.OrdinalIgnoreCase) ||
                id.Contains("-vl", StringComparison.OrdinalIgnoreCase) ||
                id.Contains("gemma3", StringComparison.OrdinalIgnoreCase) ||
                id.Contains("gpt-6", StringComparison.OrdinalIgnoreCase) ||
                id.Contains("gpt-5", StringComparison.OrdinalIgnoreCase) ||
                id.Contains("gpt-4o", StringComparison.OrdinalIgnoreCase) ||
                id.Contains("gemini", StringComparison.OrdinalIgnoreCase) ||
                id.Contains("claude-", StringComparison.OrdinalIgnoreCase);

            result.Add(new AiModelConfig
            {
                Id = id,
                DisplayName = id,
                SupportsVision = likelyVision
            });
        }

        return result;
    }

    private string GetBaseUrl(ProviderConfig config)
    {
        if (!string.IsNullOrWhiteSpace(config.BaseUrl))
            return config.BaseUrl.TrimEnd('/');

        return ProviderType == ProviderType.LocalAi
            ? "http://localhost:11434/v1"
            : "https://opencode.ai/zen/v1";
    }

    private static string? ExtractDeltaText(string json)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("choices", out JsonElement choices) &&
                choices.GetArrayLength() > 0 &&
                choices[0].TryGetProperty("delta", out JsonElement delta) &&
                delta.TryGetProperty("content", out JsonElement content))
            {
                return content.GetString();
            }
        }
        catch { }
        return null;
    }

    private void ThrowMappedError(HttpResponseMessage resp, string modelId, string body)
    {
        string msg = ExtractApiMessage(body);
        int? retry = resp.Headers.RetryAfter?.Delta is TimeSpan ts ? (int)Math.Ceiling(ts.TotalSeconds) : null;

        if (resp.StatusCode == HttpStatusCode.TooManyRequests ||
            body.Contains("insufficient_quota", StringComparison.OrdinalIgnoreCase) ||
            body.Contains("rate_limit", StringComparison.OrdinalIgnoreCase) ||
            body.Contains("quota", StringComparison.OrdinalIgnoreCase))
        {
            throw new QuotaExceededException(_providerLabel, modelId, msg, retry);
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
        return string.IsNullOrWhiteSpace(body) ? "Unknown API error" : body[..Math.Min(body.Length, 240)];
    }
}
