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

public sealed class AppConfig : INotifyPropertyChanged
{
    public const string YellowThresholdKey = "yellowThreshold";
    public const string RedThresholdKey = "redThreshold";
    public const string AutoCheckUpdatesKey = "autoCheckUpdates";
    private const string StartupRunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string StartupValueName = "LLM-Usage-Win";

    public static AppConfig Shared { get; } = new(JsonFileSettingsStore.Default);

    private readonly ISettingsStore _store;
    private int _yellowThreshold = 55;
    private int _redThreshold = 85;
    private bool _autoCheckUpdates = true;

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

    public UsageSeverity SeverityForPercentage(int? percentage)
    {
        if (percentage is null) return UsageSeverity.None;
        if (percentage.Value >= RedThreshold) return UsageSeverity.High;
        if (percentage.Value >= YellowThreshold) return UsageSeverity.Medium;
        return UsageSeverity.Low;
    }

    public WpfColor ColorForPercentage(int? percentage) => SeverityForPercentage(percentage) switch
    {
        UsageSeverity.High => WpfColor.FromRgb(0xEF, 0x44, 0x44),   // Red
        UsageSeverity.Medium => WpfColor.FromRgb(0xF9, 0x73, 0x16), // Orange
        UsageSeverity.Low => WpfColor.FromRgb(0x22, 0xC5, 0x5E),    // Green
        _ => WpfColor.FromRgb(0x94, 0xA3, 0xB8)                     // Muted gray
    };

    public (WpfColor Start, WpfColor End) GradientColorsFor(int percentage) => SeverityForPercentage(percentage) switch
    {
        UsageSeverity.High => (WpfColor.FromRgb(0xEF, 0x44, 0x44), WpfColor.FromRgb(0xF9, 0x73, 0x16)),
        UsageSeverity.Medium => (WpfColor.FromRgb(0xF9, 0x73, 0x16), WpfColor.FromRgb(0xFA, 0xCC, 0x15)),
        _ => (WpfColor.FromRgb(0x22, 0xC5, 0x5E), WpfColor.FromRgb(0x2D, 0xD4, 0xBF))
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
    }

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
