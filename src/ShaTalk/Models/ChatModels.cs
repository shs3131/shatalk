using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace ShaTalk.Models;

public sealed class AiModelInfo
{
    public string Id { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public ProviderType ProviderType { get; set; }
    public bool SupportsVision { get; set; } = true;

    public string ProviderBadge => ProviderType switch
    {
        ProviderType.GoogleAiStudio => "Google AI",
        ProviderType.Claude => "Claude",
        ProviderType.OpenCode => "OpenCode",
        ProviderType.LocalAi => "Local AI",
        _ => "AI"
    };

    public string VisionBadge => SupportsVision ? "Vision" : "Text";
}

public sealed class ImageAttachment
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string FilePath { get; set; } = string.Empty;
    public string MimeType { get; set; } = "image/jpeg";
    public string CaptureLabel { get; set; } = "Screen";
    public int Width { get; set; }
    public int Height { get; set; }
    public long ByteSize { get; set; }

    [JsonIgnore]
    public string SizeDisplay => ByteSize < 1024
        ? $"{ByteSize} B"
        : $"{ByteSize / 1024.0:0.#} KB";

    public async Task<string> ToBase64Async()
    {
        if (string.IsNullOrWhiteSpace(FilePath) || !File.Exists(FilePath))
            return string.Empty;

        byte[] bytes = await File.ReadAllBytesAsync(FilePath).ConfigureAwait(false);
        return Convert.ToBase64String(bytes);
    }
}

public sealed class ChatMessage
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Role { get; set; } = "user"; // "user" or "assistant"
    public string Content { get; set; } = string.Empty;
    public DateTimeOffset Timestamp { get; set; } = DateTimeOffset.Now;
    public string ModelId { get; set; } = string.Empty;
    public string ModelDisplayName { get; set; } = string.Empty;
    public List<ImageAttachment> Attachments { get; set; } = new();

    [JsonIgnore]
    public bool IsStreaming { get; set; }

    [JsonIgnore]
    public bool IsError { get; set; }
}

public sealed class ChatSession
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = "Yeni Sohbet";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.Now;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.Now;
    public string ModelId { get; set; } = "gemini-2.5-flash";
    public List<ChatMessage> Messages { get; set; } = new();
}

public sealed class QuotaErrorInfo
{
    public string ProviderName { get; set; } = string.Empty;
    public string ModelId { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public int? RetryAfterSeconds { get; set; }
    public DateTimeOffset Timestamp { get; set; } = DateTimeOffset.Now;
}
