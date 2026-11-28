using System;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using LuckyLiquidGlassBrush = LiquidGlassWinUI.LiquidGlassBrush;
using HlslLiquidGlassBrush = WinUI.Composition.Hlsl.LiquidGlassBrush;

namespace ShaTalk.Services;

/// <summary>
/// Factory and diagnostics helper for both Liquid Glass shader engines:
/// 1) luckyelysia/LiquidGlassWinUI (LiquidGlassBrush)
/// 2) Millennium-Science-Technology-R-D-Inst/WinUI.Composition.Hlsl (LiquidGlassBrush)
/// Both engines patch process-level wuceffectsi.dll / Composition internals, so activating
/// more than one engine per process is guarded cleanly to avoid revision-mismatch collisions.
/// </summary>
public static class GlassMaterialService
{
    private static string? _activeNativeEngine;

    public static string? ActiveNativeEngine => _activeNativeEngine;

    public static bool CanActivateEngine(string engineName)
        => _activeNativeEngine == null || string.Equals(_activeNativeEngine, engineName, StringComparison.OrdinalIgnoreCase);

    public static string? LastLuckyGlassError
    {
        get
        {
            if (!CanActivateEngine("LiquidGlass"))
                return null;
            try
            {
                return LuckyLiquidGlassBrush.LastError;
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        }
    }

    public static Brush CreateLiquidGlassWinUiBrush(bool isDark, double shapeRadius = 0.45, double blurAmount = 2.4)
    {
        if (!CanActivateEngine("LiquidGlass"))
            return CreateFrostedFallbackBrush(isDark);

        try
        {
            _activeNativeEngine = "LiquidGlass";
            return new LuckyLiquidGlassBrush
            {
                BlurAmount = blurAmount,
                BloomAmount = 0.35,
                RefThickness = 32,
                RefFactor = 1.58,
                RefDispersion = 5.0,
                DispersionRange = 0.45,
                RefFresnelRange = 44,
                RefFresnelHardness = 18,
                RefFresnelFactor = 26,
                GlareAngle = -135,
                GlareFactor = isDark ? 48 : 64,
                GlareOppositeFactor = 36,
                GlareRange = 32,
                GlareHardness = 16,
                GlareConvergence = 72,
                ShapeRadius = Math.Clamp(shapeRadius, 0.05, 0.95),
                ShapeRoundness = 4.2,
                Saturation = 1.18,
                Contrast = isDark ? 1.08 : 1.03,
                Exposure = isDark ? 0.96 : 1.08,
                Brightness = isDark ? -0.05 : 0.02,
                Vibrance = 0.16,
                TintR = isDark ? 20 : 242,
                TintG = isDark ? 28 : 248,
                TintB = isDark ? 48 : 255,
                TintA = isDark ? 0.28 : 0.24,
                FallbackColor = isDark
                    ? Color.FromArgb(0xB4, 0x14, 0x19, 0x26)
                    : Color.FromArgb(0xCC, 0xF5, 0xF8, 0xFD)
            };
        }
        catch
        {
            return CreateFrostedFallbackBrush(isDark);
        }
    }

    public static Brush CreateHlslLiquidGlassBrush(bool isDark, double cornerRadius = 18, double rasterizationScale = 1.0)
    {
        if (!CanActivateEngine("HlslGlass"))
            return CreateFrostedFallbackBrush(isDark);

        try
        {
            _activeNativeEngine = "HlslGlass";
            return new HlslLiquidGlassBrush
            {
                IsEnabled = true,
                BlurRadius = 14,
                RefractionStrength = 22,
                DispersionStrength = 1.35,
                CornerRadius = cornerRadius,
                ShapeRoundness = 4.2,
                RasterizationScale = Math.Max(1.0, rasterizationScale),
                BezelWidth = 24,
                GlassThickness = 46,
                RefractiveIndex = 1.48,
                BorderThickness = 1.25,
                HighlightStrength = isDark ? 0.72 : 0.88,
                HighlightSharpness = 1.6,
                InnerShadowStrength = isDark ? 0.14 : 0.06,
                EdgeSoftness = 1.0,
                MaterialOpacity = 1.0,
                TintRed = isDark ? 0.08 : 0.95,
                TintGreen = isDark ? 0.11 : 0.97,
                TintBlue = isDark ? 0.19 : 1.0,
                TintOpacity = isDark ? 0.26 : 0.18,
                Saturation = 1.20,
                Contrast = isDark ? 1.06 : 1.02,
                Exposure = isDark ? -0.08 : 0.06,
                LightAngle = -0.95,
                FallbackColor = isDark
                    ? Color.FromArgb(0xB4, 0x14, 0x19, 0x26)
                    : Color.FromArgb(0xCC, 0xF5, 0xF8, 0xFD)
            };
        }
        catch
        {
            return CreateFrostedFallbackBrush(isDark);
        }
    }

    public static Brush CreateFrostedFallbackBrush(bool isDark)
    {
        return new AcrylicBrush
        {
            TintColor = isDark ? Color.FromArgb(0xFF, 0x16, 0x1B, 0x26) : Color.FromArgb(0xFF, 0xF4, 0xF8, 0xFE),
            TintOpacity = isDark ? 0.62 : 0.72,
            FallbackColor = isDark ? Color.FromArgb(0xCC, 0x15, 0x19, 0x24) : Color.FromArgb(0xDD, 0xF4, 0xF8, 0xFE)
        };
    }
}
