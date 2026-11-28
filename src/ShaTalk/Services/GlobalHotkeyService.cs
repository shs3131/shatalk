using System;
using System.Collections.Generic;
using ShaTalk.Models;
using Windows.System;

namespace ShaTalk.Services;

public enum HotkeyAction
{
    CircleCapture = 1,
    RectangleCapture = 2,
    ActiveWindowCapture = 3,
    FullScreenCapture = 4,
    TogglePanel = 5
}

public sealed class GlobalHotkeyService : IDisposable
{
    private readonly IntPtr _hwnd;
    private readonly Win32InteropHelper.SubclassProc _subclassProc;
    private readonly UIntPtr _subclassId = new(101);
    private readonly List<int> _registeredIds = new();
    private bool _isSubclassed;

    public event EventHandler<HotkeyAction>? HotkeyPressed;
    public event Func<uint, IntPtr, IntPtr, bool>? WindowMessageFilter;
    public Dictionary<HotkeyAction, string> RegistrationErrors { get; } = new();

    public GlobalHotkeyService(IntPtr hwnd)
    {
        _hwnd = hwnd;
        _subclassProc = WindowProc;
        if (_hwnd != IntPtr.Zero)
        {
            _isSubclassed = Win32InteropHelper.SetWindowSubclass(_hwnd, _subclassProc, _subclassId, UIntPtr.Zero);
        }
    }

    public void ApplyBindings(HotkeyBindings bindings)
    {
        UnregisterAll();
        RegistrationErrors.Clear();

        if (!bindings.Enabled)
            return;

        if (bindings.CircleEnabled)
            RegisterSingle(HotkeyAction.CircleCapture, bindings.CircleCapture);
        if (bindings.RectangleEnabled)
            RegisterSingle(HotkeyAction.RectangleCapture, bindings.RectangleCapture);
        if (bindings.ActiveWindowEnabled)
            RegisterSingle(HotkeyAction.ActiveWindowCapture, bindings.ActiveWindowCapture);
        if (bindings.FullScreenEnabled)
            RegisterSingle(HotkeyAction.FullScreenCapture, bindings.FullScreenCapture);
        if (bindings.TogglePanelEnabled)
            RegisterSingle(HotkeyAction.TogglePanel, bindings.TogglePanel);
    }

    private void RegisterSingle(HotkeyAction action, string? combo)
    {
        if (string.IsNullOrWhiteSpace(combo) || _hwnd == IntPtr.Zero)
            return;

        if (!TryParseHotkey(combo, out uint modifiers, out uint vk))
        {
            RegistrationErrors[action] = $"Invalid hotkey syntax: {combo}";
            return;
        }

        int id = (int)action;
        if (Win32InteropHelper.RegisterHotKey(_hwnd, id, modifiers | Win32InteropHelper.MOD_NOREPEAT, vk))
        {
            _registeredIds.Add(id);
        }
        else
        {
            RegistrationErrors[action] = $"Could not register {combo}";
        }
    }

    public void UnregisterAll()
    {
        foreach (int id in _registeredIds)
        {
            Win32InteropHelper.UnregisterHotKey(_hwnd, id);
        }
        _registeredIds.Clear();
    }

    private IntPtr WindowProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam, UIntPtr uIdSubclass, UIntPtr dwRefData)
    {
        if (uMsg == Win32InteropHelper.WM_HOTKEY)
        {
            int id = wParam.ToInt32();
            if (Enum.IsDefined(typeof(HotkeyAction), id))
            {
                HotkeyPressed?.Invoke(this, (HotkeyAction)id);
                return IntPtr.Zero;
            }
        }

        if (WindowMessageFilter != null)
        {
            foreach (Delegate d in WindowMessageFilter.GetInvocationList())
            {
                if (d is Func<uint, IntPtr, IntPtr, bool> handler && handler(uMsg, wParam, lParam))
                    return IntPtr.Zero;
            }
        }

        return Win32InteropHelper.DefSubclassProc(hWnd, uMsg, wParam, lParam);
    }

    public static string? FormatKeyCombo(bool ctrl, bool alt, bool shift, bool win, VirtualKey key)
    {
        // Ignore lone modifier key presses
        if (key is VirtualKey.Control or VirtualKey.LeftControl or VirtualKey.RightControl
            or VirtualKey.Menu or VirtualKey.LeftMenu or VirtualKey.RightMenu
            or VirtualKey.Shift or VirtualKey.LeftShift or VirtualKey.RightShift
            or VirtualKey.LeftWindows or VirtualKey.RightWindows or VirtualKey.None)
        {
            return null;
        }

        string? keyName = key switch
        {
            VirtualKey.Space => "Space",
            VirtualKey.Enter => "Enter",
            VirtualKey.Tab => "Tab",
            VirtualKey.Snapshot => "PrintScreen",
            >= VirtualKey.A and <= VirtualKey.Z => ((char)('A' + (key - VirtualKey.A))).ToString(),
            >= VirtualKey.Number0 and <= VirtualKey.Number9 => ((char)('0' + (key - VirtualKey.Number0))).ToString(),
            >= VirtualKey.NumberPad0 and <= VirtualKey.NumberPad9 => ((char)('0' + (key - VirtualKey.NumberPad0))).ToString(),
            >= VirtualKey.F1 and <= VirtualKey.F24 => $"F{(int)key - (int)VirtualKey.F1 + 1}",
            _ => null
        };

        if (keyName == null)
            return null;

        var parts = new List<string>();
        if (ctrl) parts.Add("Ctrl");
        if (alt) parts.Add("Alt");
        if (shift) parts.Add("Shift");
        if (win) parts.Add("Win");

        // Require at least one modifier unless it's F1-F24 or PrintScreen
        bool isStandaloneAllowed = key is (>= VirtualKey.F1 and <= VirtualKey.F24) or VirtualKey.Snapshot;
        if (parts.Count == 0 && !isStandaloneAllowed)
            return null;

        parts.Add(keyName);
        return string.Join("+", parts);
    }

    public static bool TryParseHotkey(string combo, out uint modifiers, out uint virtualKey)
    {
        modifiers = 0;
        virtualKey = 0;

        string[] parts = combo.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0) return false;

        foreach (string raw in parts)
        {
            string token = raw.ToUpperInvariant();
            switch (token)
            {
                case "ALT":
                    modifiers |= Win32InteropHelper.MOD_ALT;
                    break;
                case "CTRL":
                case "CONTROL":
                    modifiers |= Win32InteropHelper.MOD_CONTROL;
                    break;
                case "SHIFT":
                    modifiers |= Win32InteropHelper.MOD_SHIFT;
                    break;
                case "WIN":
                case "WINDOWS":
                    modifiers |= Win32InteropHelper.MOD_WIN;
                    break;
                case "SPACE":
                    virtualKey = 0x20;
                    break;
                case "ENTER":
                case "RETURN":
                    virtualKey = 0x0D;
                    break;
                case "ESC":
                case "ESCAPE":
                    virtualKey = 0x1B;
                    break;
                case "TAB":
                    virtualKey = 0x09;
                    break;
                case "PRINTSCREEN":
                case "PRTSC":
                    virtualKey = 0x2C;
                    break;
                default:
                    if (token.Length == 1)
                    {
                        char c = token[0];
                        if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))
                        {
                            virtualKey = c;
                        }
                    }
                    else if (token.StartsWith('F') && int.TryParse(token[1..], out int fNum) && fNum >= 1 && fNum <= 24)
                    {
                        virtualKey = (uint)(0x70 + (fNum - 1));
                    }
                    break;
            }
        }

        return virtualKey != 0;
    }

    public void Dispose()
    {
        UnregisterAll();
        if (_isSubclassed && _hwnd != IntPtr.Zero)
        {
            Win32InteropHelper.RemoveWindowSubclass(_hwnd, _subclassProc, _subclassId);
            _isSubclassed = false;
        }
    }
}
