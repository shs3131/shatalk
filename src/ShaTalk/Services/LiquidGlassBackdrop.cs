using Microsoft.UI.Composition;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace ShaTalk.Services;

/// <summary>
/// Experimental lightweight Windows 11 Liquid Glass backdrop built on DesktopAcrylicKind.Thin.
/// Zero extra offscreen blur render targets; Windows DWM handles compositing.
/// </summary>
public sealed class LiquidGlassBackdrop : SystemBackdrop
{
    private DesktopAcrylicController? _controller;
    private SystemBackdropConfiguration? _config;
    private bool _isDark = true;

    public void UpdateTheme(bool isDark)
    {
        _isDark = isDark;
        if (_controller != null)
            ApplyTuning(_controller, _isDark);
    }

    protected override void OnTargetConnected(ICompositionSupportsSystemBackdrop connectedTarget, XamlRoot xamlRoot)
    {
        base.OnTargetConnected(connectedTarget, xamlRoot);
        try
        {
            _controller = new DesktopAcrylicController
            {
                Kind = DesktopAcrylicKind.Thin
            };
        }
        catch
        {
            _controller = new DesktopAcrylicController();
        }

        ApplyTuning(_controller, _isDark);
        _config = GetDefaultSystemBackdropConfiguration(connectedTarget, xamlRoot);
        _controller.SetSystemBackdropConfiguration(_config);
        _controller.AddSystemBackdropTarget(connectedTarget);
    }

    protected override void OnDefaultSystemBackdropConfigurationChanged(ICompositionSupportsSystemBackdrop target, XamlRoot xamlRoot)
    {
        if (_controller == null) return;
        _config = GetDefaultSystemBackdropConfiguration(target, xamlRoot);
        _controller.SetSystemBackdropConfiguration(_config);
    }

    protected override void OnTargetDisconnected(ICompositionSupportsSystemBackdrop disconnectedTarget)
    {
        base.OnTargetDisconnected(disconnectedTarget);
        _controller?.Dispose();
        _controller = null;
        _config = null;
    }

    private static void ApplyTuning(DesktopAcrylicController controller, bool isDark)
    {
        if (isDark)
        {
            controller.TintColor = Color.FromArgb(255, 16, 22, 36);
            controller.FallbackColor = Color.FromArgb(255, 14, 17, 25);
            controller.TintOpacity = 0.18f;
            controller.LuminosityOpacity = 0.44f;
        }
        else
        {
            controller.TintColor = Color.FromArgb(255, 240, 246, 255);
            controller.FallbackColor = Color.FromArgb(255, 244, 248, 252);
            controller.TintOpacity = 0.22f;
            controller.LuminosityOpacity = 0.54f;
        }
    }
}
