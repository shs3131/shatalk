using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using ShaTalk.Models;

namespace ShaTalk.Services;

public sealed class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public string DataDirectory { get; }
    public string SettingsFilePath { get; }
    public AppSettings Current { get; private set; }

    public event EventHandler<AppSettings>? SettingsChanged;

    public SettingsService()
    {
        DataDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ShaTalk");
        Directory.CreateDirectory(DataDirectory);
        SettingsFilePath = Path.Combine(DataDirectory, "settings.json");
        Current = Load();
    }

    public AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsFilePath))
            {
                string json = File.ReadAllText(SettingsFilePath);
                AppSettings? loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                if (loaded != null)
                {
                    bool migrated = EnsureDefaults(loaded);
                    Current = loaded;
                    if (migrated) Save(loaded);
                    return loaded;
                }
            }
        }
        catch
        {
            // Fall back to fresh defaults if file is corrupted
        }

        var fresh = new AppSettings { SettingsSchemaVersion = 3 };
        Current = fresh;
        Save(fresh);
        return fresh;
    }

    public void Save(AppSettings? settings = null)
    {
        if (settings != null)
            Current = settings;

        EnsureDefaults(Current);
        string json = JsonSerializer.Serialize(Current, JsonOptions);
        File.WriteAllText(SettingsFilePath, json);
        SettingsChanged?.Invoke(this, Current);
    }

    private static bool EnsureDefaults(AppSettings s)
    {
        bool changed = false;
        s.Hotkeys ??= new HotkeyBindings();
        s.VoiceTts ??= new VoiceTtsSettings();
        s.Providers ??= AppSettings.CreateDefaultProviders();
        var defaults = AppSettings.CreateDefaultProviders();
        foreach (var kv in defaults)
        {
            if (!s.Providers.ContainsKey(kv.Key))
            {
                s.Providers[kv.Key] = kv.Value;
                changed = true;
            }
        }

        // Migrate v1 alpha settings to Nov 28, 2026 model lists while preserving API keys & custom URLs
        if (s.SettingsSchemaVersion < 2)
        {
            foreach (var kv in defaults)
            {
                if (s.Providers.TryGetValue(kv.Key, out var existing))
                {
                    existing.Models = kv.Value.Models;
                }
            }

            if (s.ActiveModelId is "gemini-2.5-flash" or "gemini-2.5-pro" or "gemini-2.0-flash" or "gemini-3.8-flash")
                s.ActiveModelId = "gemini-4-hydrogen";
            else if (s.ActiveModelId is "claude-sonnet-4-20250514" or "claude-3-5-haiku-20241022")
                s.ActiveModelId = "claude-sonnet-5-5";
            else if (s.ActiveModelId is "opencode/gpt-4o-mini")
                s.ActiveModelId = "gpt-6.2-sol";

            s.HighlightCircleMask = false;
            s.SettingsSchemaVersion = 2;
            changed = true;
        }

        // Migrate v0.1.2 default language to English ("en") once while preserving future user choices
        if (s.SettingsSchemaVersion < 3)
        {
            s.Language = "en";
            s.SettingsSchemaVersion = 3;
            changed = true;
        }

        // Migrate removed LiquidGlass / HlslGlass themes cleanly to Modern Fluent Acrylic
        if (string.Equals(s.Theme, "LiquidGlass", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(s.Theme, "HlslGlass", StringComparison.OrdinalIgnoreCase))
        {
            s.Theme = "Dark";
            changed = true;
        }
        if (string.Equals(s.BackdropStyle, "LiquidGlass", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(s.BackdropStyle, "HlslGlass", StringComparison.OrdinalIgnoreCase))
        {
            s.BackdropStyle = "Acrylic";
            changed = true;
        }

        if (s.QuickPrompts == null || s.QuickPrompts.Count == 0)
        {
            s.QuickPrompts = AppSettings.CreateDefaultQuickPrompts();
            changed = true;
        }

        return changed;
    }
}
