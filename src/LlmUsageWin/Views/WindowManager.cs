using System.Diagnostics;
using System.Windows;
using LlmUsageWin.Models;
using LlmUsageWin.Services;

namespace LlmUsageWin.Views;

/// <summary>
/// Manages standalone auxiliary windows (Usage Browser per provider, Model Price Cheat Sheet,
/// Settings, Debug Info, About) and safe external URL opening.
/// </summary>
public sealed class WindowManager
{
    private readonly Dictionary<string, UsageBrowserWindow> _browserWindows = new(StringComparer.Ordinal);
    private ModelPriceCheatSheetWindow? _priceWindow;
    private SettingsWindow? _settingsWindow;
    private DebugWindow? _debugWindow;
    private AboutWindow? _aboutWindow;

    public void OpenUsageWindow(UsageProvider provider, UsageService service)
    {
        if (_browserWindows.TryGetValue(provider.Id, out var existing))
        {
            BringToFront(existing);
            return;
        }

        var win = new UsageBrowserWindow(provider, service);
        win.Closed += (_, _) => _browserWindows.Remove(provider.Id);
        _browserWindows[provider.Id] = win;
        win.Show();
        BringToFront(win);
    }

    public void CloseUsageWindow(UsageProvider provider)
    {
        if (_browserWindows.TryGetValue(provider.Id, out var existing))
            existing.Close();
    }

    public void ShowModelPriceCheatSheet()
    {
        if (_priceWindow is not null)
        {
            BringToFront(_priceWindow);
            return;
        }

        _priceWindow = new ModelPriceCheatSheetWindow();
        _priceWindow.Closed += (_, _) => _priceWindow = null;
        _priceWindow.Show();
        BringToFront(_priceWindow);
    }

    public void ShowSettings()
    {
        if (_settingsWindow is not null)
        {
            BringToFront(_settingsWindow);
            return;
        }

        _settingsWindow = new SettingsWindow();
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
        BringToFront(_settingsWindow);
    }

    public void ShowDebugInfo(string text)
    {
        if (_debugWindow is not null)
        {
            _debugWindow.SetDebugText(text);
            BringToFront(_debugWindow);
            return;
        }

        _debugWindow = new DebugWindow(text);
        _debugWindow.Closed += (_, _) => _debugWindow = null;
        _debugWindow.Show();
        BringToFront(_debugWindow);
    }

    public void ShowAbout()
    {
        if (_aboutWindow is not null)
        {
            BringToFront(_aboutWindow);
            return;
        }

        _aboutWindow = new AboutWindow();
        _aboutWindow.Closed += (_, _) => _aboutWindow = null;
        _aboutWindow.Show();
        BringToFront(_aboutWindow);
    }

    public void CloseAll()
    {
        foreach (var w in _browserWindows.Values.ToList())
        {
            try { w.Close(); } catch { }
        }
        _browserWindows.Clear();
        try { _priceWindow?.Close(); } catch { }
        try { _settingsWindow?.Close(); } catch { }
        try { _debugWindow?.Close(); } catch { }
        try { _aboutWindow?.Close(); } catch { }
    }

    public static void OpenExternalUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return;
        if (!string.Equals(uri.Scheme, "https", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(uri.Scheme, "http", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch { }
    }

    private static void BringToFront(Window window)
    {
        if (window.WindowState == WindowState.Minimized)
            window.WindowState = WindowState.Normal;
        window.Show();
        window.Activate();
        window.Topmost = true;
        window.Topmost = false;
        window.Focus();
    }
}
