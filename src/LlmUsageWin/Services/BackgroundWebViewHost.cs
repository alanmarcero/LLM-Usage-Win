using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using LlmUsageWin.Models;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace LlmUsageWin.Services;

/// <summary>
/// Hidden offscreen WPF window that hosts background WebView2 controls at 1024x768
/// so SPAs (chatgpt.com, claude.ai, cursor.com) hydrate cleanly without showing on screen
/// or appearing in Alt+Tab / taskbar.
/// </summary>
public sealed class BackgroundWebViewHost : IDisposable
{
    private const int GwlExStyle = -20;
    private const int WsExToolWindow = 0x00000080;
    private const int WsExNoActivate = 0x08000000;

    [DllImport("user32.dll", EntryPoint = "GetWindowLong")]
    private static extern int GetWindowLong32(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLong")]
    private static extern int SetWindowLong32(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr")]
    private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr")]
    private static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    public static BackgroundWebViewHost Shared { get; } = new();

    private Window? _hostWindow;
    private Grid? _rootGrid;
    private readonly Dictionary<string, WebView2> _controls = new(StringComparer.Ordinal);
    private bool _disposed;

    private void EnsureHostWindow()
    {
        if (_hostWindow is not null) return;

        _rootGrid = new Grid();
        _hostWindow = new Window
        {
            Title = "LLM Usage Background Host",
            Width = 1024,
            Height = 768,
            Left = -32000,
            Top = -32000,
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false,
            ShowActivated = false,
            Content = _rootGrid
        };

        _hostWindow.SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(_hostWindow).Handle;
            if (hwnd != IntPtr.Zero)
            {
                var exStyle = GetWindowLong(hwnd, GwlExStyle);
                SetWindowLong(hwnd, GwlExStyle, exStyle | WsExToolWindow | WsExNoActivate);
            }
        };

        // Show offscreen without activation so WebView2 gets a valid HWND & layout size.
        _hostWindow.Show();
    }

    public async Task<WebView2> GetOrCreateWebViewAsync(UsageProvider provider)
    {
        EnsureHostWindow();
        if (_controls.TryGetValue(provider.Id, out var existing) && existing.CoreWebView2 is not null)
            return existing;

        if (existing is null)
        {
            existing = new WebView2
            {
                Width = 1024,
                Height = 768
            };
            _rootGrid!.Children.Add(existing);
            _controls[provider.Id] = existing;
        }

        var env = await WebViewEnvironmentManager.Shared.GetOrCreateEnvironmentAsync(provider);
        await existing.EnsureCoreWebView2Async(env);
        if (existing.CoreWebView2 is { } core)
        {
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
        }
        return existing;
    }

    public WebView2? TryGetExisting(string providerId) =>
        _controls.TryGetValue(providerId, out var wv) ? wv : null;

    public void DestroyWebView(string providerId)
    {
        if (!_controls.Remove(providerId, out var wv)) return;
        try
        {
            _rootGrid?.Children.Remove(wv);
            wv.Dispose();
        }
        catch { }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        foreach (var wv in _controls.Values.ToList())
        {
            try { wv.Dispose(); } catch { }
        }
        _controls.Clear();
        try { _hostWindow?.Close(); } catch { }
        _hostWindow = null;
    }

    private static long GetWindowLong(IntPtr hwnd, int index) =>
        IntPtr.Size == 8 ? GetWindowLongPtr64(hwnd, index).ToInt64() : GetWindowLong32(hwnd, index);

    private static void SetWindowLong(IntPtr hwnd, int index, long value)
    {
        if (IntPtr.Size == 8) SetWindowLongPtr64(hwnd, index, new IntPtr(value));
        else SetWindowLong32(hwnd, index, (int)value);
    }
}
