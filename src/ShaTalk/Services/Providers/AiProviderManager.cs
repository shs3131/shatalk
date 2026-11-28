using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using ShaTalk.Models;

namespace ShaTalk.Services.Providers;

public sealed class AiProviderManager : IDisposable
{
    private readonly HttpClient _http;
    private readonly Dictionary<ProviderType, IAiProvider> _providers;

    public AiProviderManager()
    {
        _http = new HttpClient
        {
            Timeout = TimeSpan.FromMinutes(4)
        };

        _providers = new Dictionary<ProviderType, IAiProvider>
        {
            [ProviderType.GoogleAiStudio] = new GoogleAiStudioProvider(_http),
            [ProviderType.Claude] = new ClaudeProvider(_http),
            [ProviderType.OpenCode] = new OpenAiCompatibleProvider(_http, ProviderType.OpenCode),
            [ProviderType.LocalAi] = new OpenAiCompatibleProvider(_http, ProviderType.LocalAi)
        };
    }

    public List<AiModelInfo> GetAllModels(AppSettings settings)
    {
        var list = new List<AiModelInfo>();
        foreach (ProviderType pType in new[]
        {
            ProviderType.GoogleAiStudio,
            ProviderType.Claude,
            ProviderType.OpenCode,
            ProviderType.LocalAi
        })
        {
            if (!settings.Providers.TryGetValue(pType, out ProviderConfig? cfg) || !cfg.Enabled)
                continue;

            foreach (AiModelConfig m in cfg.Models)
            {
                list.Add(new AiModelInfo
                {
                    Id = m.Id,
                    DisplayName = string.IsNullOrWhiteSpace(m.DisplayName) ? m.Id : m.DisplayName,
                    ProviderType = pType,
                    SupportsVision = m.SupportsVision
                });
            }
        }
        return list;
    }

    public AiModelInfo GetSelectedModel(AppSettings settings)
    {
        var all = GetAllModels(settings);
        return all.FirstOrDefault(m => m.Id == settings.ActiveModelId && m.ProviderType == settings.ActiveProvider)
            ?? all.FirstOrDefault(m => m.Id == settings.ActiveModelId)
            ?? all.FirstOrDefault()
            ?? new AiModelInfo
            {
                Id = "gemini-4-hydrogen",
                DisplayName = "Gemini 4 Hydrogen",
                ProviderType = ProviderType.GoogleAiStudio,
                SupportsVision = true
            };
    }

    public List<AiModelInfo> GetVisionCapableModels(AppSettings settings, string? excludeModelId = null)
    {
        return GetAllModels(settings)
            .Where(m => m.SupportsVision && !string.Equals(m.Id, excludeModelId, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    public List<AiModelInfo> GetAlternateModels(AppSettings settings, string? excludeModelId = null)
    {
        return GetAllModels(settings)
            .Where(m => !string.Equals(m.Id, excludeModelId, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    public IAsyncEnumerable<string> StreamChatAsync(
        AppSettings settings,
        AiModelInfo model,
        IReadOnlyList<ChatMessage> history,
        string userPrompt,
        IReadOnlyList<ImageAttachment> attachments,
        CancellationToken ct)
    {
        ProviderConfig cfg = settings.Providers.TryGetValue(model.ProviderType, out ProviderConfig? found)
            ? found
            : new ProviderConfig { ProviderType = model.ProviderType };

        IAiProvider provider = _providers[model.ProviderType];
        return provider.StreamChatAsync(cfg, model.Id, history, userPrompt, attachments, ct);
    }

    public Task<(bool Success, string Message)> TestConnectionAsync(AppSettings settings, ProviderType type, CancellationToken ct)
    {
        if (!settings.Providers.TryGetValue(type, out ProviderConfig? cfg))
            return Task.FromResult((false, "Provider not configured."));

        string firstModel = cfg.Models.FirstOrDefault()?.Id ?? "";
        return _providers[type].TestConnectionAsync(cfg, firstModel, ct);
    }

    public Task<IReadOnlyList<AiModelConfig>> FetchModelsAsync(AppSettings settings, ProviderType type, CancellationToken ct)
    {
        if (!settings.Providers.TryGetValue(type, out ProviderConfig? cfg))
            return Task.FromResult<IReadOnlyList<AiModelConfig>>(Array.Empty<AiModelConfig>());

        return _providers[type].FetchModelsAsync(cfg, ct);
    }

    public void Dispose()
    {
        _http.Dispose();
    }
}
