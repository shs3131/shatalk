using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ShaTalk.Models;

namespace ShaTalk.Services.Providers;

public sealed class QuotaExceededException : Exception
{
    public string ProviderName { get; }
    public string ModelId { get; }
    public int? RetryAfterSeconds { get; }

    public QuotaExceededException(string providerName, string modelId, string message, int? retryAfterSeconds = null)
        : base(message)
    {
        ProviderName = providerName;
        ModelId = modelId;
        RetryAfterSeconds = retryAfterSeconds;
    }
}

public sealed class ProviderApiException : Exception
{
    public int StatusCode { get; }
    public ProviderApiException(int statusCode, string message) : base(message)
    {
        StatusCode = statusCode;
    }
}

public interface IAiProvider
{
    ProviderType ProviderType { get; }

    IAsyncEnumerable<string> StreamChatAsync(
        ProviderConfig config,
        string modelId,
        IReadOnlyList<ChatMessage> history,
        string userPrompt,
        IReadOnlyList<ImageAttachment> attachments,
        CancellationToken ct);

    Task<(bool Success, string Message)> TestConnectionAsync(
        ProviderConfig config,
        string modelId,
        CancellationToken ct);

    Task<IReadOnlyList<AiModelConfig>> FetchModelsAsync(
        ProviderConfig config,
        CancellationToken ct);
}
