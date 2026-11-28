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

public sealed class GoogleAiStudioProvider : IAiProvider
{
    private readonly HttpClient _http;

    public ProviderType ProviderType => ProviderType.GoogleAiStudio;

    public GoogleAiStudioProvider(HttpClient http)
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
            throw new InvalidOperationException("Google AI Studio API key is missing.");

        string baseUrl = string.IsNullOrWhiteSpace(config.BaseUrl)
            ? "https://generativelanguage.googleapis.com/v1beta"
            : config.BaseUrl.TrimEnd('/');

        string url = $"{baseUrl}/models/{Uri.EscapeDataString(modelId)}:streamGenerateContent?alt=sse&key={Uri.EscapeDataString(config.ApiKey.Trim())}";

        var contents = new JsonArray();
        var recentHistory = history.TakeLast(12).ToList();
        int keepImagesFromIdx = Math.Max(0, recentHistory.Count - 4);
        for (int i = 0; i < recentHistory.Count; i++)
        {
            ChatMessage msg = recentHistory[i];
            if (string.IsNullOrWhiteSpace(msg.Content) && msg.Attachments.Count == 0)
                continue;

            var parts = new JsonArray();
            if (!string.IsNullOrWhiteSpace(msg.Content))
                parts.Add(new JsonObject { ["text"] = msg.Content });

            if (i >= keepImagesFromIdx && msg.Attachments.Count > 0)
            {
                foreach (ImageAttachment histImg in msg.Attachments)
                {
                    string b64 = await histImg.ToBase64Async().ConfigureAwait(false);
                    if (!string.IsNullOrEmpty(b64))
                    {
                        parts.Add(new JsonObject
                        {
                            ["inlineData"] = new JsonObject
                            {
                                ["mimeType"] = histImg.MimeType,
                                ["data"] = b64
                            }
                        });
                    }
                }
            }

            contents.Add(new JsonObject
            {
                ["role"] = msg.Role == "assistant" ? "model" : "user",
                ["parts"] = parts
            });
        }

        var currentParts = new JsonArray();
        if (!string.IsNullOrWhiteSpace(userPrompt))
            currentParts.Add(new JsonObject { ["text"] = userPrompt });

        foreach (ImageAttachment img in attachments)
        {
            string b64 = await img.ToBase64Async().ConfigureAwait(false);
            if (!string.IsNullOrEmpty(b64))
            {
                currentParts.Add(new JsonObject
                {
                    ["inlineData"] = new JsonObject
                    {
                        ["mimeType"] = img.MimeType,
                        ["data"] = b64
                    }
                });
            }
        }

        contents.Add(new JsonObject
        {
            ["role"] = "user",
            ["parts"] = currentParts
        });

        var payload = new JsonObject
        {
            ["contents"] = contents
        };

        using var req = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json")
        };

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

            string? chunk = ExtractTextChunk(jsonData);
            if (!string.IsNullOrEmpty(chunk))
                yield return chunk;
        }
    }

    public async Task<(bool Success, string Message)> TestConnectionAsync(ProviderConfig config, string modelId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(config.ApiKey))
            return (false, "API key is required.");

        string baseUrl = string.IsNullOrWhiteSpace(config.BaseUrl)
            ? "https://generativelanguage.googleapis.com/v1beta"
            : config.BaseUrl.TrimEnd('/');

        string url = $"{baseUrl}/models?key={Uri.EscapeDataString(config.ApiKey.Trim())}";
        using HttpResponseMessage resp = await _http.GetAsync(url, ct).ConfigureAwait(false);
        if (resp.IsSuccessStatusCode)
            return (true, "Google AI Studio connected.");

        string body = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        return (false, $"HTTP {(int)resp.StatusCode}: {ExtractApiMessage(body)}");
    }

    public async Task<IReadOnlyList<AiModelConfig>> FetchModelsAsync(ProviderConfig config, CancellationToken ct)
    {
        var result = new List<AiModelConfig>();
        if (string.IsNullOrWhiteSpace(config.ApiKey))
            return result;

        string baseUrl = string.IsNullOrWhiteSpace(config.BaseUrl)
            ? "https://generativelanguage.googleapis.com/v1beta"
            : config.BaseUrl.TrimEnd('/');

        string url = $"{baseUrl}/models?key={Uri.EscapeDataString(config.ApiKey.Trim())}";
        using HttpResponseMessage resp = await _http.GetAsync(url, ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
            return result;

        string json = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        JsonNode? root = JsonNode.Parse(json);
        JsonArray? models = root?["models"]?.AsArray();
        if (models == null) return result;

        foreach (JsonNode? m in models)
        {
            string? fullName = m?["name"]?.GetValue<string>();
            if (string.IsNullOrWhiteSpace(fullName)) continue;

            string id = fullName.StartsWith("models/", StringComparison.Ordinal) ? fullName[7..] : fullName;
            if (!id.Contains("gemini", StringComparison.OrdinalIgnoreCase)) continue;

            string display = m?["displayName"]?.GetValue<string>() ?? id;
            result.Add(new AiModelConfig
            {
                Id = id,
                DisplayName = display,
                SupportsVision = true
            });
        }

        return result;
    }

    private static string? ExtractTextChunk(string json)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("candidates", out JsonElement candidates) &&
                candidates.GetArrayLength() > 0 &&
                candidates[0].TryGetProperty("content", out JsonElement content) &&
                content.TryGetProperty("parts", out JsonElement parts))
            {
                var sb = new StringBuilder();
                foreach (JsonElement p in parts.EnumerateArray())
                {
                    if (p.TryGetProperty("text", out JsonElement textEl))
                        sb.Append(textEl.GetString());
                }
                return sb.ToString();
            }
        }
        catch
        {
            // Ignore partial chunk errors
        }
        return null;
    }

    private static void ThrowMappedError(HttpResponseMessage resp, string modelId, string body)
    {
        string msg = ExtractApiMessage(body);
        int? retry = resp.Headers.RetryAfter?.Delta is TimeSpan ts ? (int)Math.Ceiling(ts.TotalSeconds) : null;

        if (resp.StatusCode == HttpStatusCode.TooManyRequests ||
            body.Contains("RESOURCE_EXHAUSTED", StringComparison.OrdinalIgnoreCase) ||
            body.Contains("quota", StringComparison.OrdinalIgnoreCase))
        {
            throw new QuotaExceededException("Google AI Studio", modelId, msg, retry);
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
