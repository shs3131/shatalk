using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using ShaTalk.Models;
using ShaTalk.Services;
using WinRT.Interop;

namespace ShaTalk.Views;

public sealed partial class CaptureOverlayWindow : Window
{
    private readonly ScreenCaptureService _captureService;
    private readonly LocalizationService _loc;
    private readonly AppSettings _settings;
    private readonly string _outputDir;
    private readonly IntPtr _callerHwnd;

    private Bitmap? _desktopBitmap;
    private Rectangle _virtualBounds;
    private CaptureMode _activeMode;
    private bool _isDrawing;
    private Windows.Foundation.Point _startDip;
    private readonly List<Windows.Foundation.Point> _dipPoints = new();
    private double _rasterScale = 1.0;

    public event Action<ImageAttachment?>? CaptureCompleted;

    public CaptureOverlayWindow(
        ScreenCaptureService captureService,
        LocalizationService loc,
        AppSettings settings,
        string outputDir,
        IntPtr callerHwnd,
        CaptureMode initialMode,
        Bitmap frozenDesktop,
        Rectangle virtualBounds)
    {
        _captureService = captureService;
        _loc = loc;
        _settings = settings;
        _outputDir = outputDir;
        _callerHwnd = callerHwnd;
        _activeMode = initialMode is CaptureMode.Circle or CaptureMode.Rectangle ? initialMode : CaptureMode.Circle;
        _desktopBitmap = frozenDesktop;
        _virtualBounds = virtualBounds;

        InitializeComponent();
        SetupWindow();
        LoadFrozenBackdrop();
        ApplyLocalization();
        UpdateModePills();

        GeminiStarCursor.Visibility = _settings.GeminiStarGlow ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SetupWindow()
    {
        IntPtr hwnd = WindowNative.GetWindowHandle(this);
        WindowId windowId = Win32Interop.GetWindowIdFromWindow(hwnd);
        AppWindow appWindow = AppWindow.GetFromWindowId(windowId);

        if (appWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
            presenter.IsAlwaysOnTop = true;
            try
            {
                presenter.SetBorderAndTitleBar(false, false);
            }
            catch
            {
                presenter.SetBorderAndTitleBar(true, false);
            }
        }

        Win32InteropHelper.MakeBorderlessPopup(hwnd);
        appWindow.MoveAndResize(new Windows.Graphics.RectInt32(
            _virtualBounds.X,
            _virtualBounds.Y,
            _virtualBounds.Width,
            _virtualBounds.Height));

        uint dpi = Win32InteropHelper.GetDpiForWindow(hwnd);
        _rasterScale = dpi > 0 ? dpi / 96.0 : 1.0;

        RootGrid.Loaded += (_, _) => RootGrid.Focus(FocusState.Programmatic);
    }

    private void LoadFrozenBackdrop()
    {
        if (_desktopBitmap == null) return;

        int w = _desktopBitmap.Width;
        int h = _desktopBitmap.Height;
        var wb = new WriteableBitmap(w, h);

        BitmapData bmpData = _desktopBitmap.LockBits(
            new Rectangle(0, 0, w, h),
            ImageLockMode.ReadOnly,
            PixelFormat.Format32bppArgb);
        try
        {
            int rowBytes = w * 4;
            byte[] rowBuf = new byte[rowBytes];
            using Stream pixelStream = wb.PixelBuffer.AsStream();
            for (int y = 0; y < h; y++)
            {
                IntPtr srcPtr = IntPtr.Add(bmpData.Scan0, y * bmpData.Stride);
                Marshal.Copy(srcPtr, rowBuf, 0, rowBytes);
                pixelStream.Write(rowBuf, 0, rowBytes);
            }
        }
        finally
        {
            _desktopBitmap.UnlockBits(bmpData);
        }

        BackdropImage.Source = wb;
    }

    private void ApplyLocalization()
    {
        TxtCircleMode.Text = _loc["OverlayCircle"];
        TxtRectMode.Text = _loc["OverlayRect"];
        TxtWindowMode.Text = _loc["OverlayWindow"];
        TxtFullMode.Text = _loc["OverlayFull"];
        TxtHint.Text = _loc["OverlayHint"];
        TxtCancel.Text = _loc["OverlayCancel"];
    }

    private void UpdateModePills()
    {
        var activeBg = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 78, 141, 245));
        var activeFg = new SolidColorBrush(Colors.White);
        var inactiveBg = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 28, 32, 43));
        var inactiveFg = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 241, 245, 249));
        var inactiveBorder = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 39, 45, 61));

        bool isCircle = _activeMode == CaptureMode.Circle;
        BtnCircleMode.Background = isCircle ? activeBg : inactiveBg;
        BtnCircleMode.Foreground = isCircle ? activeFg : inactiveFg;
        BtnCircleMode.BorderBrush = isCircle ? activeBg : inactiveBorder;

        bool isRect = _activeMode == CaptureMode.Rectangle;
        BtnRectMode.Background = isRect ? activeBg : inactiveBg;
        BtnRectMode.Foreground = isRect ? activeFg : inactiveFg;
        BtnRectMode.BorderBrush = isRect ? activeBg : inactiveBorder;
    }

    /// <summary>
    /// Used by automated demo screenshot mode to render an authentic drawn circle + Gemini star cursor.
    /// </summary>
    public void RenderDemoSelection(double centerXRatio = 0.50, double centerYRatio = 0.52, double radiusX = 210, double radiusY = 145)
    {
        double w = RootGrid.ActualWidth > 100 ? RootGrid.ActualWidth : _virtualBounds.Width / _rasterScale;
        double h = RootGrid.ActualHeight > 100 ? RootGrid.ActualHeight : _virtualBounds.Height / _rasterScale;
        double cx = w * centerXRatio;
        double cy = h * centerYRatio;

        LassoPolyline.Points.Clear();
        LassoGlowPolyline.Points.Clear();

        for (int i = 0; i <= 48; i++)
        {
            double angle = (i / 48.0) * Math.PI * 2.0;
            // Natural slight hand-drawn variation
            double wobble = 1.0 + 0.03 * Math.Sin(angle * 3.0);
            var pt = new Windows.Foundation.Point(
                cx + Math.Cos(angle) * radiusX * wobble,
                cy + Math.Sin(angle) * radiusY * wobble);
            LassoPolyline.Points.Add(pt);
            LassoGlowPolyline.Points.Add(pt);
        }

        LassoPolyline.Visibility = Visibility.Visible;
        LassoGlowPolyline.Visibility = Visibility.Visible;

        double starX = cx + radiusX - 6;
        double starY = cy + 18;
        Canvas.SetLeft(GeminiStarCursor, starX);
        Canvas.SetTop(GeminiStarCursor, starY);
        GeminiStarCursor.Visibility = Visibility.Visible;

        DimensionText.Text = $"{(int)(radiusX * 2)} × {(int)(radiusY * 2)} px";
        Canvas.SetLeft(DimensionBadge, cx - radiusX);
        Canvas.SetTop(DimensionBadge, cy - radiusY - 32);
        DimensionBadge.Visibility = Visibility.Visible;
    }

    private void RootGrid_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (e.GetCurrentPoint(RootGrid).Properties.IsRightButtonPressed)
        {
            CancelAndClose();
            return;
        }

        _isDrawing = true;
        _startDip = e.GetCurrentPoint(RootGrid).Position;
        _dipPoints.Clear();
        _dipPoints.Add(_startDip);
        RootGrid.CapturePointer(e.Pointer);

        if (_activeMode == CaptureMode.Circle)
        {
            LassoPolyline.Points.Clear();
            LassoGlowPolyline.Points.Clear();
            LassoPolyline.Points.Add(_startDip);
            LassoGlowPolyline.Points.Add(_startDip);
            LassoPolyline.Visibility = Visibility.Visible;
            LassoGlowPolyline.Visibility = Visibility.Visible;
            RectSelectionBox.Visibility = Visibility.Collapsed;
        }
        else
        {
            RectSelectionBox.Visibility = Visibility.Visible;
            LassoPolyline.Visibility = Visibility.Collapsed;
            LassoGlowPolyline.Visibility = Visibility.Collapsed;
            Canvas.SetLeft(RectSelectionBox, _startDip.X);
            Canvas.SetTop(RectSelectionBox, _startDip.Y);
            RectSelectionBox.Width = 2;
            RectSelectionBox.Height = 2;
        }
    }

    private void RootGrid_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        Windows.Foundation.Point pos = e.GetCurrentPoint(RootGrid).Position;

        if (_settings.GeminiStarGlow)
        {
            Canvas.SetLeft(GeminiStarCursor, pos.X + 10);
            Canvas.SetTop(GeminiStarCursor, pos.Y + 12);
        }

        if (!_isDrawing) return;

        if (_activeMode == CaptureMode.Circle)
        {
            Windows.Foundation.Point last = _dipPoints[^1];
            double dx = pos.X - last.X;
            double dy = pos.Y - last.Y;
            if ((dx * dx + dy * dy) >= 9.0)
            {
                _dipPoints.Add(pos);
                LassoPolyline.Points.Add(pos);
                LassoGlowPolyline.Points.Add(pos);
                UpdateDimensionBadgeFromLasso();
            }
        }
        else
        {
            double x = Math.Min(_startDip.X, pos.X);
            double y = Math.Min(_startDip.Y, pos.Y);
            double w = Math.Abs(pos.X - _startDip.X);
            double h = Math.Abs(pos.Y - _startDip.Y);
            Canvas.SetLeft(RectSelectionBox, x);
            Canvas.SetTop(RectSelectionBox, y);
            RectSelectionBox.Width = w;
            RectSelectionBox.Height = h;

            DimensionText.Text = $"{(int)(w * _rasterScale)} × {(int)(h * _rasterScale)} px";
            Canvas.SetLeft(DimensionBadge, x);
            Canvas.SetTop(DimensionBadge, Math.Max(4, y - 28));
            DimensionBadge.Visibility = w > 12 && h > 12 ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private void UpdateDimensionBadgeFromLasso()
    {
        if (_dipPoints.Count < 2) return;
        double minX = _dipPoints.Min(p => p.X);
        double maxX = _dipPoints.Max(p => p.X);
        double minY = _dipPoints.Min(p => p.Y);
        double maxY = _dipPoints.Max(p => p.Y);
        double w = maxX - minX;
        double h = maxY - minY;
        if (w < 16 || h < 16) return;

        DimensionText.Text = $"{(int)(w * _rasterScale)} × {(int)(h * _rasterScale)} px";
        Canvas.SetLeft(DimensionBadge, minX);
        Canvas.SetTop(DimensionBadge, Math.Max(4, minY - 28));
        DimensionBadge.Visibility = Visibility.Visible;
    }

    private void RootGrid_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (!_isDrawing) return;
        _isDrawing = false;
        RootGrid.ReleasePointerCaptures();

        Windows.Foundation.Point endPos = e.GetCurrentPoint(RootGrid).Position;
        _dipPoints.Add(endPos);

        if (_desktopBitmap == null)
        {
            CancelAndClose();
            return;
        }

        double scaleX = _desktopBitmap.Width / Math.Max(1.0, RootGrid.ActualWidth);
        double scaleY = _desktopBitmap.Height / Math.Max(1.0, RootGrid.ActualHeight);

        if (_activeMode == CaptureMode.Circle)
        {
            double minX = _dipPoints.Min(p => p.X);
            double maxX = _dipPoints.Max(p => p.X);
            double minY = _dipPoints.Min(p => p.Y);
            double maxY = _dipPoints.Max(p => p.Y);

            // Clear pen stroke UI immediately so no pen trail lingers
            LassoPolyline.Points.Clear();
            LassoGlowPolyline.Points.Clear();
            LassoPolyline.Visibility = Visibility.Collapsed;
            LassoGlowPolyline.Visibility = Visibility.Collapsed;
            DimensionBadge.Visibility = Visibility.Collapsed;

            if (maxX - minX < 14 || maxY - minY < 14)
            {
                CancelAndClose();
                return;
            }

            // Fit a clean padded box cleanly around the user's freehand pen strokes
            const int padPx = 8;
            int px = Math.Max(0, (int)Math.Round(minX * scaleX) - padPx);
            int py = Math.Max(0, (int)Math.Round(minY * scaleY) - padPx);
            int rightPx = Math.Min(_desktopBitmap.Width, (int)Math.Round(maxX * scaleX) + padPx);
            int bottomPx = Math.Min(_desktopBitmap.Height, (int)Math.Round(maxY * scaleY) + padPx);
            int pw = Math.Max(8, rightPx - px);
            int ph = Math.Max(8, bottomPx - py);

            var screenRect = new Rectangle(_virtualBounds.X + px, _virtualBounds.Y + py, pw, ph);
            ImageAttachment result = _captureService.CropAndSave(
                _desktopBitmap,
                _virtualBounds,
                screenRect,
                null,
                false,
                _settings.CaptureMaxDimension,
                _settings.CaptureJpegQuality,
                _outputDir,
                _loc["OverlayCircle"]);

            FinishWithAttachment(result);
        }
        else
        {
            double minX = Math.Min(_startDip.X, endPos.X);
            double minY = Math.Min(_startDip.Y, endPos.Y);
            double w = Math.Abs(endPos.X - _startDip.X);
            double h = Math.Abs(endPos.Y - _startDip.Y);

            if (w < 12 || h < 12)
            {
                CancelAndClose();
                return;
            }

            int px = (int)Math.Round(minX * scaleX);
            int py = (int)Math.Round(minY * scaleY);
            int pw = (int)Math.Round(w * scaleX);
            int ph = (int)Math.Round(h * scaleY);

            var screenRect = new Rectangle(_virtualBounds.X + px, _virtualBounds.Y + py, pw, ph);
            ImageAttachment result = _captureService.CropAndSave(
                _desktopBitmap,
                _virtualBounds,
                screenRect,
                null,
                false,
                _settings.CaptureMaxDimension,
                _settings.CaptureJpegQuality,
                _outputDir,
                _loc["OverlayRect"]);

            FinishWithAttachment(result);
        }
    }

    private void RootGrid_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Escape)
        {
            CancelAndClose();
        }
    }

    private void BtnCircleMode_Click(object sender, RoutedEventArgs e)
    {
        _activeMode = CaptureMode.Circle;
        UpdateModePills();
    }

    private void BtnRectMode_Click(object sender, RoutedEventArgs e)
    {
        _activeMode = CaptureMode.Rectangle;
        UpdateModePills();
    }

    private void BtnWindowMode_Click(object sender, RoutedEventArgs e)
    {
        DisposeDesktopBitmap();
        HideAndCapture(() => _captureService.CaptureActiveWindow(_callerHwnd, _settings.CaptureMaxDimension, _settings.CaptureJpegQuality, _outputDir, _loc["OverlayWindow"]));
    }

    private void BtnFullMode_Click(object sender, RoutedEventArgs e)
    {
        if (_desktopBitmap != null)
        {
            var fullRect = _virtualBounds;
            ImageAttachment result = _captureService.CropAndSave(
                _desktopBitmap,
                _virtualBounds,
                fullRect,
                null,
                false,
                _settings.CaptureMaxDimension,
                _settings.CaptureJpegQuality,
                _outputDir,
                _loc["OverlayFull"]);
            FinishWithAttachment(result);
            return;
        }

        ImageAttachment full = _captureService.CaptureFullScreen(_settings.CaptureMaxDimension, _settings.CaptureJpegQuality, _outputDir, _loc["OverlayFull"]);
        FinishWithAttachment(full);
    }

    private void HideAndCapture(Func<ImageAttachment?> captureAction)
    {
        var callback = CaptureCompleted;
        CaptureCompleted = null;
        Close();
        ImageAttachment? item = captureAction();
        callback?.Invoke(item);
    }

    private void BtnCancel_Click(object sender, RoutedEventArgs e) => CancelAndClose();

    private void FinishWithAttachment(ImageAttachment? item)
    {
        DisposeDesktopBitmap();
        var callback = CaptureCompleted;
        CaptureCompleted = null;
        Close();
        callback?.Invoke(item);
    }

    private void CancelAndClose()
    {
        DisposeDesktopBitmap();
        var callback = CaptureCompleted;
        CaptureCompleted = null;
        Close();
        callback?.Invoke(null);
    }

    private void DisposeDesktopBitmap()
    {
        BackdropImage.Source = null;
        _desktopBitmap?.Dispose();
        _desktopBitmap = null;
    }
}
