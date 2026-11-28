using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using ShaTalk.Helpers;
using ShaTalk.Models;
using ShaTalk.Services;
using ShaTalk.Services.Providers;
using ShaTalk.Views;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.Storage.Streams;
using Windows.System;
using Windows.UI.Core;
using Windows.UI.ViewManagement;
using WinRT.Interop;

namespace ShaTalk;

public sealed partial class MainWindow : Window
{
    private readonly SettingsService _settingsService;
    private readonly ChatStorageService _chatStorage;
    private readonly LocalizationService _loc;
    private readonly ScreenCaptureService _captureService;
    private readonly AiProviderManager _providerManager;
    private readonly IVoiceTtsService _voiceTts;
    private readonly UISettings _uiSettings = new();
    private readonly bool _isDemoMode;

    private IntPtr _hwnd;
    private AppWindow? _appWindow;
    private GlobalHotkeyService? _hotkeyService;
    private SystemTrayService? _trayService;

    private DesktopAcrylicBackdrop? _acrylicBackdrop;
    private MicaBackdrop? _micaBackdrop;
    private LiquidGlassBackdrop? _liquidGlassBackdrop;
    private string _activeBackdropKey = string.Empty;

    private List<ChatSession> _sessions = new();
    private ChatSession _activeSession = new();
    private readonly List<ImageAttachment> _pendingAttachments = new();
    private CancellationTokenSource? _streamCts;
    private bool _isSidebarOpen;
    private bool _isStreaming;
    private bool _isAnimatingHide;
    private bool _allowRealExit;
    private CaptureOverlayWindow? _activeOverlay;

    public MainWindow(bool isDemoMode = false)
    {
        _isDemoMode = isDemoMode;
        _settingsService = new SettingsService();
        _chatStorage = new ChatStorageService(_settingsService.DataDirectory);
        _loc = new LocalizationService { CurrentLanguage = _settingsService.Current.Language };
        _captureService = new ScreenCaptureService();
        _providerManager = new AiProviderManager();
        _voiceTts = new VoiceTtsStubService();

        InitializeComponent();
        InitializeWindowChrome();

        SettingsPanel.Initialize(_settingsService, _loc, _providerManager);
        SettingsPanel.CloseRequested += (_, _) => HideSettings();
        SettingsPanel.SettingsApplied += (_, _) => OnSettingsApplied();
        SettingsPanel.ClearChatsRequested += (_, _) => ClearAllChats();

        _uiSettings.ColorValuesChanged += (_, _) =>
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                if (string.Equals(_settingsService.Current.Theme, "System", StringComparison.OrdinalIgnoreCase))
                    OnSettingsApplied();
            });
        };

        RootThemeGrid.Loaded += (_, _) => ApplyComposerShadow();

        if (!isDemoMode)
        {
            _sessions = _chatStorage.LoadSessions();
            if (_sessions.Count > 0)
                _activeSession = _sessions[0];
            else
                CreateNewSession(save: false);

            _hotkeyService = new GlobalHotkeyService(_hwnd);
            _hotkeyService.HotkeyPressed += OnGlobalHotkeyPressed;
            _hotkeyService.ApplyBindings(_settingsService.Current.Hotkeys);

            _trayService = new SystemTrayService(_hwnd, _loc);
            _hotkeyService.WindowMessageFilter += _trayService.HandleWindowMessage;
            _trayService.ToggleRequested += (_, _) => DispatcherQueue.TryEnqueue(TogglePanelVisibility);
            _trayService.CircleCaptureRequested += (_, _) => DispatcherQueue.TryEnqueue(() => BeginScreenCapture(CaptureMode.Circle));
            _trayService.RectangleCaptureRequested += (_, _) => DispatcherQueue.TryEnqueue(() => BeginScreenCapture(CaptureMode.Rectangle));
            _trayService.FullScreenCaptureRequested += (_, _) => DispatcherQueue.TryEnqueue(() => BeginScreenCapture(CaptureMode.FullScreen));
            _trayService.ToggleLayoutRequested += (_, _) => DispatcherQueue.TryEnqueue(ToggleLayoutFromTray);
            _trayService.SettingsRequested += (_, _) => DispatcherQueue.TryEnqueue(OpenSettingsFromTray);
            _trayService.ExitRequested += (_, _) => DispatcherQueue.TryEnqueue(ExitApplicationFully);
        }

        ApplyThemeAndWindowLayout(animateOpen: !isDemoMode);
        ApplyLocalization();
        RefreshAllDynamicThemeSurfaces();
        Closed += MainWindow_Closed;
    }

    private void InitializeWindowChrome()
    {
        _hwnd = WindowNative.GetWindowHandle(this);
        WindowId windowId = Win32Interop.GetWindowIdFromWindow(_hwnd);
        _appWindow = AppWindow.GetFromWindowId(windowId);

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(HeaderDragArea);

        if (_appWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.SetBorderAndTitleBar(true, false);
            presenter.IsAlwaysOnTop = _settingsService.Current.AlwaysOnTop;
            presenter.IsMaximizable = false;
        }

        _appWindow.Closing += (s, args) =>
        {
            if (!_allowRealExit && _settingsService.Current.MinimizeToTrayOnClose && !_isDemoMode)
            {
                args.Cancel = true;
                _ = HidePanelToTrayAnimatedAsync();
            }
        };
    }

    private void ApplyComposerShadow()
    {
        try
        {
            var shadow = new ThemeShadow();
            shadow.Receivers.Add(ChatScrollViewer);
            ComposerBorder.Shadow = shadow;
            ComposerBorder.Translation = new Vector3(0, 0, 16);
        }
        catch
        {
            // ThemeShadow optional fallback
        }
    }

    private void MainWindow_Closed(object sender, WindowEventArgs args)
    {
        _streamCts?.Cancel();
        _trayService?.Dispose();
        _hotkeyService?.Dispose();
        _providerManager.Dispose();
    }

    private void ExitApplicationFully()
    {
        _allowRealExit = true;
        _trayService?.Dispose();
        _hotkeyService?.Dispose();
        Close();
        Application.Current.Exit();
    }

    private void OnSettingsApplied()
    {
        _loc.CurrentLanguage = _settingsService.Current.Language;
        _hotkeyService?.ApplyBindings(_settingsService.Current.Hotkeys);
        ApplyThemeAndWindowLayout(animateOpen: false);
        ApplyLocalization();
        RefreshAllDynamicThemeSurfaces();
    }

    private void RefreshAllDynamicThemeSurfaces()
    {
        RefreshModelPickerMenu();
        RefreshCaptureShapeMenu();
        RefreshQuickPrompts();
        RefreshAttachmentStrip();
        RefreshSidebarHistory(TxtSearchChats.Text);
        RenderActiveSession();
        EvaluateVisionBanner();
    }

    private bool ResolveIsDarkTheme(AppSettings s)
    {
        if (string.Equals(s.Theme, "Light", StringComparison.OrdinalIgnoreCase))
            return false;
        if (string.Equals(s.Theme, "System", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                Windows.UI.Color bg = _uiSettings.GetColorValue(UIColorType.Background);
                return bg.R < 128;
            }
            catch
            {
                return true;
            }
        }
        // Dark and LiquidGlass both default to Dark specular glass
        return true;
    }

    private void ApplyThemeAndWindowLayout(bool animateOpen = true)
    {
        AppSettings s = _settingsService.Current;
        bool isDark = ResolveIsDarkTheme(s);
        bool isLiquidGlass = string.Equals(s.Theme, "LiquidGlass", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(s.BackdropStyle, "LiquidGlass", StringComparison.OrdinalIgnoreCase);

        ElementTheme targetTheme = isDark ? ElementTheme.Dark : ElementTheme.Light;
        RootThemeGrid.RequestedTheme = targetTheme;
        SettingsPanel.RequestedTheme = targetTheme;
        Win32InteropHelper.ApplyRoundedCornersAndTheme(_hwnd, isDark);

        ApplyBackdropMaterial(s, isDark, isLiquidGlass);

        // Stealth mode (exclude from Zoom / Teams / OBS screen shares)
        Win32InteropHelper.SetScreenShareExclusion(_hwnd, s.ExcludeFromScreenShare);
        IconStealthToggle.Glyph = s.ExcludeFromScreenShare ? "\uED1A" : "\uE890";
        IconStealthToggle.Foreground = GetThemeBrush(s.ExcludeFromScreenShare ? "AgAccentCyanBrush" : "AgTextSecondaryBrush");

        IconThemeToggle.Glyph = isLiquidGlass ? "\uE734" : (isDark ? "\uE706" : "\uE708");
        IconLayoutToggle.Glyph = s.PanelMode == PanelLayoutMode.Spotlight ? "\uE8A7" : "\uE740";

        if (_appWindow?.Presenter is OverlappedPresenter presenter)
            presenter.IsAlwaysOnTop = s.AlwaysOnTop;

        PositionWindowForCurrentMode();

        if (animateOpen)
        {
            SpringAnimationHelper.AnimateOpenFromBottom(
                RootThemeGrid,
                s.AnimationsEnabled,
                slideOffsetY: s.PanelMode == PanelLayoutMode.Spotlight ? 28f : 44f);
        }
    }

    private void ApplyBackdropMaterial(AppSettings s, bool isDark, bool isLiquidGlass)
    {
        string desiredMode;
        if (isLiquidGlass)
            desiredMode = "LiquidGlass";
        else if (!s.TransparentMode || string.Equals(s.BackdropStyle, "Solid", StringComparison.OrdinalIgnoreCase))
            desiredMode = "Solid";
        else if (string.Equals(s.BackdropStyle, "Mica", StringComparison.OrdinalIgnoreCase))
            desiredMode = "Mica";
        else
            desiredMode = "Acrylic";

        if (_activeBackdropKey != desiredMode)
        {
            try
            {
                if (desiredMode == "LiquidGlass" && DesktopAcrylicController.IsSupported())
                {
                    _liquidGlassBackdrop ??= new LiquidGlassBackdrop();
                    SystemBackdrop = _liquidGlassBackdrop;
                }
                else if (desiredMode == "Mica" && MicaController.IsSupported())
                {
                    _micaBackdrop ??= new MicaBackdrop();
                    SystemBackdrop = _micaBackdrop;
                }
                else if (desiredMode == "Acrylic" && DesktopAcrylicController.IsSupported())
                {
                    _acrylicBackdrop ??= new DesktopAcrylicBackdrop();
                    SystemBackdrop = _acrylicBackdrop;
                }
                else
                {
                    SystemBackdrop = null;
                    desiredMode = "Solid";
                }
            }
            catch
            {
                SystemBackdrop = null;
                desiredMode = "Solid";
            }
            _activeBackdropKey = desiredMode;
        }

        if (desiredMode == "LiquidGlass")
        {
            _liquidGlassBackdrop?.UpdateTheme(isDark);
            RootThemeGrid.Background = (Brush)Application.Current.Resources["AgLiquidWindowSheenBrush"];
            RootThemeGrid.BorderBrush = (Brush)Application.Current.Resources["AgLiquidBorderBrush"];
            HeaderBarBorder.BorderBrush = (Brush)Application.Current.Resources["AgLiquidBorderBrush"];
            ComposerBorder.BorderBrush = (Brush)Application.Current.Resources["AgLiquidBorderBrush"];
            LiquidTopCatchlight.Visibility = Visibility.Visible;
            ComposerSpecularLine.Visibility = Visibility.Visible;
        }
        else
        {
            bool useGlass = desiredMode != "Solid";
            RootThemeGrid.Background = GetThemeBrush(useGlass ? "AgGlassBgPrimaryBrush" : "AgBgPrimaryBrush");
            RootThemeGrid.BorderBrush = GetThemeBrush("AgBorderSubtleBrush");
            HeaderBarBorder.BorderBrush = GetThemeBrush("AgBorderSubtleBrush");
            ComposerBorder.BorderBrush = GetThemeBrush("AgBorderBrush");
            LiquidTopCatchlight.Visibility = Visibility.Collapsed;
            ComposerSpecularLine.Visibility = Visibility.Collapsed;
        }

        HeaderBarBorder.Background = GetThemeBrush("AgGlassElevatedBrush");
        SidebarPanel.Background = GetThemeBrush("AgGlassElevatedBrush");
        ComposerBorder.Background = GetThemeBrush("AgGlassElevatedBrush");
    }

    private void PositionWindowForCurrentMode()
    {
        if (_appWindow == null) return;

        AppSettings s = _settingsService.Current;
        Win32InteropHelper.RECT work = Win32InteropHelper.GetMonitorWorkArea(_hwnd);
        uint dpi = Win32InteropHelper.GetDpiForWindow(_hwnd);
        double scale = dpi > 0 ? dpi / 96.0 : 1.0;

        int dipW = s.PanelMode == PanelLayoutMode.Spotlight ? 710 : (_isSidebarOpen ? 656 : 452);
        int dipH = s.PanelMode == PanelLayoutMode.Spotlight ? 565 : 645;

        int pxW = Math.Min(work.Width - 24, (int)Math.Round(dipW * scale));
        int pxH = Math.Min(work.Height - 24, (int)Math.Round(dipH * scale));
        int margin = (int)Math.Round(16 * scale);

        int x, y;
        if (s.PanelMode == PanelLayoutMode.Spotlight)
        {
            x = work.Left + (work.Width - pxW) / 2;
            y = work.Top + Math.Max(margin, (work.Height - pxH) / 3);
        }
        else
        {
            x = work.Right - pxW - margin;
            y = work.Bottom - pxH - margin;
        }

        _appWindow.MoveAndResize(new RectInt32(x, y, pxW, pxH));
    }

    private void ApplyLocalization()
    {
        TxtNewChatBtn.Text = _loc["NewChat"];
        TxtSearchChats.PlaceholderText = _loc["SearchChats"];
        TxtPromptInput.PlaceholderText = _loc["InputPlaceholder"];
        TxtEmptyTitle.Text = _loc["EmptyTitle"];
        TxtEmptySubtitle.Text = _loc["EmptySubtitle"];
        TxtQuotaTitle.Text = _loc["QuotaTitle"];
        TxtVisionTitle.Text = _loc["VisionWarningTitle"];
        TxtSendOrStop.Text = _isStreaming ? _loc["Stop"] : _loc["Send"];

        HotkeyBindings hk = _settingsService.Current.Hotkeys;
        TxtHintCircle.Text = $"{hk.CircleCapture} • {_loc["OverlayCircle"]}";
        TxtHintRect.Text = $"{hk.RectangleCapture} • {_loc["OverlayRect"]}";
        TxtHintToggle.Text = $"{hk.TogglePanel}";
        UpdateMemoryReadout();
        TxtSidebarVoiceBadge.Text = _loc["VoiceComingSoonTitle"];
    }

    private void UpdateMemoryReadout()
    {
        double ws = Win32InteropHelper.GetWorkingSetMb();
        TxtSidebarRam.Text = _loc.Format("RamUsage", ws);
    }

    private void ApplyElementThemeToFlyout(MenuFlyout flyout)
    {
        ElementTheme theme = RootThemeGrid.RequestedTheme;
        var style = new Style(typeof(MenuFlyoutPresenter));
        style.Setters.Add(new Setter(FrameworkElement.RequestedThemeProperty, theme));
        flyout.MenuFlyoutPresenterStyle = style;
        flyout.Opening += (_, _) =>
        {
            if (RootThemeGrid.XamlRoot == null) return;
            foreach (var popup in VisualTreeHelper.GetOpenPopupsForXamlRoot(RootThemeGrid.XamlRoot))
                popup.RequestedTheme = RootThemeGrid.RequestedTheme;
        };
    }

    private void RefreshModelPickerMenu()
    {
        AiModelInfo selected = _providerManager.GetSelectedModel(_settingsService.Current);
        TxtActiveModel.Text = selected.DisplayName;
        TxtActiveModel.Foreground = GetThemeBrush("AgTextPrimaryBrush");
        ModelVisionDot.Fill = GetThemeBrush(selected.SupportsVision ? "AgSuccessTextBrush" : "AgWarningTextBrush");

        var flyout = new MenuFlyout();
        ApplyElementThemeToFlyout(flyout);

        var grouped = _providerManager.GetAllModels(_settingsService.Current).GroupBy(m => m.ProviderType);
        bool firstGroup = true;
        foreach (var group in grouped)
        {
            if (!firstGroup) flyout.Items.Add(new MenuFlyoutSeparator());
            firstGroup = false;

            foreach (AiModelInfo model in group)
            {
                string visionTag = model.SupportsVision ? "Vision" : "Text";
                var item = new MenuFlyoutItem
                {
                    Text = $"{model.DisplayName}  [{model.ProviderBadge} • {visionTag}]",
                    Tag = model
                };
                item.Click += (_, _) => SelectModel(model);
                flyout.Items.Add(item);
            }
        }

        BtnModelPicker.Flyout = flyout;
    }

    private void SelectModel(AiModelInfo model)
    {
        _settingsService.Current.ActiveModelId = model.Id;
        _settingsService.Current.ActiveProvider = model.ProviderType;
        _settingsService.Save();
        _activeSession.ModelId = model.Id;

        RefreshModelPickerMenu();
        EvaluateVisionBanner();
    }

    private void RefreshCaptureShapeMenu()
    {
        var flyout = new MenuFlyout();
        ApplyElementThemeToFlyout(flyout);

        void AddItem(string text, CaptureMode mode)
        {
            var mi = new MenuFlyoutItem { Text = text };
            mi.Click += (_, _) => BeginScreenCapture(mode);
            flyout.Items.Add(mi);
        }

        AddItem(_loc["CaptureCircle"], CaptureMode.Circle);
        AddItem(_loc["CaptureRectangle"], CaptureMode.Rectangle);
        AddItem(_loc["CaptureWindow"], CaptureMode.ActiveWindow);
        AddItem(_loc["CaptureFullScreen"], CaptureMode.FullScreen);

        BtnCaptureShapes.Flyout = flyout;
    }

    private void RefreshQuickPrompts()
    {
        QuickPromptsStack.Children.Clear();
        string lang = _loc.CurrentLanguage;

        foreach (QuickPromptConfig qp in _settingsService.Current.QuickPrompts)
        {
            var inner = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5 };
            if (!string.IsNullOrWhiteSpace(qp.IconGlyph))
            {
                inner.Children.Add(new FontIcon
                {
                    Glyph = qp.IconGlyph,
                    FontSize = 11,
                    Foreground = GetThemeBrush("AgAccentCyanBrush")
                });
            }
            inner.Children.Add(new TextBlock
            {
                Text = qp.GetTitle(lang),
                FontSize = 11.5,
                Foreground = GetThemeBrush("AgTextPrimaryBrush")
            });

            var btn = new Button
            {
                Content = inner,
                Style = (Style)Application.Current.Resources["AgPillButtonStyle"],
                Tag = qp
            };
            btn.Click += async (_, _) =>
            {
                string instruction = qp.GetPrompt(lang);
                if (!string.IsNullOrWhiteSpace(TxtPromptInput.Text))
                    TxtPromptInput.Text = $"{TxtPromptInput.Text.Trim()}\n{instruction}";
                else
                    TxtPromptInput.Text = instruction;

                await SendCurrentPromptAsync();
            };
            QuickPromptsStack.Children.Add(btn);
        }
    }

    private void RefreshSidebarHistory(string? filter = null)
    {
        ChatHistoryStack.Children.Clear();
        IEnumerable<ChatSession> items = _sessions;
        if (!string.IsNullOrWhiteSpace(filter))
        {
            items = items.Where(s => s.Title.Contains(filter, StringComparison.OrdinalIgnoreCase));
        }

        var list = items.ToList();
        if (list.Count == 0)
        {
            ChatHistoryStack.Children.Add(new TextBlock
            {
                Text = _loc["NoChatsYet"],
                FontSize = 11.5,
                Margin = new Thickness(6, 12, 6, 0),
                Foreground = GetThemeBrush("AgTextMutedBrush")
            });
            return;
        }

        foreach (ChatSession session in list)
        {
            bool isActive = session.Id == _activeSession.Id;
            var card = new Border
            {
                Background = GetThemeBrush(isActive ? "AgAccentSoftBgBrush" : "AgGlassSurfaceBrush"),
                BorderBrush = GetThemeBrush(isActive ? "AgAccentSoftBorderBrush" : "AgBorderSubtleBrush"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(8, 6, 6, 6)
            };

            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var textStack = new StackPanel { Spacing = 2 };
            textStack.Children.Add(new TextBlock
            {
                Text = session.Title,
                FontSize = 12,
                FontWeight = isActive ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal,
                Foreground = GetThemeBrush("AgTextPrimaryBrush"),
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            textStack.Children.Add(new TextBlock
            {
                Text = $"{session.UpdatedAt:dd.MM HH:mm} • {session.Messages.Count}",
                FontSize = 10,
                Foreground = GetThemeBrush("AgTextMutedBrush")
            });

            var selectBtn = new Button
            {
                Content = textStack,
                Background = new SolidColorBrush(Colors.Transparent),
                BorderThickness = new Thickness(0),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(2)
            };
            selectBtn.Click += (_, _) =>
            {
                _activeSession = session;
                RefreshSidebarHistory(TxtSearchChats.Text);
                RenderActiveSession();
            };

            var delBtn = new Button
            {
                Content = "×",
                Style = (Style)Application.Current.Resources["AgIconButtonStyle"],
                MinWidth = 22,
                MinHeight = 22,
                Padding = new Thickness(2),
                FontSize = 12
            };
            delBtn.Click += (_, _) => DeleteSession(session);

            Grid.SetColumn(selectBtn, 0);
            Grid.SetColumn(delBtn, 1);
            row.Children.Add(selectBtn);
            row.Children.Add(delBtn);
            card.Child = row;
            ChatHistoryStack.Children.Add(card);
        }

        UpdateMemoryReadout();
    }

    private void RenderActiveSession()
    {
        MessagesStack.Children.Clear();
        bool hasMessages = _activeSession.Messages.Count > 0;
        EmptyStatePanel.Visibility = hasMessages ? Visibility.Collapsed : Visibility.Visible;
        MessagesStack.Visibility = hasMessages ? Visibility.Visible : Visibility.Collapsed;

        foreach (ChatMessage msg in _activeSession.Messages)
        {
            MessagesStack.Children.Add(BuildMessageCard(msg, out _));
        }

        ChatScrollViewer.UpdateLayout();
        ChatScrollViewer.ChangeView(null, ChatScrollViewer.ScrollableHeight, null);
    }

    private UIElement BuildMessageCard(ChatMessage msg, out StackPanel contentBlocksHost)
    {
        bool isUser = msg.Role == "user";

        var outer = new Border
        {
            Background = GetThemeBrush(isUser ? "AgUserMsgBgBrush" : "AgAssistantMsgBgBrush"),
            BorderBrush = GetThemeBrush(msg.IsError ? "AgDangerBorderBrush" : "AgBorderSubtleBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(0)
        };

        var split = new Grid();
        split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3) });
        split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var accentBar = new Border
        {
            Background = GetThemeBrush(msg.IsError
                ? "AgDangerBorderBrush"
                : (isUser ? "AgAccentPrimaryBrush" : "AgAccentSecondaryBrush")),
            CornerRadius = new CornerRadius(10, 0, 0, 10)
        };

        var body = new StackPanel { Spacing = 6, Margin = new Thickness(11, 8, 11, 9) };

        var headerGrid = new Grid();
        var leftMeta = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        leftMeta.Children.Add(new TextBlock
        {
            Text = isUser ? _loc["You"] : (string.IsNullOrWhiteSpace(msg.ModelDisplayName) ? _loc["Assistant"] : msg.ModelDisplayName),
            FontSize = 11,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = GetThemeBrush(isUser ? "AgAccentCyanBrush" : "AgAccentSecondaryBrush")
        });
        leftMeta.Children.Add(new TextBlock
        {
            Text = msg.Timestamp.ToString("HH:mm"),
            FontSize = 10,
            Foreground = GetThemeBrush("AgTextMutedBrush"),
            VerticalAlignment = VerticalAlignment.Center
        });

        var copyBtn = new Button
        {
            Content = _loc["Copy"],
            Background = new SolidColorBrush(Colors.Transparent),
            BorderThickness = new Thickness(0),
            Foreground = GetThemeBrush("AgTextMutedBrush"),
            FontSize = 10,
            Padding = new Thickness(5, 1, 5, 1),
            HorizontalAlignment = HorizontalAlignment.Right
        };
        copyBtn.Click += (_, _) =>
        {
            var dp = new DataPackage();
            dp.SetText(msg.Content);
            Clipboard.SetContent(dp);
            copyBtn.Content = _loc["Copied"];
        };

        headerGrid.Children.Add(leftMeta);
        headerGrid.Children.Add(copyBtn);
        body.Children.Add(headerGrid);

        if (msg.Attachments.Count > 0)
        {
            var imgRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            foreach (ImageAttachment att in msg.Attachments)
            {
                var thumbBorder = new Border
                {
                    CornerRadius = new CornerRadius(7),
                    BorderBrush = GetThemeBrush("AgBorderBrush"),
                    BorderThickness = new Thickness(1),
                    Background = GetThemeBrush("AgCodeBgBrush"),
                    Width = 78,
                    Height = 56
                };

                if (File.Exists(att.FilePath))
                {
                    var bmp = new BitmapImage
                    {
                        DecodePixelWidth = 156,
                        UriSource = new Uri(att.FilePath)
                    };
                    thumbBorder.Child = new Image { Source = bmp, Stretch = Stretch.UniformToFill };
                }
                else
                {
                    thumbBorder.Child = new TextBlock
                    {
                        Text = att.CaptureLabel,
                        FontSize = 10,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                        Foreground = GetThemeBrush("AgTextSecondaryBrush")
                    };
                }
                imgRow.Children.Add(thumbBorder);
            }
            body.Children.Add(imgRow);
        }

        contentBlocksHost = new StackPanel { Spacing = 6 };
        PopulateContentBlocks(contentBlocksHost, msg);
        body.Children.Add(contentBlocksHost);

        Grid.SetColumn(accentBar, 0);
        Grid.SetColumn(body, 1);
        split.Children.Add(accentBar);
        split.Children.Add(body);
        outer.Child = split;

        return outer;
    }

    private void PopulateContentBlocks(StackPanel host, ChatMessage msg)
    {
        host.Children.Clear();
        string displayText = string.IsNullOrEmpty(msg.Content) && msg.IsStreaming
            ? _loc["Thinking"]
            : msg.Content;

        foreach (UIElement block in BuildFormattedContentBlocks(displayText))
            host.Children.Add(block);
    }

    private IEnumerable<UIElement> BuildFormattedContentBlocks(string text)
    {
        if (string.IsNullOrEmpty(text)) yield break;

        string[] segments = text.Split("```", StringSplitOptions.None);
        for (int i = 0; i < segments.Length; i++)
        {
            string seg = segments[i];
            if (string.IsNullOrEmpty(seg)) continue;

            if (i % 2 == 1)
            {
                int nl = seg.IndexOf('\n');
                string lang = nl > 0 ? seg[..nl].Trim() : "code";
                if (string.IsNullOrWhiteSpace(lang) || lang.Length > 20) lang = "code";
                string codeBody = nl >= 0 ? seg[(nl + 1)..].TrimEnd() : seg.Trim();

                var codeContainer = new Border
                {
                    Background = GetThemeBrush("AgCodeBgBrush"),
                    BorderBrush = GetThemeBrush("AgBorderSubtleBrush"),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(0)
                };

                var codeStack = new StackPanel();
                var codeHeader = new Grid
                {
                    Padding = new Thickness(10, 4, 6, 4),
                    BorderBrush = GetThemeBrush("AgBorderSubtleBrush"),
                    BorderThickness = new Thickness(0, 0, 0, 1)
                };
                codeHeader.Children.Add(new TextBlock
                {
                    Text = lang,
                    FontFamily = new FontFamily("Consolas"),
                    FontSize = 10,
                    Foreground = GetThemeBrush("AgTextMutedBrush"),
                    VerticalAlignment = VerticalAlignment.Center
                });

                var codeCopyBtn = new Button
                {
                    Content = _loc["CopyCode"],
                    Background = new SolidColorBrush(Colors.Transparent),
                    BorderThickness = new Thickness(0),
                    Foreground = GetThemeBrush("AgAccentCyanBrush"),
                    FontSize = 10,
                    Padding = new Thickness(6, 1, 6, 1),
                    HorizontalAlignment = HorizontalAlignment.Right
                };
                string capturedCode = codeBody;
                codeCopyBtn.Click += (_, _) =>
                {
                    var dp = new DataPackage();
                    dp.SetText(capturedCode);
                    Clipboard.SetContent(dp);
                    codeCopyBtn.Content = _loc["Copied"];
                };
                codeHeader.Children.Add(codeCopyBtn);

                codeStack.Children.Add(codeHeader);
                codeStack.Children.Add(new TextBlock
                {
                    Text = codeBody,
                    Margin = new Thickness(10, 7, 10, 8),
                    FontFamily = new FontFamily("Consolas"),
                    FontSize = 11.5,
                    Foreground = GetThemeBrush("AgTextPrimaryBrush"),
                    IsTextSelectionEnabled = true,
                    TextWrapping = TextWrapping.Wrap
                });

                codeContainer.Child = codeStack;
                yield return codeContainer;
            }
            else
            {
                yield return new TextBlock
                {
                    Text = seg.Trim(),
                    FontSize = 12.5,
                    FontFamily = new FontFamily("Segoe UI Variable Text"),
                    LineHeight = 19,
                    Foreground = GetThemeBrush("AgTextPrimaryBrush"),
                    IsTextSelectionEnabled = true,
                    TextWrapping = TextWrapping.Wrap
                };
            }
        }
    }

    private void RefreshAttachmentStrip()
    {
        AttachmentsStrip.Children.Clear();
        bool hasAny = _pendingAttachments.Count > 0;
        AttachmentsScroll.Visibility = hasAny ? Visibility.Visible : Visibility.Collapsed;
        TxtAttachmentCount.Visibility = hasAny ? Visibility.Visible : Visibility.Collapsed;
        TxtAttachmentCount.Text = $"{_pendingAttachments.Count}/{_settingsService.Current.MaxAttachmentsPerMessage}";

        foreach (ImageAttachment att in _pendingAttachments.ToList())
        {
            var card = new Border
            {
                Background = GetThemeBrush("AgGlassSurfaceBrush"),
                BorderBrush = GetThemeBrush("AgBorderBrush"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Width = 86,
                Height = 62
            };

            var grid = new Grid();
            if (File.Exists(att.FilePath))
            {
                var bmp = new BitmapImage
                {
                    DecodePixelWidth = 172,
                    UriSource = new Uri(att.FilePath)
                };
                grid.Children.Add(new Image { Source = bmp, Stretch = Stretch.UniformToFill });
            }

            var tagPill = new Border
            {
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(205, 14, 16, 21)),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(4, 1, 4, 1),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(3)
            };
            tagPill.Child = new TextBlock
            {
                Text = att.CaptureLabel,
                FontSize = 9,
                Foreground = new SolidColorBrush(Colors.White)
            };

            var removeBtn = new Button
            {
                Content = "×",
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(215, 220, 38, 38)),
                Foreground = new SolidColorBrush(Colors.White),
                BorderThickness = new Thickness(0),
                CornerRadius = new CornerRadius(10),
                Width = 18,
                Height = 18,
                Padding = new Thickness(0),
                FontSize = 10,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(2)
            };
            removeBtn.Click += (_, _) =>
            {
                _pendingAttachments.Remove(att);
                RefreshAttachmentStrip();
                EvaluateVisionBanner();
            };

            grid.Children.Add(tagPill);
            grid.Children.Add(removeBtn);
            card.Child = grid;
            AttachmentsStrip.Children.Add(card);
        }

        EvaluateVisionBanner();
    }

    private void EvaluateVisionBanner()
    {
        AiModelInfo current = _providerManager.GetSelectedModel(_settingsService.Current);
        if (_pendingAttachments.Count == 0 || current.SupportsVision)
        {
            VisionBanner.Visibility = Visibility.Collapsed;
            return;
        }

        VisionBanner.Visibility = Visibility.Visible;
        TxtVisionDesc.Text = _loc.Format("VisionWarningDesc", current.DisplayName);
        VisionSwitchChips.Children.Clear();

        foreach (AiModelInfo alt in _providerManager.GetVisionCapableModels(_settingsService.Current, current.Id).Take(3))
        {
            var chip = new Button
            {
                Content = $"{alt.DisplayName}",
                Style = (Style)Application.Current.Resources["AgPillButtonStyle"]
            };
            chip.Click += (_, _) => SelectModel(alt);
            VisionSwitchChips.Children.Add(chip);
        }
    }

    private void ShowQuotaBanner(QuotaErrorInfo quota)
    {
        QuotaBanner.Visibility = Visibility.Visible;
        string retry = quota.RetryAfterSeconds.HasValue
            ? $" ({_loc.Format("QuotaRetryIn", quota.RetryAfterSeconds.Value)})"
            : "";
        TxtQuotaDetail.Text = $"{quota.ProviderName} ({quota.ModelId}): {quota.Message}{retry}";

        QuotaSwitchButtons.Children.Clear();
        int maxBtns = _settingsService.Current.PanelMode == PanelLayoutMode.Spotlight ? 3 : 2;
        foreach (AiModelInfo alt in _providerManager.GetAlternateModels(_settingsService.Current, quota.ModelId).Take(maxBtns))
        {
            var btn = new Button
            {
                Content = $"{_loc["SwitchNow"]}: {alt.DisplayName}",
                Style = (Style)Application.Current.Resources["AgPillButtonStyle"]
            };
            btn.Click += (_, _) =>
            {
                SelectModel(alt);
                QuotaBanner.Visibility = Visibility.Collapsed;
            };
            QuotaSwitchButtons.Children.Add(btn);
        }
    }

    private void OnGlobalHotkeyPressed(object? sender, HotkeyAction action)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            switch (action)
            {
                case HotkeyAction.CircleCapture:
                    BeginScreenCapture(CaptureMode.Circle);
                    break;
                case HotkeyAction.RectangleCapture:
                    BeginScreenCapture(CaptureMode.Rectangle);
                    break;
                case HotkeyAction.ActiveWindowCapture:
                    BeginScreenCapture(CaptureMode.ActiveWindow);
                    break;
                case HotkeyAction.FullScreenCapture:
                    BeginScreenCapture(CaptureMode.FullScreen);
                    break;
                case HotkeyAction.TogglePanel:
                    TogglePanelVisibility();
                    break;
            }
        });
    }

    private void ShowPanelAnimated()
    {
        if (_appWindow == null) return;

        // Restore backdrop & UI caches after tray sleep
        _activeBackdropKey = string.Empty;
        ApplyThemeAndWindowLayout(animateOpen: false);
        RenderActiveSession();
        RefreshAttachmentStrip();
        if (_isSidebarOpen) RefreshSidebarHistory(TxtSearchChats.Text);

        PositionWindowForCurrentMode();
        _appWindow.Show();
        Win32InteropHelper.ForceForegroundWindow(_hwnd);
        SpringAnimationHelper.AnimateOpenFromBottom(
            RootThemeGrid,
            _settingsService.Current.AnimationsEnabled,
            slideOffsetY: _settingsService.Current.PanelMode == PanelLayoutMode.Spotlight ? 28f : 44f);
        TxtPromptInput.Focus(FocusState.Programmatic);
    }

    private async Task HidePanelToTrayAnimatedAsync()
    {
        if (_appWindow == null || _isAnimatingHide || !_appWindow.IsVisible)
            return;

        _isAnimatingHide = true;
        try
        {
            await SpringAnimationHelper.AnimateCloseToBottomAsync(
                RootThemeGrid,
                _settingsService.Current.AnimationsEnabled,
                slideOffsetY: _settingsService.Current.PanelMode == PanelLayoutMode.Spotlight ? 26f : 40f);

            _appWindow.Hide();

            if (!_isDemoMode)
            {
                // Detach SystemBackdrop & clear heavy visual trees to drop GPU + physical RAM sharply
                SystemBackdrop = null;
                _activeBackdropKey = string.Empty;
                MessagesStack.Children.Clear();
                AttachmentsStrip.Children.Clear();
                ChatHistoryStack.Children.Clear();
                Win32InteropHelper.TrimProcessMemory(deepTrim: true);
            }
        }
        finally
        {
            _isAnimatingHide = false;
        }
    }

    private void TogglePanelVisibility()
    {
        if (_appWindow == null) return;
        if (_appWindow.IsVisible)
            _ = HidePanelToTrayAnimatedAsync();
        else
            ShowPanelAnimated();
    }

    private void ToggleLayoutFromTray()
    {
        _settingsService.Current.PanelMode = _settingsService.Current.PanelMode == PanelLayoutMode.BottomRight
            ? PanelLayoutMode.Spotlight
            : PanelLayoutMode.BottomRight;
        _settingsService.Save();
        ShowPanelAnimated();
    }

    private void OpenSettingsFromTray()
    {
        ShowPanelAnimated();
        SettingsPanel.ReloadFromSettings();
        ChatWorkspaceGrid.Visibility = Visibility.Collapsed;
        SettingsPanel.Visibility = Visibility.Visible;
    }

    public void BeginScreenCapture(CaptureMode mode)
    {
        if (_activeOverlay != null) return;

        string dayDir = _chatStorage.GetDailyCaptureDirectory();
        AppSettings s = _settingsService.Current;

        if (mode == CaptureMode.ActiveWindow)
        {
            ImageAttachment? att = _captureService.CaptureActiveWindow(_hwnd, s.CaptureMaxDimension, s.CaptureJpegQuality, dayDir, _loc["OverlayWindow"]);
            AttachCapturedImage(att);
            ShowPanelAnimated();
            return;
        }

        if (mode == CaptureMode.FullScreen)
        {
            bool wasShown = _appWindow?.IsVisible ?? false;
            if (wasShown && !_isDemoMode)
                _appWindow?.Hide();

            ImageAttachment full = _captureService.CaptureFullScreen(s.CaptureMaxDimension, s.CaptureJpegQuality, dayDir, _loc["OverlayFull"]);
            AttachCapturedImage(full);
            ShowPanelAnimated();
            return;
        }

        bool wasVisible = _appWindow?.IsVisible ?? false;
        if (wasVisible && !_isDemoMode)
            _appWindow?.Hide();

        var desktopBmp = _captureService.CaptureVirtualScreenBitmap(out System.Drawing.Rectangle vBounds);
        _activeOverlay = new CaptureOverlayWindow(_captureService, _loc, s, dayDir, _hwnd, mode, desktopBmp, vBounds);
        _activeOverlay.CaptureCompleted += att =>
        {
            _activeOverlay = null;
            if (att != null)
            {
                AttachCapturedImage(att);
                if (!_isDemoMode) ShowPanelAnimated();
            }
            else if (wasVisible && !_isDemoMode)
            {
                ShowPanelAnimated();
            }
        };
        _activeOverlay.Activate();
    }

    private void AttachCapturedImage(ImageAttachment? att)
    {
        if (att == null) return;
        if (_pendingAttachments.Count >= _settingsService.Current.MaxAttachmentsPerMessage)
        {
            _pendingAttachments.RemoveAt(0);
        }
        _pendingAttachments.Add(att);
        RefreshAttachmentStrip();
    }

    private async Task SendCurrentPromptAsync()
    {
        if (_isStreaming)
        {
            _streamCts?.Cancel();
            return;
        }

        string prompt = TxtPromptInput.Text.Trim();
        if (string.IsNullOrEmpty(prompt) && _pendingAttachments.Count == 0)
            return;

        AiModelInfo model = _providerManager.GetSelectedModel(_settingsService.Current);
        if (_pendingAttachments.Count > 0 && !model.SupportsVision)
        {
            EvaluateVisionBanner();
            return;
        }

        var attachmentsToSend = _pendingAttachments.ToList();
        _pendingAttachments.Clear();
        RefreshAttachmentStrip();

        var userMsg = new ChatMessage
        {
            Role = "user",
            Content = string.IsNullOrEmpty(prompt) ? "[Screen Share]" : prompt,
            ModelId = model.Id,
            ModelDisplayName = model.DisplayName,
            Attachments = attachmentsToSend
        };

        if (_activeSession.Messages.Count == 0)
        {
            _activeSession.Title = userMsg.Content.Length > 36 ? userMsg.Content[..36] + "…" : userMsg.Content;
        }

        _activeSession.Messages.Add(userMsg);
        _activeSession.UpdatedAt = DateTimeOffset.Now;
        TxtPromptInput.Text = string.Empty;

        var assistantMsg = new ChatMessage
        {
            Role = "assistant",
            Content = string.Empty,
            ModelId = model.Id,
            ModelDisplayName = model.DisplayName,
            IsStreaming = true
        };
        _activeSession.Messages.Add(assistantMsg);

        EmptyStatePanel.Visibility = Visibility.Collapsed;
        MessagesStack.Visibility = Visibility.Visible;
        MessagesStack.Children.Add(BuildMessageCard(userMsg, out _));
        MessagesStack.Children.Add(BuildMessageCard(assistantMsg, out StackPanel streamingHost));
        ChatScrollViewer.UpdateLayout();
        ChatScrollViewer.ChangeView(null, ChatScrollViewer.ScrollableHeight, null);
        RefreshSidebarHistory(TxtSearchChats.Text);

        _isStreaming = true;
        TxtSendOrStop.Text = _loc["Stop"];
        IconSendOrStop.Glyph = "\uE71A";
        _streamCts = new CancellationTokenSource();

        var sb = new StringBuilder();
        long lastUiUpdateTicks = Environment.TickCount64;
        try
        {
            var history = _activeSession.Messages.Take(_activeSession.Messages.Count - 2).ToList();
            await foreach (string chunk in _providerManager.StreamChatAsync(
                _settingsService.Current,
                model,
                history,
                userMsg.Content,
                attachmentsToSend,
                _streamCts.Token))
            {
                sb.Append(chunk);
                assistantMsg.Content = sb.ToString();

                long now = Environment.TickCount64;
                if (now - lastUiUpdateTicks >= 45)
                {
                    lastUiUpdateTicks = now;
                    PopulateContentBlocks(streamingHost, assistantMsg);
                    ChatScrollViewer.ChangeView(null, ChatScrollViewer.ScrollableHeight, null);
                }
            }
        }
        catch (OperationCanceledException)
        {
            if (sb.Length == 0) assistantMsg.Content = "[Stopped]";
        }
        catch (QuotaExceededException qex)
        {
            assistantMsg.IsError = true;
            assistantMsg.Content = $"{qex.ProviderName}: {qex.Message}";
            ShowQuotaBanner(new QuotaErrorInfo
            {
                ProviderName = qex.ProviderName,
                ModelId = qex.ModelId,
                Message = qex.Message,
                RetryAfterSeconds = qex.RetryAfterSeconds
            });
        }
        catch (Exception ex)
        {
            assistantMsg.IsError = true;
            assistantMsg.Content = ex.Message;
        }
        finally
        {
            assistantMsg.IsStreaming = false;
            _isStreaming = false;
            TxtSendOrStop.Text = _loc["Send"];
            IconSendOrStop.Glyph = "\uE724";
            _activeSession.UpdatedAt = DateTimeOffset.Now;
            if (!_isDemoMode) _chatStorage.SaveSessions(_sessions);
            RenderActiveSession();
        }
    }

    private void CreateNewSession(bool save = true)
    {
        _activeSession = new ChatSession
        {
            Title = _loc["NewChat"],
            ModelId = _settingsService.Current.ActiveModelId
        };
        _sessions.Insert(0, _activeSession);
        if (save && !_isDemoMode) _chatStorage.SaveSessions(_sessions);
        RefreshSidebarHistory(TxtSearchChats.Text);
        RenderActiveSession();
    }

    private void DeleteSession(ChatSession session)
    {
        _sessions.Remove(session);
        if (_activeSession.Id == session.Id)
        {
            if (_sessions.Count > 0)
                _activeSession = _sessions[0];
            else
                CreateNewSession(save: false);
        }
        if (!_isDemoMode) _chatStorage.SaveSessions(_sessions);
        RefreshSidebarHistory(TxtSearchChats.Text);
        RenderActiveSession();
    }

    private void ClearAllChats()
    {
        _sessions.Clear();
        CreateNewSession(save: false);
        if (!_isDemoMode) _chatStorage.ClearAll(_sessions);
        RefreshSidebarHistory();
        RenderActiveSession();
    }

    private Brush GetThemeBrush(string key)
    {
        string themeKey = RootThemeGrid.RequestedTheme == ElementTheme.Light ? "Light" : "Dark";
        foreach (ResourceDictionary dict in Application.Current.Resources.MergedDictionaries)
        {
            if (dict.ThemeDictionaries.TryGetValue(themeKey, out object? tdObj) &&
                tdObj is ResourceDictionary td &&
                td.TryGetValue(key, out object? val) &&
                val is Brush brush)
            {
                return brush;
            }
        }
        if (Application.Current.Resources.TryGetValue(key, out object? appRes) && appRes is Brush ab)
            return ab;
        return new SolidColorBrush(Colors.Gray);
    }

    private void BtnHamburger_Click(object sender, RoutedEventArgs e)
    {
        _isSidebarOpen = !_isSidebarOpen;
        SidebarColumn.Width = new GridLength(_isSidebarOpen ? 225 : 0);
        SidebarPanel.Visibility = _isSidebarOpen ? Visibility.Visible : Visibility.Collapsed;
        if (_isSidebarOpen)
        {
            RefreshSidebarHistory(TxtSearchChats.Text);
            SpringAnimationHelper.AnimateFadeScaleIn(SidebarPanel, _settingsService.Current.AnimationsEnabled);
        }
        PositionWindowForCurrentMode();
    }

    private void BtnNewChat_Click(object sender, RoutedEventArgs e) => CreateNewSession();

    private void TxtSearchChats_TextChanged(object sender, TextChangedEventArgs e)
        => RefreshSidebarHistory(TxtSearchChats.Text);

    private void BtnQuickCapture_Click(object sender, RoutedEventArgs e)
        => BeginScreenCapture(_settingsService.Current.DefaultCaptureMode);

    private void BtnHintRect_Click(object sender, RoutedEventArgs e)
        => BeginScreenCapture(CaptureMode.Rectangle);

    private void BtnStealthToggle_Click(object sender, RoutedEventArgs e)
    {
        _settingsService.Current.ExcludeFromScreenShare = !_settingsService.Current.ExcludeFromScreenShare;
        _settingsService.Save();
        ApplyThemeAndWindowLayout(animateOpen: false);
    }

    private void BtnLayoutToggle_Click(object sender, RoutedEventArgs e)
    {
        _settingsService.Current.PanelMode = _settingsService.Current.PanelMode == PanelLayoutMode.BottomRight
            ? PanelLayoutMode.Spotlight
            : PanelLayoutMode.BottomRight;
        _settingsService.Save();
        ApplyThemeAndWindowLayout(animateOpen: true);
    }

    private void BtnThemeToggle_Click(object sender, RoutedEventArgs e)
    {
        // Cycle cleanly: Dark -> Light -> LiquidGlass (Experimental) -> Dark
        string current = _settingsService.Current.Theme;
        if (string.Equals(current, "Dark", StringComparison.OrdinalIgnoreCase))
        {
            _settingsService.Current.Theme = "Light";
            if (string.Equals(_settingsService.Current.BackdropStyle, "LiquidGlass", StringComparison.OrdinalIgnoreCase))
                _settingsService.Current.BackdropStyle = "Acrylic";
        }
        else if (string.Equals(current, "Light", StringComparison.OrdinalIgnoreCase))
        {
            _settingsService.Current.Theme = "LiquidGlass";
            _settingsService.Current.TransparentMode = true;
            _settingsService.Current.BackdropStyle = "LiquidGlass";
        }
        else
        {
            _settingsService.Current.Theme = "Dark";
            _settingsService.Current.BackdropStyle = "Acrylic";
        }

        _settingsService.Save();
        ApplyThemeAndWindowLayout(animateOpen: false);
        RefreshAllDynamicThemeSurfaces();
    }

    private void BtnSettings_Click(object sender, RoutedEventArgs e)
    {
        SettingsPanel.ReloadFromSettings();
        ChatWorkspaceGrid.Visibility = Visibility.Collapsed;
        SettingsPanel.Visibility = Visibility.Visible;
        SpringAnimationHelper.AnimateFadeScaleIn(SettingsPanel, _settingsService.Current.AnimationsEnabled);
    }

    private void HideSettings()
    {
        SettingsPanel.Visibility = Visibility.Collapsed;
        ChatWorkspaceGrid.Visibility = Visibility.Visible;
        SpringAnimationHelper.AnimateFadeScaleIn(ChatWorkspaceGrid, _settingsService.Current.AnimationsEnabled);
    }

    private void BtnMinimize_Click(object sender, RoutedEventArgs e)
        => _ = HidePanelToTrayAnimatedAsync();

    private void BtnDismissQuota_Click(object sender, RoutedEventArgs e)
        => QuotaBanner.Visibility = Visibility.Collapsed;

    private async void BtnSendOrStop_Click(object sender, RoutedEventArgs e)
        => await SendCurrentPromptAsync();

    private void BtnVoiceStub_Click(object sender, RoutedEventArgs e)
    {
        TxtPromptInput.PlaceholderText = _loc["VoiceComingSoonDesc"];
    }

    private async void BtnAttachFile_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker();
        picker.FileTypeFilter.Add(".png");
        picker.FileTypeFilter.Add(".jpg");
        picker.FileTypeFilter.Add(".jpeg");
        picker.FileTypeFilter.Add(".webp");
        InitializeWithWindow.Initialize(picker, _hwnd);

        IReadOnlyList<StorageFile>? files = await picker.PickMultipleFilesAsync();
        if (files == null || files.Count == 0) return;

        string dayDir = _chatStorage.GetDailyCaptureDirectory();
        foreach (StorageFile file in files)
        {
            ImageAttachment? att = await _captureService.ImportExistingImageAsync(
                file.Path,
                _settingsService.Current.CaptureMaxDimension,
                _settingsService.Current.CaptureJpegQuality,
                dayDir,
                file.Name);
            AttachCapturedImage(att);
        }
    }

    private void RootThemeGrid_DragOver(object sender, DragEventArgs e)
    {
        if (e.DataView.Contains(StandardDataFormats.StorageItems))
            e.AcceptedOperation = DataPackageOperation.Copy;
    }

    private async void RootThemeGrid_Drop(object sender, DragEventArgs e)
    {
        if (!e.DataView.Contains(StandardDataFormats.StorageItems)) return;
        IReadOnlyList<IStorageItem> items = await e.DataView.GetStorageItemsAsync();
        string dayDir = _chatStorage.GetDailyCaptureDirectory();
        foreach (IStorageItem item in items)
        {
            if (item is StorageFile file &&
                (file.FileType.Equals(".png", StringComparison.OrdinalIgnoreCase) ||
                 file.FileType.Equals(".jpg", StringComparison.OrdinalIgnoreCase) ||
                 file.FileType.Equals(".jpeg", StringComparison.OrdinalIgnoreCase) ||
                 file.FileType.Equals(".webp", StringComparison.OrdinalIgnoreCase)))
            {
                ImageAttachment? att = await _captureService.ImportExistingImageAsync(
                    file.Path,
                    _settingsService.Current.CaptureMaxDimension,
                    _settingsService.Current.CaptureJpegQuality,
                    dayDir,
                    file.Name);
                AttachCapturedImage(att);
            }
        }
    }

    private async void TxtPromptInput_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            CoreVirtualKeyStates shift = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift);
            if (!shift.HasFlag(CoreVirtualKeyStates.Down))
            {
                e.Handled = true;
                await SendCurrentPromptAsync();
            }
        }
    }

    private async void TxtPromptInput_Paste(object sender, TextControlPasteEventArgs e)
    {
        DataPackageView dpv = Clipboard.GetContent();
        if (dpv.Contains(StandardDataFormats.Bitmap))
        {
            e.Handled = true;
            RandomAccessStreamReference imgRef = await dpv.GetBitmapAsync();
            using IRandomAccessStreamWithContentType stream = await imgRef.OpenReadAsync();
            using var ms = new MemoryStream();
            await stream.AsStreamForRead().CopyToAsync(ms);
            ImageAttachment att = _captureService.SaveRawImageBytes(
                ms.ToArray(),
                _settingsService.Current.CaptureMaxDimension,
                _settingsService.Current.CaptureJpegQuality,
                _chatStorage.GetDailyCaptureDirectory(),
                "Clipboard");
            AttachCapturedImage(att);
        }
    }

    // =========================================================================
    // Alpha 0.1.1 Visual & RAM Verification Mode (--demo-screenshots)
    // =========================================================================
    public async Task RunDemoScreenshotsAsync(string outputDir)
    {
        Directory.CreateDirectory(outputDir);
        string sampleDir = Path.Combine(outputDir, "_sample_assets");
        Directory.CreateDirectory(sampleDir);

        string cap1 = CreateSampleCaptureImage(Path.Combine(sampleDir, "circle_code.jpg"), "Clean Box Crop • App.cs:42", System.Drawing.Color.FromArgb(24, 32, 50), System.Drawing.Color.FromArgb(78, 141, 245));
        string cap2 = CreateSampleCaptureImage(Path.Combine(sampleDir, "rect_trace.jpg"), "Rect Capture • StackTrace", System.Drawing.Color.FromArgb(35, 22, 34), System.Drawing.Color.FromArgb(124, 107, 245));
        string cap3 = CreateSampleCaptureImage(Path.Combine(sampleDir, "ui_card.jpg"), "Window • WinUI Inspector", System.Drawing.Color.FromArgb(18, 42, 46), System.Drawing.Color.FromArgb(56, 189, 248));

        var demoSession1 = new ChatSession
        {
            Title = "NullReferenceException Düzeltme",
            UpdatedAt = DateTimeOffset.Now,
            ModelId = "gemini-4-hydrogen",
            Messages = new List<ChatMessage>
            {
                new()
                {
                    Role = "user",
                    Content = "Kalemle çevirdiğim bu koddaki hatayı bul ve daha temiz hale getir.",
                    Timestamp = DateTimeOffset.Now.AddMinutes(-3),
                    Attachments = new List<ImageAttachment>
                    {
                        new() { FilePath = cap1, CaptureLabel = "Daire / Kalem", Width = 640, Height = 360, ByteSize = 24800 }
                    }
                },
                new()
                {
                    Role = "assistant",
                    ModelDisplayName = "Gemini 4 Hydrogen",
                    Timestamp = DateTimeOffset.Now.AddMinutes(-2),
                    Content = "`AppSettings.Providers` sözlüğü ilk yüklemede null olabiliyor.\n\n```csharp\nsettings.Providers ??= AppSettings.CreateDefaultProviders();\nif (settings.Providers.TryGetValue(type, out var cfg))\n    return cfg;\n```\n\n`??=` ile güvenli varsayılan atama eklendi."
                }
            }
        };

        var demoSession2 = new ChatSession
        {
            Title = "WinUI 3 Liquid Glass & RAM Trim",
            UpdatedAt = DateTimeOffset.Now.AddHours(-2),
            ModelId = "claude-sonnet-5-5",
            Messages = new List<ChatMessage> { new() { Role = "user", Content = "Arka plan RAM trim testi" } }
        };

        var demoSession3 = new ChatSession
        {
            Title = "Local Ollama Qwen3-VL Kurulumu",
            UpdatedAt = DateTimeOffset.Now.AddDays(-1),
            ModelId = "qwen3-vl:8b",
            Messages = new List<ChatMessage> { new() { Role = "user", Content = "qwen3-vl:8b ekran analizi testi" } }
        };

        _sessions = new List<ChatSession> { demoSession1, demoSession2, demoSession3 };
        _activeSession = demoSession1;

        // 1. Dark Compact Mode (Bottom-Right)
        _settingsService.Current.Theme = "Dark";
        _settingsService.Current.TransparentMode = true;
        _settingsService.Current.BackdropStyle = "Acrylic";
        _settingsService.Current.PanelMode = PanelLayoutMode.BottomRight;
        _settingsService.Current.Language = "tr";
        _settingsService.Current.ActiveModelId = "gemini-4-hydrogen";
        _settingsService.Current.ActiveProvider = ProviderType.GoogleAiStudio;
        _isSidebarOpen = false;
        SidebarColumn.Width = new GridLength(0);
        SidebarPanel.Visibility = Visibility.Collapsed;
        QuotaBanner.Visibility = Visibility.Collapsed;
        VisionBanner.Visibility = Visibility.Collapsed;
        ApplyThemeAndWindowLayout(animateOpen: false);
        ApplyLocalization();
        RefreshAllDynamicThemeSurfaces();
        RootThemeGrid.UpdateLayout();
        await Task.Delay(950);
        double visibleWs = Win32InteropHelper.GetWorkingSetMb();
        double visiblePriv = Win32InteropHelper.GetPrivateMemoryMb();
        ScreenCaptureService.CaptureWindowToPng(_hwnd, Path.Combine(outputDir, "01-dark-compact.png"));

        // 2. Light / White Compact Mode
        _settingsService.Current.Theme = "Light";
        ApplyThemeAndWindowLayout(animateOpen: false);
        RefreshAllDynamicThemeSurfaces();
        RootThemeGrid.UpdateLayout();
        await Task.Delay(550);
        ScreenCaptureService.CaptureWindowToPng(_hwnd, Path.Combine(outputDir, "02-light-compact.png"));

        // 3. Experimental Liquid Glass Theme (Compact Mode)
        _settingsService.Current.Theme = "LiquidGlass";
        _settingsService.Current.BackdropStyle = "LiquidGlass";
        _settingsService.Current.TransparentMode = true;
        ApplyThemeAndWindowLayout(animateOpen: false);
        RefreshAllDynamicThemeSurfaces();
        RootThemeGrid.UpdateLayout();
        await Task.Delay(550);
        ScreenCaptureService.CaptureWindowToPng(_hwnd, Path.Combine(outputDir, "03-liquid-glass-experimental.png"));

        // 4. Spotlight Mode + Multi-Image (3 captures) + Non-Vision Model Warning
        _settingsService.Current.Theme = "Dark";
        _settingsService.Current.BackdropStyle = "Acrylic";
        _settingsService.Current.PanelMode = PanelLayoutMode.Spotlight;
        _settingsService.Current.ActiveModelId = "gpt-oss-20b";
        _settingsService.Current.ActiveProvider = ProviderType.LocalAi;
        _pendingAttachments.Clear();
        _pendingAttachments.Add(new ImageAttachment { FilePath = cap1, CaptureLabel = "Daire", Width = 640, Height = 360, ByteSize = 24800 });
        _pendingAttachments.Add(new ImageAttachment { FilePath = cap2, CaptureLabel = "Dikdörtgen", Width = 640, Height = 360, ByteSize = 19400 });
        _pendingAttachments.Add(new ImageAttachment { FilePath = cap3, CaptureLabel = "Pencere", Width = 640, Height = 360, ByteSize = 21200 });
        ApplyThemeAndWindowLayout(animateOpen: false);
        RefreshAllDynamicThemeSurfaces();
        RootThemeGrid.UpdateLayout();
        await Task.Delay(550);
        ScreenCaptureService.CaptureWindowToPng(_hwnd, Path.Combine(outputDir, "04-spotlight-multi-image-vision.png"));

        // 5. Hamburger History Sidebar + Quota Exceeded Banner
        _pendingAttachments.Clear();
        RefreshAttachmentStrip();
        _settingsService.Current.PanelMode = PanelLayoutMode.BottomRight;
        _settingsService.Current.ActiveModelId = "claude-sonnet-5-5";
        _settingsService.Current.ActiveProvider = ProviderType.Claude;
        _isSidebarOpen = true;
        SidebarColumn.Width = new GridLength(225);
        SidebarPanel.Visibility = Visibility.Visible;
        ApplyThemeAndWindowLayout(animateOpen: false);
        RefreshAllDynamicThemeSurfaces();
        ShowQuotaBanner(new QuotaErrorInfo
        {
            ProviderName = "Claude",
            ModelId = "claude-sonnet-5-5",
            Message = "Rate limit exceeded for current tier (429).",
            RetryAfterSeconds = 28
        });
        RootThemeGrid.UpdateLayout();
        await Task.Delay(550);
        ScreenCaptureService.CaptureWindowToPng(_hwnd, Path.Combine(outputDir, "05-hamburger-history-and-quota.png"));

        // 6. Settings Panel (Liquid Glass + 2026 Models + Hotkey Recorder)
        QuotaBanner.Visibility = Visibility.Collapsed;
        _isSidebarOpen = false;
        SidebarColumn.Width = new GridLength(0);
        SidebarPanel.Visibility = Visibility.Collapsed;
        _settingsService.Current.PanelMode = PanelLayoutMode.Spotlight;
        _settingsService.Current.Theme = "LiquidGlass";
        _settingsService.Current.BackdropStyle = "LiquidGlass";
        ApplyThemeAndWindowLayout(animateOpen: false);
        SettingsPanel.ReloadFromSettings();
        ChatWorkspaceGrid.Visibility = Visibility.Collapsed;
        SettingsPanel.Visibility = Visibility.Visible;
        RootThemeGrid.UpdateLayout();
        await Task.Delay(550);
        ScreenCaptureService.CaptureWindowToPng(_hwnd, Path.Combine(outputDir, "06-settings-2026-models-and-themes.png"));

        // 7. Capture Overlay with White Shadowed Gemini Star Cursor & Drawn Circle
        SettingsPanel.Visibility = Visibility.Collapsed;
        ChatWorkspaceGrid.Visibility = Visibility.Visible;
        var desktopBmp = _captureService.CaptureVirtualScreenBitmap(out System.Drawing.Rectangle vBounds);
        var overlay = new CaptureOverlayWindow(
            _captureService,
            _loc,
            _settingsService.Current,
            sampleDir,
            _hwnd,
            CaptureMode.Circle,
            desktopBmp,
            vBounds);
        overlay.Activate();
        await Task.Delay(650);
        overlay.RenderDemoSelection();
        await Task.Delay(450);
        IntPtr overlayHwnd = WindowNative.GetWindowHandle(overlay);
        ScreenCaptureService.CaptureWindowToPng(overlayHwnd, Path.Combine(outputDir, "07-capture-overlay-gemini-star.png"));
        overlay.Close();

        // Measure background tray RAM after releasing UI caches & EmptyWorkingSet
        SystemBackdrop = null;
        MessagesStack.Children.Clear();
        AttachmentsStrip.Children.Clear();
        ChatHistoryStack.Children.Clear();
        _appWindow?.Hide();
        await Task.Delay(150);
        Win32InteropHelper.TrimProcessMemory(deepTrim: true);
        await Task.Delay(150);
        double trayWs = Win32InteropHelper.GetWorkingSetMb();
        double trayPriv = Win32InteropHelper.GetPrivateMemoryMb();

        File.WriteAllText(
            Path.Combine(outputDir, "ram-metrics.txt"),
            $"VisibleWorkingSetMB={visibleWs:0.0}\nVisiblePrivateMB={visiblePriv:0.0}\nTrayTrimmedWorkingSetMB={trayWs:0.0}\nTrayTrimmedPrivateMB={trayPriv:0.0}\n");

        try { Directory.Delete(sampleDir, recursive: true); } catch { }
    }

    private static string CreateSampleCaptureImage(string path, string title, System.Drawing.Color bg, System.Drawing.Color accent)
    {
        using var bmp = new System.Drawing.Bitmap(480, 270);
        using (var g = System.Drawing.Graphics.FromImage(bmp))
        {
            g.Clear(bg);
            using var pen = new System.Drawing.Pen(accent, 3);
            g.DrawRectangle(pen, 12, 12, 456, 246);
            using var font = new System.Drawing.Font("Consolas", 14, System.Drawing.FontStyle.Bold);
            using var brush = new System.Drawing.SolidBrush(System.Drawing.Color.White);
            g.DrawString(title, font, brush, 24, 28);
            using var codeFont = new System.Drawing.Font("Consolas", 11);
            using var subBrush = new System.Drawing.SolidBrush(System.Drawing.Color.LightSteelBlue);
            g.DrawString("if (providers.TryGetValue(type, out var cfg))", codeFont, subBrush, 24, 72);
            g.DrawString("    return StreamAsync(cfg, model, ct);", codeFont, subBrush, 24, 98);
        }
        bmp.Save(path, System.Drawing.Imaging.ImageFormat.Jpeg);
        return path;
    }
}
