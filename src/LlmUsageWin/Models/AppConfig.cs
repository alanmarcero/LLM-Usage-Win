using System.ComponentModel;
using System.Runtime.CompilerServices;
using Microsoft.Win32;
using WpfColor = System.Windows.Media.Color;

namespace LlmUsageWin.Models;

public enum UsageSeverity
{
    None,
    Low,
    Medium,
    High
}

public enum AppThemeMode
{
    System,
    Dark,
    Light
}

public sealed class AppConfig : INotifyPropertyChanged
{
    public const string YellowThresholdKey = "yellowThreshold";
    public const string RedThresholdKey = "redThreshold";
    public const string AutoCheckUpdatesKey = "autoCheckUpdates";
    public const string ThemeModeKey = "themeMode";
    private const string StartupRunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string StartupValueName = "LLM-Usage-Win";

    public static AppConfig Shared { get; } = new(JsonFileSettingsStore.Default);

    private readonly ISettingsStore _store;
    private int _yellowThreshold = 55;
    private int _redThreshold = 85;
    private bool _autoCheckUpdates = true;
    private AppThemeMode _themeMode = AppThemeMode.System;

    public event PropertyChangedEventHandler? PropertyChanged;

    public AppConfig(ISettingsStore store)
    {
        _store = store;
        LoadFromStore();
    }

    public int YellowThreshold
    {
        get => _yellowThreshold;
        set
        {
            var clamped = Math.Clamp(value, 1, Math.Max(1, _redThreshold - 1));
            if (_yellowThreshold == clamped) return;
            _yellowThreshold = clamped;
            SaveToStore();
            OnPropertyChanged();
        }
    }

    public int RedThreshold
    {
        get => _redThreshold;
        set
        {
            var clamped = Math.Clamp(value, Math.Min(100, _yellowThreshold + 1), 100);
            if (_redThreshold == clamped) return;
            _redThreshold = clamped;
            SaveToStore();
            OnPropertyChanged();
        }
    }

    public bool AutoCheckUpdates
    {
        get => _autoCheckUpdates;
        set
        {
            if (_autoCheckUpdates == value) return;
            _autoCheckUpdates = value;
            SaveToStore();
            OnPropertyChanged();
        }
    }

    public AppThemeMode ThemeMode
    {
        get => _themeMode;
        set
        {
            if (_themeMode == value) return;
            _themeMode = value;
            SaveToStore();
            OnPropertyChanged();
        }
    }

    public UsageSeverity SeverityForPercentage(int? percentage)
    {
        if (percentage is null) return UsageSeverity.None;
        if (percentage.Value >= RedThreshold) return UsageSeverity.High;
        if (percentage.Value >= YellowThreshold) return UsageSeverity.Medium;
        return UsageSeverity.Low;
    }

    public WpfColor ColorForPercentage(int? percentage) => SeverityForPercentage(percentage) switch
    {
        UsageSeverity.High => WpfColor.FromRgb(0xF8, 0x71, 0x71),   // Vivid coral red
        UsageSeverity.Medium => WpfColor.FromRgb(0xFB, 0x92, 0x3C), // Warm amber orange
        UsageSeverity.Low => WpfColor.FromRgb(0x34, 0xD3, 0x99),    // Emerald mint
        _ => WpfColor.FromRgb(0x94, 0xA3, 0xB8)
    };

    public WpfColor LightModeColorForPercentage(int? percentage) => SeverityForPercentage(percentage) switch
    {
        UsageSeverity.High => WpfColor.FromRgb(0xDC, 0x26, 0x26),
        UsageSeverity.Medium => WpfColor.FromRgb(0xEA, 0x58, 0x0C),
        UsageSeverity.Low => WpfColor.FromRgb(0x05, 0x96, 0x69),
        _ => WpfColor.FromRgb(0x64, 0x74, 0x8B)
    };

    public WpfColor AdaptiveColorForPercentage(int? percentage, bool isDark) =>
        isDark ? ColorForPercentage(percentage) : LightModeColorForPercentage(percentage);

    public (WpfColor Start, WpfColor End) GradientColorsFor(int percentage) => SeverityForPercentage(percentage) switch
    {
        UsageSeverity.High => (WpfColor.FromRgb(0xEF, 0x44, 0x44), WpfColor.FromRgb(0xFB, 0x71, 0x85)),
        UsageSeverity.Medium => (WpfColor.FromRgb(0xF9, 0x73, 0x16), WpfColor.FromRgb(0xFB, 0xBF, 0x24)),
        _ => (WpfColor.FromRgb(0x10, 0xB9, 0x81), WpfColor.FromRgb(0x2D, 0xD4, 0xBF))
    };

    public static bool IsLaunchAtStartupEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(StartupRunKeyPath, writable: false);
            return key?.GetValue(StartupValueName) is string s && !string.IsNullOrWhiteSpace(s);
        }
        catch
        {
            return false;
        }
    }

    public static bool SetLaunchAtStartup(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(StartupRunKeyPath, writable: true);
            if (key is null) return false;
            if (enabled)
            {
                var exePath = Environment.ProcessPath;
                if (string.IsNullOrWhiteSpace(exePath)) return false;
                key.SetValue(StartupValueName, $"\"{exePath}\"");
            }
            else
            {
                key.DeleteValue(StartupValueName, throwOnMissingValue: false);
            }
            return true;
        }
        catch
        {
            return false;
        }
    }

    public void SaveToStore()
    {
        _store.SetInt(YellowThresholdKey, _yellowThreshold);
        _store.SetInt(RedThresholdKey, _redThreshold);
        _store.SetBool(AutoCheckUpdatesKey, _autoCheckUpdates);
        _store.SetString(ThemeModeKey, _themeMode.ToString());
    }

    private void LoadFromStore()
    {
        var red = _store.GetInt(RedThresholdKey);
        var yellow = _store.GetInt(YellowThresholdKey);

        if (red is int r)
            _redThreshold = Math.Clamp(r, 2, 100);
        if (yellow is int y)
            _yellowThreshold = Math.Clamp(y, 1, _redThreshold - 1);
        if (_store.GetBool(AutoCheckUpdatesKey) is bool auto)
            _autoCheckUpdates = auto;
        if (_store.GetString(ThemeModeKey) is string tm && Enum.TryParse<AppThemeMode>(tm, ignoreCase: true, out var parsed))
            _themeMode = parsed;
    }

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
