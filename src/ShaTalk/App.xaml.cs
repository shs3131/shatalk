using System;
using System.IO;
using System.Threading;
using Microsoft.UI.Xaml;
using ShaTalk.Services;

namespace ShaTalk;

public partial class App : Application
{
    private static Mutex? _singleInstanceMutex;
    private MainWindow? _window;

    public App()
    {
        InitializeComponent();
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        string[] cmdArgs = Environment.GetCommandLineArgs();
        string? demoOutputDir = null;
        string? demoHlslPng = null;
        for (int i = 0; i < cmdArgs.Length - 1; i++)
        {
            if (string.Equals(cmdArgs[i], "--demo-screenshots", StringComparison.OrdinalIgnoreCase))
            {
                demoOutputDir = Path.GetFullPath(cmdArgs[i + 1]);
                break;
            }
            if (string.Equals(cmdArgs[i], "--demo-hlsl", StringComparison.OrdinalIgnoreCase))
            {
                demoHlslPng = Path.GetFullPath(cmdArgs[i + 1]);
                break;
            }
        }

        if (demoOutputDir == null && demoHlslPng == null)
        {
            _singleInstanceMutex = new Mutex(initiallyOwned: true, @"Local\ShaTalk_Alpha1_SingleInstance", out bool createdNew);
            if (!createdNew)
            {
                IntPtr existing = Win32InteropHelper.FindWindowW(null, "ShaTalk");
                if (existing != IntPtr.Zero)
                {
                    Win32InteropHelper.PostMessage(existing, Win32InteropHelper.WM_SHATALK_SHOW, IntPtr.Zero, IntPtr.Zero);
                }
                Environment.Exit(0);
                return;
            }
        }

        _window = new MainWindow(isDemoMode: demoOutputDir != null || demoHlslPng != null);
        _window.Activate();

        if (demoOutputDir != null || demoHlslPng != null)
        {
            try
            {
                if (demoOutputDir != null)
                    await _window.RunDemoScreenshotsAsync(demoOutputDir);
                else if (demoHlslPng != null)
                    await _window.RunDemoHlslScreenshotAsync(demoHlslPng);
            }
            catch (Exception ex)
            {
                string errDir = demoOutputDir ?? Path.GetDirectoryName(demoHlslPng)!;
                Directory.CreateDirectory(errDir);
                File.WriteAllText(Path.Combine(errDir, "demo_error.txt"), ex.ToString());
                Environment.Exit(1);
            }
            Environment.Exit(0);
        }
    }
}
