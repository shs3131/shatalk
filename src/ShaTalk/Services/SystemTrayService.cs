using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace ShaTalk.Services;

public sealed class SystemTrayService : IDisposable
{
    private const uint TrayIconId = 1;
    private const uint CmdToggle = 1001;
    private const uint CmdCircle = 1002;
    private const uint CmdRectangle = 1003;
    private const uint CmdFullScreen = 1004;
    private const uint CmdToggleLayout = 1005;
    private const uint CmdSettings = 1006;
    private const uint CmdExit = 1007;

    private readonly IntPtr _hwnd;
    private readonly LocalizationService _loc;
    private IntPtr _hIcon;
    private Win32InteropHelper.NOTIFYICONDATAW _nid;
    private bool _added;

    public event EventHandler? ToggleRequested;
    public event EventHandler? CircleCaptureRequested;
    public event EventHandler? RectangleCaptureRequested;
    public event EventHandler? FullScreenCaptureRequested;
    public event EventHandler? ToggleLayoutRequested;
    public event EventHandler? SettingsRequested;
    public event EventHandler? ExitRequested;

    public SystemTrayService(IntPtr hwnd, LocalizationService loc)
    {
        _hwnd = hwnd;
        _loc = loc;
        _hIcon = CreateGeminiStarTrayIcon();

        _nid = new Win32InteropHelper.NOTIFYICONDATAW
        {
            cbSize = (uint)Marshal.SizeOf<Win32InteropHelper.NOTIFYICONDATAW>(),
            hWnd = _hwnd,
            uID = TrayIconId,
            uFlags = Win32InteropHelper.NIF_MESSAGE | Win32InteropHelper.NIF_ICON | Win32InteropHelper.NIF_TIP,
            uCallbackMessage = Win32InteropHelper.WM_TRAYICON,
            hIcon = _hIcon,
            szTip = "ShaTalk — Ekran Paylaşımlı AI Asistan"
        };

        if (_hwnd != IntPtr.Zero)
        {
            _added = Win32InteropHelper.Shell_NotifyIconW(Win32InteropHelper.NIM_ADD, ref _nid);
        }
    }

    public void UpdateTooltip(string tip)
    {
        if (!_added) return;
        _nid.szTip = tip.Length > 120 ? tip[..120] : tip;
        Win32InteropHelper.Shell_NotifyIconW(Win32InteropHelper.NIM_MODIFY, ref _nid);
    }

    public bool HandleWindowMessage(uint uMsg, IntPtr wParam, IntPtr lParam)
    {
        if (uMsg == Win32InteropHelper.WM_SHATALK_SHOW)
        {
            ToggleRequested?.Invoke(this, EventArgs.Empty);
            return true;
        }

        if (uMsg != Win32InteropHelper.WM_TRAYICON)
            return false;

        int mouseMsg = (int)(lParam.ToInt64() & 0xFFFF);
        if (mouseMsg is Win32InteropHelper.WM_LBUTTONUP or Win32InteropHelper.WM_LBUTTONDBLCLK)
        {
            ToggleRequested?.Invoke(this, EventArgs.Empty);
            return true;
        }

        if (mouseMsg == Win32InteropHelper.WM_RBUTTONUP)
        {
            ShowContextMenu();
            return true;
        }

        return false;
    }

    private void ShowContextMenu()
    {
        IntPtr hMenu = Win32InteropHelper.CreatePopupMenu();
        if (hMenu == IntPtr.Zero) return;

        try
        {
            Win32InteropHelper.AppendMenuW(hMenu, Win32InteropHelper.MF_STRING, (UIntPtr)CmdToggle, _loc["TrayShowHide"]);
            Win32InteropHelper.AppendMenuW(hMenu, Win32InteropHelper.MF_SEPARATOR, UIntPtr.Zero, string.Empty);
            Win32InteropHelper.AppendMenuW(hMenu, Win32InteropHelper.MF_STRING, (UIntPtr)CmdCircle, _loc["CaptureCircle"]);
            Win32InteropHelper.AppendMenuW(hMenu, Win32InteropHelper.MF_STRING, (UIntPtr)CmdRectangle, _loc["CaptureRectangle"]);
            Win32InteropHelper.AppendMenuW(hMenu, Win32InteropHelper.MF_STRING, (UIntPtr)CmdFullScreen, _loc["CaptureFullScreen"]);
            Win32InteropHelper.AppendMenuW(hMenu, Win32InteropHelper.MF_SEPARATOR, UIntPtr.Zero, string.Empty);
            Win32InteropHelper.AppendMenuW(hMenu, Win32InteropHelper.MF_STRING, (UIntPtr)CmdToggleLayout, _loc["TraySwitchLayout"]);
            Win32InteropHelper.AppendMenuW(hMenu, Win32InteropHelper.MF_STRING, (UIntPtr)CmdSettings, _loc["Settings"]);
            Win32InteropHelper.AppendMenuW(hMenu, Win32InteropHelper.MF_SEPARATOR, UIntPtr.Zero, string.Empty);
            Win32InteropHelper.AppendMenuW(hMenu, Win32InteropHelper.MF_STRING, (UIntPtr)CmdExit, _loc["TrayExit"]);

            Win32InteropHelper.GetCursorPos(out Win32InteropHelper.POINT pt);
            Win32InteropHelper.SetForegroundWindow(_hwnd);

            uint cmd = Win32InteropHelper.TrackPopupMenu(
                hMenu,
                Win32InteropHelper.TPM_RIGHTALIGN | Win32InteropHelper.TPM_BOTTOMALIGN | Win32InteropHelper.TPM_RETURNCMD | Win32InteropHelper.TPM_NONOTIFY,
                pt.X,
                pt.Y,
                0,
                _hwnd,
                IntPtr.Zero);

            switch (cmd)
            {
                case CmdToggle:
                    ToggleRequested?.Invoke(this, EventArgs.Empty);
                    break;
                case CmdCircle:
                    CircleCaptureRequested?.Invoke(this, EventArgs.Empty);
                    break;
                case CmdRectangle:
                    RectangleCaptureRequested?.Invoke(this, EventArgs.Empty);
                    break;
                case CmdFullScreen:
                    FullScreenCaptureRequested?.Invoke(this, EventArgs.Empty);
                    break;
                case CmdToggleLayout:
                    ToggleLayoutRequested?.Invoke(this, EventArgs.Empty);
                    break;
                case CmdSettings:
                    SettingsRequested?.Invoke(this, EventArgs.Empty);
                    break;
                case CmdExit:
                    ExitRequested?.Invoke(this, EventArgs.Empty);
                    break;
            }
        }
        finally
        {
            Win32InteropHelper.DestroyMenu(hMenu);
        }
    }

    private static IntPtr CreateGeminiStarTrayIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            using var bgPath = new GraphicsPath();
            bgPath.AddEllipse(1, 1, 30, 30);
            using var bgBrush = new LinearGradientBrush(
                new Point(0, 0),
                new Point(32, 32),
                Color.FromArgb(255, 22, 27, 42),
                Color.FromArgb(255, 14, 16, 24));
            g.FillPath(bgBrush, bgPath);

            using var ringPen = new Pen(Color.FromArgb(210, 78, 141, 245), 1.6f);
            g.DrawEllipse(ringPen, 2, 2, 28, 28);

            // 4-point Gemini star
            using var starPath = new GraphicsPath();
            starPath.AddBezier(16f, 5f, 16.8f, 13f, 19f, 15.2f, 27f, 16f);
            starPath.AddBezier(27f, 16f, 19f, 16.8f, 16.8f, 19f, 16f, 27f);
            starPath.AddBezier(16f, 27f, 15.2f, 19f, 13f, 16.8f, 5f, 16f);
            starPath.AddBezier(5f, 16f, 13f, 15.2f, 15.2f, 13f, 16f, 5f);

            using var starBrush = new LinearGradientBrush(
                new Point(5, 5),
                new Point(27, 27),
                Color.FromArgb(255, 255, 255, 255),
                Color.FromArgb(255, 150, 210, 255));
            g.FillPath(starBrush, starPath);
        }

        return bmp.GetHicon();
    }

    public void Dispose()
    {
        if (_added)
        {
            Win32InteropHelper.Shell_NotifyIconW(Win32InteropHelper.NIM_DELETE, ref _nid);
            _added = false;
        }
        if (_hIcon != IntPtr.Zero)
        {
            Win32InteropHelper.DestroyIcon(_hIcon);
            _hIcon = IntPtr.Zero;
        }
    }
}
