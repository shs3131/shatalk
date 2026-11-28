using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using ShaTalk.Models;
using ShaTalk.Services;
using ShaTalk.Services.Providers;
using Windows.System;
using Windows.UI.Core;

namespace ShaTalk.Views;

public sealed class QuickPromptListItem
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
}

public sealed partial class SettingsView : UserControl
{
    private SettingsService? _settingsService;
    private LocalizationService? _loc;
    private AiProviderManager? _providerManager;
    private AppSettings? _workingSettings;
    private Button? _recordingButton;
    private bool _isLoading;

    public event EventHandler? CloseRequested;
    public event EventHandler? SettingsApplied;
    public event EventHandler? ClearChatsRequested;

    public SettingsView()
    {
        InitializeComponent();
    }

    public void Initialize(SettingsService settingsService, LocalizationService loc, AiProviderManager providerManager)
    {
        _settingsService = settingsService;
        _loc = loc;
        _providerManager = providerManager;
        ReloadFromSettings();
    }

    public void ReloadFromSettings()
    {
        if (_settingsService == null || _loc == null) return;

        _isLoading = true;
        try
        {
            AppSettings s = _settingsService.Current;
            _workingSettings = s;
            _recordingButton = null;

            ApplyLocalization();

            SelectComboTag(CmbLanguage, s.Language);
            SelectComboTag(CmbTheme, s.Theme);
            SelectComboTag(CmbPanelMode, s.PanelMode.ToString());
            SelectComboTag(CmbBackdropStyle, s.BackdropStyle);
            SelectComboTag(CmbDefaultCapture, s.DefaultCaptureMode.ToString());

            TglTransparentMode.IsOn = s.TransparentMode;
            TglAlwaysOnTop.IsOn = s.AlwaysOnTop;
            TglStealthMode.IsOn = s.ExcludeFromScreenShare;
            TglAnimations.IsOn = s.AnimationsEnabled;
            TglGeminiStar.IsOn = s.GeminiStarGlow;

            SldQuality.Value = s.CaptureJpegQuality;
            SldMaxDim.Value = s.CaptureMaxDimension;

            TglHotkeysMaster.IsOn = s.Hotkeys.Enabled;
            TglHkCircle.IsOn = s.Hotkeys.CircleEnabled;
            TglHkRect.IsOn = s.Hotkeys.RectangleEnabled;
            TglHkWindow.IsOn = s.Hotkeys.ActiveWindowEnabled;
            TglHkFull.IsOn = s.Hotkeys.FullScreenEnabled;
            TglHkToggle.IsOn = s.Hotkeys.TogglePanelEnabled;

            BtnRecCircle.Content = s.Hotkeys.CircleCapture;
            BtnRecRect.Content = s.Hotkeys.RectangleCapture;
            BtnRecWindow.Content = s.Hotkeys.ActiveWindowCapture;
            BtnRecFull.Content = s.Hotkeys.FullScreenCapture;
            BtnRecToggle.Content = s.Hotkeys.TogglePanel;
            UpdateHotkeyRowsEnabledState();

            if (s.Providers.TryGetValue(ProviderType.GoogleAiStudio, out ProviderConfig? g))
            {
                TxtGoogleKey.Password = g.ApiKey;
                TxtGoogleModels.Text = FormatModelsList(g.Models);
            }
            if (s.Providers.TryGetValue(ProviderType.Claude, out ProviderConfig? c))
            {
                TxtClaudeKey.Password = c.ApiKey;
                TxtClaudeModels.Text = FormatModelsList(c.Models);
            }
            if (s.Providers.TryGetValue(ProviderType.OpenCode, out ProviderConfig? o))
            {
                TxtOpenCodeUrl.Text = o.BaseUrl;
                TxtOpenCodeKey.Password = o.ApiKey;
                TxtOpenCodeModels.Text = FormatModelsList(o.Models);
            }
            if (s.Providers.TryGetValue(ProviderType.LocalAi, out ProviderConfig? l))
            {
                TxtLocalUrl.Text = l.BaseUrl;
                TxtLocalModels.Text = FormatModelsList(l.Models);
            }

            RefreshQuickPromptsList();

            TxtTrVoicePath.Text = s.VoiceTts.TurkishModelPath;
            TxtEnVoicePath.Text = s.VoiceTts.EnglishModelPath;
            TglAutoSpeak.IsOn = s.VoiceTts.AutoSpeakReplies;

            RefreshRamLabel();
            TxtDataPathHint.Text = _settingsService.DataDirectory;
            TxtSaveStatus.Visibility = Visibility.Collapsed;
        }
        finally
        {
            _isLoading = false;
        }
    }

    public void ApplyLocalization()
    {
        if (_loc == null) return;

        TxtSettingsTitle.Text = _loc["Settings"];
        TxtSaveButton.Text = _loc["SaveSettings"];
        LblGeneral.Text = _loc["SettingsGeneral"];
        LblLanguage.Text = _loc["Language"];
        LblTheme.Text = _loc["Theme"];
        CmbThemeDark.Content = _loc["ThemeDark"];
        CmbThemeLight.Content = _loc["ThemeLight"];
        CmbThemeSystem.Content = _loc["ThemeSystem"];
        CmbThemeLiquidGlass.Content = _loc["ThemeLiquidGlass"];
        CmbThemeHlslGlass.Content = _loc["ThemeHlslGlass"];
        LblPanelMode.Text = _loc["PanelPosition"];
        CmbModeBottomRight.Content = _loc["CompactMode"];
        CmbModeSpotlight.Content = _loc["SpotlightMode"];
        LblBackdropStyle.Text = _loc["BackdropStyle"];
        TglTransparentMode.Header = _loc["TransparentMode"];
        TglAlwaysOnTop.Header = _loc["AlwaysOnTop"];
        TglStealthMode.Header = _loc["StealthMode"];
        TglAnimations.Header = _loc["SmoothAnimations"];

        string onTxt = _loc["ToggleOn"];
        string offTxt = _loc["ToggleOff"];
        TglTransparentMode.OnContent = onTxt;
        TglTransparentMode.OffContent = offTxt;
        TglAlwaysOnTop.OnContent = onTxt;
        TglAlwaysOnTop.OffContent = offTxt;
        TglStealthMode.OnContent = onTxt;
        TglStealthMode.OffContent = offTxt;
        TglAnimations.OnContent = onTxt;
        TglAnimations.OffContent = offTxt;
        TglGeminiStar.OnContent = onTxt;
        TglGeminiStar.OffContent = offTxt;
        TglAutoSpeak.OnContent = onTxt;
        TglAutoSpeak.OffContent = offTxt;

        LblCapture.Text = _loc["SettingsCapture"];
        TglHotkeysMaster.OnContent = _loc["HotkeysMaster"];
        TglHotkeysMaster.OffContent = _loc["Disabled"];
        LblHkCircle.Text = _loc["HotkeyCircle"];
        LblHkRect.Text = _loc["HotkeyRect"];
        LblHkWindow.Text = _loc["HotkeyWindow"];
        LblHkFull.Text = _loc["HotkeyFull"];
        LblHkToggle.Text = _loc["HotkeyToggle"];

        LblDefaultCapture.Text = _loc["DefaultCaptureMode"];
        CmbCapCircle.Content = _loc["CaptureCircle"];
        CmbCapRect.Content = _loc["CaptureRectangle"];
        CmbCapWin.Content = _loc["CaptureWindow"];
        CmbCapFull.Content = _loc["CaptureFullScreen"];
        TglGeminiStar.Header = _loc["GeminiStarGlow"];

        LblProviders.Text = _loc["SettingsProviders"];
        LblQuickPrompts.Text = _loc["SettingsPrompts"];
        TxtNewPromptTitle.PlaceholderText = _loc["PromptTitle"];
        TxtNewPromptBody.PlaceholderText = _loc["PromptBody"];
        LblVoice.Text = _loc["SettingsVoice"];
        TxtVoiceDesc.Text = _loc["VoiceComingSoonDesc"];
        TxtTrVoicePath.Header = _loc["TrModelPath"];
        TxtEnVoicePath.Header = _loc["EnModelPath"];
        TglAutoSpeak.Header = _loc["AutoSpeakReplies"];
        LblDiagnostics.Text = _loc["SettingsDiagnostics"];
        TxtTrimRam.Text = _loc["TrimRamNow"];
        TxtOpenFolder.Text = _loc["OpenDataFolder"];
        TxtClearChats.Text = _loc["ClearChats"];
        RefreshRamLabel();
    }

    private void LiveSetting_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoading) return;
        if (ReferenceEquals(sender, CmbTheme))
        {
            string? tag = GetComboTag(CmbTheme);
            if (string.Equals(tag, "LiquidGlass", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(tag, "HlslGlass", StringComparison.OrdinalIgnoreCase))
            {
                _isLoading = true;
                TglTransparentMode.IsOn = true;
                SelectComboTag(CmbBackdropStyle, tag!);
                _isLoading = false;
            }
            else if (string.Equals(GetComboTag(CmbBackdropStyle), "LiquidGlass", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(GetComboTag(CmbBackdropStyle), "HlslGlass", StringComparison.OrdinalIgnoreCase))
            {
                _isLoading = true;
                SelectComboTag(CmbBackdropStyle, "Acrylic");
                _isLoading = false;
            }
        }
        SaveWorkingToDisk();
        if (ReferenceEquals(sender, CmbLanguage) && _loc != null && _workingSettings != null)
        {
            _loc.CurrentLanguage = _workingSettings.Language;
            ApplyLocalization();
            RefreshQuickPromptsList();
        }
    }

    private void LiveToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_isLoading) return;
        SaveWorkingToDisk();
        if (ReferenceEquals(sender, CmbLanguage) && _loc != null && _workingSettings != null)
        {
            _loc.CurrentLanguage = _workingSettings.Language;
            ApplyLocalization();
            RefreshQuickPromptsList();
        }
    }

    private void ComboBox_DropDownOpened(object? sender, object e)
    {
        if (XamlRoot == null) return;
        foreach (var popup in VisualTreeHelper.GetOpenPopupsForXamlRoot(XamlRoot))
        {
            popup.RequestedTheme = ActualTheme;
        }
    }

    private void RefreshRamLabel()
    {
        if (_loc == null) return;
        double ws = Win32InteropHelper.GetWorkingSetMb();
        double priv = Win32InteropHelper.GetPrivateMemoryMb();
        TxtRamStats.Text = $"Working Set: {ws:0.0} MB  •  Private: {priv:0.0} MB";
    }

    private void UpdateHotkeyRowsEnabledState()
    {
        bool enabled = TglHotkeysMaster.IsOn;
        HotkeyRowsPanel.Opacity = enabled ? 1.0 : 0.48;
        HotkeyRowsPanel.IsHitTestVisible = enabled;
    }

    private void TglHotkeysMaster_Toggled(object sender, RoutedEventArgs e)
    {
        UpdateHotkeyRowsEnabledState();
        if (!_isLoading) SaveWorkingToDisk();
    }

    private void BtnRecordHotkey_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || _loc == null) return;

        if (_recordingButton != null && !ReferenceEquals(_recordingButton, btn))
            RestoreButtonCombo(_recordingButton);

        _recordingButton = btn;
        btn.Content = _loc["PressKeysHint"];
        btn.Focus(FocusState.Programmatic);
    }

    private void BtnRecordHotkey_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (_recordingButton == null || !ReferenceEquals(sender, _recordingButton))
            return;

        e.Handled = true;

        if (e.Key == VirtualKey.Escape)
        {
            RestoreButtonCombo(_recordingButton);
            _recordingButton = null;
            return;
        }

        bool ctrl = IsKeyDown(VirtualKey.Control);
        bool alt = IsKeyDown(VirtualKey.Menu);
        bool shift = IsKeyDown(VirtualKey.Shift);
        bool win = IsKeyDown(VirtualKey.LeftWindows) || IsKeyDown(VirtualKey.RightWindows);

        string? combo = GlobalHotkeyService.FormatKeyCombo(ctrl, alt, shift, win, e.Key);
        if (combo == null)
            return;

        _recordingButton.Content = combo;
        if (_workingSettings != null)
        {
            switch (_recordingButton.Tag?.ToString())
            {
                case "Circle": _workingSettings.Hotkeys.CircleCapture = combo; break;
                case "Rect": _workingSettings.Hotkeys.RectangleCapture = combo; break;
                case "Window": _workingSettings.Hotkeys.ActiveWindowCapture = combo; break;
                case "Full": _workingSettings.Hotkeys.FullScreenCapture = combo; break;
                case "Toggle": _workingSettings.Hotkeys.TogglePanel = combo; break;
            }
        }
        _recordingButton = null;
        SaveWorkingToDisk();
        if (ReferenceEquals(sender, CmbLanguage) && _loc != null && _workingSettings != null)
        {
            _loc.CurrentLanguage = _workingSettings.Language;
            ApplyLocalization();
            RefreshQuickPromptsList();
        }
    }

    private void RestoreButtonCombo(Button btn)
    {
        if (_workingSettings == null) return;
        btn.Content = btn.Tag?.ToString() switch
        {
            "Circle" => _workingSettings.Hotkeys.CircleCapture,
            "Rect" => _workingSettings.Hotkeys.RectangleCapture,
            "Window" => _workingSettings.Hotkeys.ActiveWindowCapture,
            "Full" => _workingSettings.Hotkeys.FullScreenCapture,
            "Toggle" => _workingSettings.Hotkeys.TogglePanel,
            _ => "Alt+S"
        };
    }

    private static bool IsKeyDown(VirtualKey key)
        => InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);

    private void SaveWorkingToDisk()
    {
        if (_settingsService == null || _workingSettings == null) return;

        AppSettings s = _workingSettings;
        s.Language = GetComboTag(CmbLanguage) ?? "en";
        s.Theme = GetComboTag(CmbTheme) ?? "Dark";
        s.TransparentMode = TglTransparentMode.IsOn;
        s.BackdropStyle = GetComboTag(CmbBackdropStyle) ?? "Acrylic";
        if (Enum.TryParse(GetComboTag(CmbPanelMode), out PanelLayoutMode pMode))
            s.PanelMode = pMode;
        if (Enum.TryParse(GetComboTag(CmbDefaultCapture), out CaptureMode cMode))
            s.DefaultCaptureMode = cMode;

        s.AlwaysOnTop = TglAlwaysOnTop.IsOn;
        s.ExcludeFromScreenShare = TglStealthMode.IsOn;
        s.AnimationsEnabled = TglAnimations.IsOn;
        s.GeminiStarGlow = TglGeminiStar.IsOn;
        s.HighlightCircleMask = false;
        s.CaptureJpegQuality = (int)SldQuality.Value;
        s.CaptureMaxDimension = (int)SldMaxDim.Value;

        s.Hotkeys.Enabled = TglHotkeysMaster.IsOn;
        s.Hotkeys.CircleEnabled = TglHkCircle.IsOn;
        s.Hotkeys.RectangleEnabled = TglHkRect.IsOn;
        s.Hotkeys.ActiveWindowEnabled = TglHkWindow.IsOn;
        s.Hotkeys.FullScreenEnabled = TglHkFull.IsOn;
        s.Hotkeys.TogglePanelEnabled = TglHkToggle.IsOn;

        s.Hotkeys.CircleCapture = BtnRecCircle.Content?.ToString() ?? s.Hotkeys.CircleCapture;
        s.Hotkeys.RectangleCapture = BtnRecRect.Content?.ToString() ?? s.Hotkeys.RectangleCapture;
        s.Hotkeys.ActiveWindowCapture = BtnRecWindow.Content?.ToString() ?? s.Hotkeys.ActiveWindowCapture;
        s.Hotkeys.FullScreenCapture = BtnRecFull.Content?.ToString() ?? s.Hotkeys.FullScreenCapture;
        s.Hotkeys.TogglePanel = BtnRecToggle.Content?.ToString() ?? s.Hotkeys.TogglePanel;

        s.Providers[ProviderType.GoogleAiStudio].ApiKey = TxtGoogleKey.Password.Trim();
        s.Providers[ProviderType.GoogleAiStudio].Models = ParseModelsList(TxtGoogleModels.Text, defaultVision: true);

        s.Providers[ProviderType.Claude].ApiKey = TxtClaudeKey.Password.Trim();
        s.Providers[ProviderType.Claude].Models = ParseModelsList(TxtClaudeModels.Text, defaultVision: true);

        s.Providers[ProviderType.OpenCode].BaseUrl = TxtOpenCodeUrl.Text.Trim();
        s.Providers[ProviderType.OpenCode].ApiKey = TxtOpenCodeKey.Password.Trim();
        s.Providers[ProviderType.OpenCode].Models = ParseModelsList(TxtOpenCodeModels.Text, defaultVision: true);

        s.Providers[ProviderType.LocalAi].BaseUrl = TxtLocalUrl.Text.Trim();
        s.Providers[ProviderType.LocalAi].Models = ParseModelsList(TxtLocalModels.Text, defaultVision: true);

        s.VoiceTts.TurkishModelPath = TxtTrVoicePath.Text.Trim();
        s.VoiceTts.EnglishModelPath = TxtEnVoicePath.Text.Trim();

        _settingsService.Save(s);
        SettingsApplied?.Invoke(this, EventArgs.Empty);
    }

    private void BtnSave_Click(object sender, RoutedEventArgs e)
    {
        SaveWorkingToDisk();
        if (_loc != null)
        {
            TxtSaveStatus.Text = _loc["Saved"];
            TxtSaveStatus.Visibility = Visibility.Visible;
        }
    }

    private void BtnBack_Click(object sender, RoutedEventArgs e)
    {
        SaveWorkingToDisk();
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    private void BtnTrimRam_Click(object sender, RoutedEventArgs e)
    {
        Win32InteropHelper.TrimProcessMemory(deepTrim: true);
        RefreshRamLabel();
    }

    private async void BtnTestGoogle_Click(object sender, RoutedEventArgs e)
    {
        SaveWorkingToDisk();
        await RunTestAsync(ProviderType.GoogleAiStudio, TxtGoogleStatus);
    }

    private async void BtnTestClaude_Click(object sender, RoutedEventArgs e)
    {
        SaveWorkingToDisk();
        await RunTestAsync(ProviderType.Claude, TxtClaudeStatus);
    }

    private async void BtnTestOpenCode_Click(object sender, RoutedEventArgs e)
    {
        SaveWorkingToDisk();
        await RunTestAsync(ProviderType.OpenCode, TxtOpenCodeStatus);
    }

    private async void BtnTestLocal_Click(object sender, RoutedEventArgs e)
    {
        SaveWorkingToDisk();
        await RunTestAsync(ProviderType.LocalAi, TxtLocalStatus);
    }

    private async void BtnFetchOpenCode_Click(object sender, RoutedEventArgs e)
    {
        SaveWorkingToDisk();
        await FetchModelsAsync(ProviderType.OpenCode, TxtOpenCodeModels, TxtOpenCodeStatus);
    }

    private async void BtnFetchLocal_Click(object sender, RoutedEventArgs e)
    {
        SaveWorkingToDisk();
        await FetchModelsAsync(ProviderType.LocalAi, TxtLocalModels, TxtLocalStatus);
    }

    private async System.Threading.Tasks.Task RunTestAsync(ProviderType type, TextBlock statusBlock)
    {
        if (_providerManager == null || _workingSettings == null || _loc == null) return;

        statusBlock.Text = "...";
        statusBlock.Visibility = Visibility.Visible;
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(12));
            var (ok, msg) = await _providerManager.TestConnectionAsync(_workingSettings, type, cts.Token);
            statusBlock.Text = ok ? _loc["ConnectionOk"] : _loc.Format("ConnectionFail", msg);
        }
        catch (Exception ex)
        {
            statusBlock.Text = _loc.Format("ConnectionFail", ex.Message);
        }
    }

    private async System.Threading.Tasks.Task FetchModelsAsync(ProviderType type, TextBox targetBox, TextBlock statusBlock)
    {
        if (_providerManager == null || _workingSettings == null) return;
        statusBlock.Text = "...";
        statusBlock.Visibility = Visibility.Visible;
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var fetched = await _providerManager.FetchModelsAsync(_workingSettings, type, cts.Token);
            if (fetched.Count > 0)
            {
                _workingSettings.Providers[type].Models = fetched.ToList();
                targetBox.Text = FormatModelsList(fetched);
                statusBlock.Text = $"{fetched.Count} models loaded.";
                SaveWorkingToDisk();
            }
            else
            {
                statusBlock.Text = "No models returned.";
            }
        }
        catch (Exception ex)
        {
            statusBlock.Text = ex.Message;
        }
    }

    private void BtnAddPrompt_Click(object sender, RoutedEventArgs e)
    {
        if (_workingSettings == null) return;
        string title = TxtNewPromptTitle.Text.Trim();
        string body = TxtNewPromptBody.Text.Trim();
        if (string.IsNullOrEmpty(title) || string.IsNullOrEmpty(body)) return;

        _workingSettings.QuickPrompts.Add(new QuickPromptConfig
        {
            TitleTr = title,
            TitleEn = title,
            PromptTr = body,
            PromptEn = body,
            IsBuiltIn = false
        });
        TxtNewPromptTitle.Text = string.Empty;
        TxtNewPromptBody.Text = string.Empty;

        RefreshQuickPromptsList();
        SaveWorkingToDisk();
        if (ReferenceEquals(sender, CmbLanguage) && _loc != null && _workingSettings != null)
        {
            _loc.CurrentLanguage = _workingSettings.Language;
            ApplyLocalization();
            RefreshQuickPromptsList();
        }
    }

    private void BtnRemovePrompt_Click(object sender, RoutedEventArgs e)
    {
        if (_workingSettings == null || sender is not Button btn || btn.Tag is not string id) return;
        _workingSettings.QuickPrompts.RemoveAll(p => p.Id == id);
        RefreshQuickPromptsList();
        SaveWorkingToDisk();
        if (ReferenceEquals(sender, CmbLanguage) && _loc != null && _workingSettings != null)
        {
            _loc.CurrentLanguage = _workingSettings.Language;
            ApplyLocalization();
            RefreshQuickPromptsList();
        }
    }

    private void RefreshQuickPromptsList()
    {
        if (_workingSettings == null) return;
        string lang = _loc?.CurrentLanguage ?? _workingSettings.Language ?? "en";
        QuickPromptsList.ItemsSource = null;
        QuickPromptsList.ItemsSource = _workingSettings.QuickPrompts
            .Select(p => new QuickPromptListItem { Id = p.Id, Title = p.GetTitle(lang) })
            .ToList();
    }

    private void BtnOpenDataFolder_Click(object sender, RoutedEventArgs e)
    {
        if (_settingsService == null) return;
        Process.Start(new ProcessStartInfo("explorer.exe", _settingsService.DataDirectory) { UseShellExecute = true });
    }

    private void BtnClearChats_Click(object sender, RoutedEventArgs e)
    {
        ClearChatsRequested?.Invoke(this, EventArgs.Empty);
    }

    private static string FormatModelsList(IEnumerable<AiModelConfig> models)
        => string.Join(", ", models.Select(m => m.SupportsVision ? m.Id : $"{m.Id}:text"));

    private static List<AiModelConfig> ParseModelsList(string raw, bool defaultVision)
    {
        var list = new List<AiModelConfig>();
        foreach (string part in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            bool isTextOnly = part.EndsWith(":text", StringComparison.OrdinalIgnoreCase);
            string id = isTextOnly ? part[..^5].Trim() : part;
            if (string.IsNullOrWhiteSpace(id)) continue;
            list.Add(new AiModelConfig
            {
                Id = id,
                DisplayName = id,
                SupportsVision = !isTextOnly && defaultVision
            });
        }
        return list;
    }

    private static void SelectComboTag(ComboBox box, string tag)
    {
        foreach (object item in box.Items)
        {
            if (item is ComboBoxItem cbi && string.Equals(cbi.Tag?.ToString(), tag, StringComparison.OrdinalIgnoreCase))
            {
                box.SelectedItem = cbi;
                return;
            }
        }
        if (box.Items.Count > 0) box.SelectedIndex = 0;
    }

    private static string? GetComboTag(ComboBox box)
        => (box.SelectedItem as ComboBoxItem)?.Tag?.ToString();
}
