using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace ShaTalk.Models;

public enum CaptureMode
{
    Circle,
    Rectangle,
    ActiveWindow,
    FullScreen
}

public enum ProviderType
{
    GoogleAiStudio,
    Claude,
    OpenCode,
    LocalAi
}

public enum PanelLayoutMode
{
    BottomRight,
    Spotlight
}

public sealed class HotkeyBindings
{
    public bool Enabled { get; set; } = true;
    public string CircleCapture { get; set; } = "Alt+S";
    public bool CircleEnabled { get; set; } = true;
    public string RectangleCapture { get; set; } = "Alt+R";
    public bool RectangleEnabled { get; set; } = true;
    public string ActiveWindowCapture { get; set; } = "Alt+W";
    public bool ActiveWindowEnabled { get; set; } = true;
    public string FullScreenCapture { get; set; } = "Alt+F";
    public bool FullScreenEnabled { get; set; } = true;
    public string TogglePanel { get; set; } = "Alt+Space";
    public bool TogglePanelEnabled { get; set; } = true;
}

public sealed class ProviderConfig
{
    public ProviderType ProviderType { get; set; }
    public bool Enabled { get; set; } = true;
    public string ApiKey { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = string.Empty;
    public List<AiModelConfig> Models { get; set; } = new();
}

public sealed class AiModelConfig
{
    public string Id { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public bool SupportsVision { get; set; } = true;
    public bool IsDefault { get; set; }
}

public sealed class QuickPromptConfig
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string TitleTr { get; set; } = string.Empty;
    public string TitleEn { get; set; } = string.Empty;
    public string PromptTr { get; set; } = string.Empty;
    public string PromptEn { get; set; } = string.Empty;
    public string IconGlyph { get; set; } = "\uE8BD";
    public bool IsBuiltIn { get; set; }

    public string GetTitle(string lang) => lang == "tr" ? TitleTr : TitleEn;

    public string GetPrompt(string lang) => lang == "tr" ? PromptTr : PromptEn;
}

public sealed class VoiceTtsSettings
{
    public bool Enabled { get; set; }
    public string TurkishModelPath { get; set; } = string.Empty;
    public string EnglishModelPath { get; set; } = string.Empty;
    public double SpeechRate { get; set; } = 1.0;
    public bool AutoSpeakReplies { get; set; }
}

public sealed class AppSettings
{
    public int SettingsSchemaVersion { get; set; } = 0;
    public string Language { get; set; } = "en";
    public string Theme { get; set; } = "Dark"; // Dark, Light, System, LiquidGlass, HlslGlass
    public bool TransparentMode { get; set; } = true;
    public string BackdropStyle { get; set; } = "Acrylic"; // Acrylic, Mica, LiquidGlass, HlslGlass, Solid
    public PanelLayoutMode PanelMode { get; set; } = PanelLayoutMode.BottomRight;
    public bool AlwaysOnTop { get; set; } = true;
    public bool ExcludeFromScreenShare { get; set; } = false;
    public bool AnimationsEnabled { get; set; } = true;
    public bool MinimizeToTrayOnClose { get; set; } = true;

    public CaptureMode DefaultCaptureMode { get; set; } = CaptureMode.Circle;
    public bool GeminiStarGlow { get; set; } = true;
    public bool HighlightCircleMask { get; set; } = false;
    public int CaptureMaxDimension { get; set; } = 1600;
    public int CaptureJpegQuality { get; set; } = 85;
    public int MaxAttachmentsPerMessage { get; set; } = 5;

    public string ActiveModelId { get; set; } = "gemini-4-hydrogen";
    public ProviderType ActiveProvider { get; set; } = ProviderType.GoogleAiStudio;

    public HotkeyBindings Hotkeys { get; set; } = new();
    public VoiceTtsSettings VoiceTts { get; set; } = new();

    public Dictionary<ProviderType, ProviderConfig> Providers { get; set; } = CreateDefaultProviders();
    public List<QuickPromptConfig> QuickPrompts { get; set; } = CreateDefaultQuickPrompts();

    public static Dictionary<ProviderType, ProviderConfig> CreateDefaultProviders() => new()
    {
        [ProviderType.GoogleAiStudio] = new ProviderConfig
        {
            ProviderType = ProviderType.GoogleAiStudio,
            Enabled = true,
            BaseUrl = "https://generativelanguage.googleapis.com/v1beta",
            Models = new List<AiModelConfig>
            {
                new() { Id = "gemini-4-hydrogen", DisplayName = "Gemini 4 Hydrogen", SupportsVision = true, IsDefault = true },
                new() { Id = "gemini-4-neon", DisplayName = "Gemini 4 Neon", SupportsVision = true },
                new() { Id = "gemini-4-carbon", DisplayName = "Gemini 4 Carbon", SupportsVision = true },
                new() { Id = "gemini-3.8-flash", DisplayName = "Gemini 3.8 Flash", SupportsVision = true },
                new() { Id = "gemini-3.5-flash-lite", DisplayName = "Gemini 3.5 Flash-Lite", SupportsVision = true },
                new() { Id = "gemini-3.1-pro", DisplayName = "Gemini 3.1 Pro", SupportsVision = true }
            }
        },
        [ProviderType.Claude] = new ProviderConfig
        {
            ProviderType = ProviderType.Claude,
            Enabled = true,
            BaseUrl = "https://api.anthropic.com/v1",
            Models = new List<AiModelConfig>
            {
                new() { Id = "claude-sonnet-5-5", DisplayName = "Claude Sonnet 5.5", SupportsVision = true, IsDefault = true },
                new() { Id = "claude-opus-5-5", DisplayName = "Claude Opus 5.5", SupportsVision = true },
                new() { Id = "claude-haiku-5-5", DisplayName = "Claude Haiku 5.5", SupportsVision = true },
                new() { Id = "claude-fable-5-2", DisplayName = "Claude Fable 5.2", SupportsVision = true }
            }
        },
        [ProviderType.OpenCode] = new ProviderConfig
        {
            ProviderType = ProviderType.OpenCode,
            Enabled = true,
            BaseUrl = "https://opencode.ai/zen/v1",
            Models = new List<AiModelConfig>
            {
                new() { Id = "gpt-6.2-sol", DisplayName = "GPT-6.2 Sol", SupportsVision = true, IsDefault = true },
                new() { Id = "gpt-6.2-astra", DisplayName = "GPT-6.2 Astra", SupportsVision = true },
                new() { Id = "gpt-6.1-terra", DisplayName = "GPT-6.1 Terra (Vision)", SupportsVision = true },
                new() { Id = "gpt-6-luna", DisplayName = "GPT-6 Luna", SupportsVision = true },
                new() { Id = "gpt-oss-20b", DisplayName = "GPT-OSS 20B (Text)", SupportsVision = false }
            }
        },
        [ProviderType.LocalAi] = new ProviderConfig
        {
            ProviderType = ProviderType.LocalAi,
            Enabled = true,
            ApiKey = "ollama",
            BaseUrl = "http://localhost:11434/v1",
            Models = new List<AiModelConfig>
            {
                new() { Id = "gemma3:4b", DisplayName = "Local Gemma 3 4B", SupportsVision = true, IsDefault = true },
                new() { Id = "qwen3-vl:8b", DisplayName = "Local Qwen3-VL 8B", SupportsVision = true },
                new() { Id = "gpt-oss-20b", DisplayName = "Local GPT-OSS 20B (Text)", SupportsVision = false },
                new() { Id = "qwen2.5-coder:7b", DisplayName = "Local Qwen 2.5 Coder 7B (Text)", SupportsVision = false },
                new() { Id = "llava:latest", DisplayName = "Local LLaVA Vision", SupportsVision = true }
            }
        }
    };

    public static List<QuickPromptConfig> CreateDefaultQuickPrompts() => new()
    {
        new QuickPromptConfig
        {
            Id = "explain",
            TitleTr = "Bunu açıkla",
            TitleEn = "Explain this",
            PromptTr = "Ekrandaki seçili alanı net, adım adım ve anlaşılır şekilde açıkla.",
            PromptEn = "Explain the selected screen area clearly and concisely step by step.",
            IconGlyph = "\uE946",
            IsBuiltIn = true
        },
        new QuickPromptConfig
        {
            Id = "find-bug",
            TitleTr = "Hatayı bul",
            TitleEn = "Find the bug",
            PromptTr = "Bu görüntüdeki veya koddaki hatayı tespit et, nedenini ve çözümünü göster.",
            PromptEn = "Identify the bug or error in this capture, explain the root cause, and provide the fix.",
            IconGlyph = "\uEBE8",
            IsBuiltIn = true
        },
        new QuickPromptConfig
        {
            Id = "summarize",
            TitleTr = "Kısaca özetle",
            TitleEn = "Summarize briefly",
            PromptTr = "Seçili alandaki içeriği 3-5 maddede kısaca özetle.",
            PromptEn = "Summarize the content in the selected area in 3-5 brief bullet points.",
            IconGlyph = "\uE8FD",
            IsBuiltIn = true
        },
        new QuickPromptConfig
        {
            Id = "translate-en",
            TitleTr = "İngilizceye çevir",
            TitleEn = "Translate to English",
            PromptTr = "Görseldeki metni doğal ve akıcı İngilizceye çevir.",
            PromptEn = "Translate the text in this image into natural, fluent English (or explain if already English).",
            IconGlyph = "\uE8C1",
            IsBuiltIn = true
        },
        new QuickPromptConfig
        {
            Id = "translate-tr",
            TitleTr = "Türkçeye çevir",
            TitleEn = "Translate to Turkish",
            PromptTr = "Görseldeki metni doğal ve akıcı Türkçeye çevir.",
            PromptEn = "Translate the text in this image into natural, fluent Turkish.",
            IconGlyph = "\uF2B7",
            IsBuiltIn = true
        }
    };
}
