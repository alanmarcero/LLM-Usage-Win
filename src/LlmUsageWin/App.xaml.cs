using System.Threading;
using System.Windows;
using LlmUsageWin.Models;
using LlmUsageWin.Services;
using LlmUsageWin.Views;
using Microsoft.Win32;

namespace LlmUsageWin;

public partial class App : System.Windows.Application
{
    private const string SingleInstanceMutexName = @"Local\AlanMarcero.LLMUsageWin.SingleInstance";

    private Mutex? _singleInstanceMutex;
    private TrayController? _trayController;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstanceMutex = new Mutex(initiallyOwned: true, SingleInstanceMutexName, out var createdNew);
        if (!createdNew)
        {
            Shutdown(0);
            return;
        }

        ThemeHelper.ApplyToApplication();
        SystemEvents.UserPreferenceChanged += OnSystemPreferenceChanged;
        AppConfig.Shared.PropertyChanged += OnConfigChanged;

        _trayController = new TrayController();
        _trayController.Initialize();
    }

    private void OnSystemPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category == UserPreferenceCategory.General)
            Dispatcher.BeginInvoke(RefreshGlobalTheme);
    }

    private void OnConfigChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AppConfig.ThemeMode))
            Dispatcher.BeginInvoke(RefreshGlobalTheme);
    }

    private void RefreshGlobalTheme()
    {
        ThemeHelper.ApplyToApplication();
        foreach (Window win in Windows)
        {
            if (win.IsVisible)
                ThemeHelper.ApplyWindowChrome(win);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        SystemEvents.UserPreferenceChanged -= OnSystemPreferenceChanged;
        AppConfig.Shared.PropertyChanged -= OnConfigChanged;
        _trayController?.Dispose();
        BackgroundWebViewHost.Shared.Dispose();
        try { _singleInstanceMutex?.ReleaseMutex(); } catch { }
        _singleInstanceMutex?.Dispose();
        base.OnExit(e);
    }
}
