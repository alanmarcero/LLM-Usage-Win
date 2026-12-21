using System.ComponentModel;
using System.Runtime.CompilerServices;
using LlmUsageWin.Models;

namespace LlmUsageWin.Services;

/// <summary>
/// Owns one UsageService per provider and re-emits state changes so the tray icon,
/// tooltip, and popover stay synchronized across all providers.
/// </summary>
public sealed class UsageProviders : INotifyPropertyChanged, IDisposable
{
    public const string SelectionKey = "menuBarProviderID";
    public const string HiddenKey = "hiddenProviderIDs";
    public const string ClaudeMetricKey = "claudeMenuBarMetricID";
    public const string CodexMetricKey = "codexMenuBarMetricID";
    public const string CursorMetricKey = "cursorMenuBarMetricID";
    public const string GeminiMetricKey = "geminiMenuBarMetricID";

    public static IReadOnlyList<(string Id, string Label)> SessionWeeklyMetricOptions { get; } =
    [
        ("session", "Session"),
        ("weekly", "Weekly")
    ];

    public static IReadOnlyList<(string Id, string Label)> CursorMetricOptions { get; } =
    [
        ("other", "Other Models"),
        ("cursor", "Cursor Models"),
        ("ondemand", "On-demand")
    ];

    public static IReadOnlyList<(string Id, string Label)> GeminiMetricOptions { get; } =
    [
        ("session", "Session"),
        ("weekly", "Weekly"),
        ("claudeGPTSession", "Session (Opus / Sonnet)"),
        ("claudeGPTWeekly", "Weekly (Opus / Sonnet)")
    ];

    public static IReadOnlyList<(string Id, string Label)> GeminiMetricOptionsFor(UsageData data)
    {
        var list = new List<(string, string)>
        {
            ("session", "Session"),
            ("weekly", "Weekly")
        };
        foreach (var row in data.GeminiExtraRows)
            list.Add(($"extra:{row.Id}", row.Label));
        list.Add(("claudeGPTSession", "Session (Opus / Sonnet)"));
        list.Add(("claudeGPTWeekly", "Weekly (Opus / Sonnet)"));
        return list;
    }

    public static IReadOnlyList<(string Id, string Label)> MetricOptionsFor(string providerId, UsageData? data = null) =>
        providerId switch
        {
            "cursor" => CursorMetricOptions,
            "gemini" => GeminiMetricOptionsFor(data ?? new UsageData()),
            _ => SessionWeeklyMetricOptions
        };

    private readonly ISettingsStore _store;
    private readonly HashSet<string> _hiddenProviderIds;
    private string _selectedProviderId;
    private string _claudeMetricId;
    private string _codexMetricId;
    private string _cursorMetricId;
    private string _geminiMetricId;

    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action? StateChanged;

    public IReadOnlyList<UsageService> Services { get; }

    public UsageProviders(
        IEnumerable<UsageProvider>? providers = null,
        ISettingsStore? store = null,
        bool enableAutoRefresh = true,
        bool enableWebView = true)
    {
        _store = store ?? JsonFileSettingsStore.Default;
        var providerList = (providers ?? UsageProvider.All).ToList();
        Services = providerList
            .Select(p => new UsageService(p, _store, enableAutoRefresh, enableWebView))
            .ToList();

        var validIds = new HashSet<string>(providerList.Select(p => p.Id), StringComparer.Ordinal);
        var saved = _store.GetString(SelectionKey);
        var validSaved = providerList.FirstOrDefault(p => p.Id == saved)?.Id;
        var rewriteSelection = saved == "grokbot" && providerList.Any(p => p.Id == UsageProvider.Cursor.Id);
        var initialSelection = rewriteSelection
            ? UsageProvider.Cursor.Id
            : (validSaved ?? providerList.FirstOrDefault()?.Id ?? string.Empty);

        var savedHidden = _store.GetStringArray(HiddenKey) ?? [];
        var hadGrokBotHidden = savedHidden.Contains("grokbot", StringComparer.Ordinal);
        var hidden = new HashSet<string>(savedHidden.Where(validIds.Contains), StringComparer.Ordinal);
        hidden.Remove("grokbot");
        if (providerList.Count > 0 && hidden.Count >= providerList.Count)
            hidden.Remove(providerList[0].Id);

        var savedClaudeMetric = _store.GetString(ClaudeMetricKey);
        var initialClaudeMetric = SessionWeeklyMetricOptions.Any(o => o.Id == savedClaudeMetric)
            ? savedClaudeMetric!
            : "session";

        var savedCodexMetric = _store.GetString(CodexMetricKey);
        var initialCodexMetric = SessionWeeklyMetricOptions.Any(o => o.Id == savedCodexMetric)
            ? savedCodexMetric!
            : "session";

        var savedMetric = _store.GetString(CursorMetricKey);
        var migratedMetric = savedMetric is "included" or "grokbot" ? "other" : savedMetric;
        var initialCursorMetric = CursorMetricOptions.Any(o => o.Id == migratedMetric)
            ? migratedMetric!
            : "other";

        var savedGeminiMetric = _store.GetString(GeminiMetricKey);
        var migratedGeminiMetric = savedGeminiMetric switch
        {
            "flash" or "carbon" or "argon" => "session",
            "flashHydrogenNeon" or "hydrogen" or "neon" => "weekly",
            "opus" => "claudeGPTSession",
            _ => savedGeminiMetric
        };
        var initialGeminiMetric = GeminiMetricOptions.Any(o => o.Id == migratedGeminiMetric)
            ? migratedGeminiMetric!
            : "session";

        _selectedProviderId = initialSelection;
        _hiddenProviderIds = hidden;
        _claudeMetricId = initialClaudeMetric;
        _codexMetricId = initialCodexMetric;
        _cursorMetricId = initialCursorMetric;
        _geminiMetricId = initialGeminiMetric;

        if (rewriteSelection)
            _store.SetString(SelectionKey, initialSelection);
        if (hadGrokBotHidden)
            PersistHidden();
        if (migratedMetric != savedMetric)
            _store.SetString(CursorMetricKey, initialCursorMetric);

        foreach (var svc in Services)
            svc.IsRefreshPaused = _hiddenProviderIds.Contains(svc.Provider.Id);

        if (_hiddenProviderIds.Contains(_selectedProviderId))
        {
            var firstVisible = Services.FirstOrDefault(s => !_hiddenProviderIds.Contains(s.Provider.Id));
            if (firstVisible is not null)
            {
                _selectedProviderId = firstVisible.Provider.Id;
                _store.SetString(SelectionKey, _selectedProviderId);
            }
        }

        foreach (var svc in Services)
            svc.StateChanged += () => NotifyChanged();
    }

    public string SelectedTrayProviderId
    {
        get => _selectedProviderId;
        set
        {
            if (_selectedProviderId == value) return;
            _selectedProviderId = value;
            _store.SetString(SelectionKey, value);
            NotifyChanged();
        }
    }

    public IReadOnlySet<string> HiddenProviderIds => _hiddenProviderIds;
    public string ClaudeTrayMetricId => _claudeMetricId;
    public string CodexTrayMetricId => _codexMetricId;
    public string CursorTrayMetricId => _cursorMetricId;
    public string GeminiTrayMetricId => _geminiMetricId;

    public string TrayMetricIdFor(string providerId) => providerId switch
    {
        "claude" => _claudeMetricId,
        "codex" => _codexMetricId,
        "cursor" => _cursorMetricId,
        "gemini" => _geminiMetricId,
        _ => "session"
    };

    public IReadOnlyList<UsageService> VisibleServices =>
        Services.Where(s => !_hiddenProviderIds.Contains(s.Provider.Id)).ToList();

    public UsageService? SelectedService =>
        VisibleServices.FirstOrDefault(s => s.Provider.Id == _selectedProviderId)
        ?? VisibleServices.FirstOrDefault()
        ?? Services.FirstOrDefault();

    public bool IsVisible(string providerId) => !_hiddenProviderIds.Contains(providerId);

    public void SetProviderVisible(bool visible, string providerId)
    {
        var service = Services.FirstOrDefault(s => s.Provider.Id == providerId);
        if (service is null) return;

        if (visible)
        {
            if (!_hiddenProviderIds.Remove(providerId)) return;
            PersistHidden();
            service.IsRefreshPaused = false;
            service.TriggerRefresh();
            NotifyChanged();
            return;
        }

        if (_hiddenProviderIds.Contains(providerId) || VisibleServices.Count <= 1) return;
        _hiddenProviderIds.Add(providerId);
        PersistHidden();
        service.IsRefreshPaused = true;

        if (_selectedProviderId == providerId)
        {
            _selectedProviderId = VisibleServices.FirstOrDefault()?.Provider.Id ?? providerId;
            _store.SetString(SelectionKey, _selectedProviderId);
        }
        NotifyChanged();
    }

    public void SetTrayMetric(string providerId, string metricId)
    {
        var data = Services.FirstOrDefault(s => s.Provider.Id == providerId)?.UsageData ?? new UsageData();
        if (!MetricOptionsFor(providerId, data).Any(o => o.Id == metricId)) return;

        switch (providerId)
        {
            case "claude":
                _claudeMetricId = metricId;
                _store.SetString(ClaudeMetricKey, metricId);
                break;
            case "codex":
                _codexMetricId = metricId;
                _store.SetString(CodexMetricKey, metricId);
                break;
            case "cursor":
                _cursorMetricId = metricId;
                _store.SetString(CursorMetricKey, metricId);
                break;
            case "gemini":
                _geminiMetricId = metricId;
                _store.SetString(GeminiMetricKey, metricId);
                break;
            default:
                return;
        }

        _selectedProviderId = providerId;
        _store.SetString(SelectionKey, _selectedProviderId);
        NotifyChanged();
    }

    public void SetCursorTrayMetric(string metricId) => SetTrayMetric(UsageProvider.Cursor.Id, metricId);

    public void SetGeminiTrayMetric(string metricId) => SetTrayMetric(UsageProvider.Gemini.Id, metricId);

    public string TrayDisplayFor(UsageService service) => service.Provider.Id switch
    {
        "claude" => SessionWeeklyDisplay(service.UsageData, _claudeMetricId),
        "codex" => SessionWeeklyDisplay(service.UsageData, _codexMetricId, fallbackToWeekly: true),
        "cursor" => CursorTrayDisplay(service.UsageData),
        "gemini" => GeminiTrayDisplay(service.UsageData, _geminiMetricId),
        _ => service.UsageData.DisplayPercentage
    };

    /// <summary>
    /// Numeric percentage corresponding to the current tray display, used to color the tray badge.
    /// Returns null for currency values (Cursor On-demand) or missing data ("--").
    /// </summary>
    public int? TrayNumericPercentageFor(UsageService service)
    {
        var display = TrayDisplayFor(service);
        if (display.EndsWith('%') && int.TryParse(display[..^1], out var pct))
            return pct;
        return null;
    }

    public static string GeminiTrayDisplay(UsageData data, string metricId)
    {
        switch (metricId)
        {
            case "session" or "flash":
                if (data.IsSessionDisabled || data.IsWeeklyLimitReached) return "100%";
                return data.Percentage is int s ? $"{s}%" : "--";

            case "weekly" or "flashHydrogenNeon":
                return data.WeeklyPercentage is int w ? $"{w}%" : "--";

            case "claudeGPTSession" or "opus":
                if (data.IsDesignSessionUnavailable && (data.DesignDailyLabel is not null || data.DesignDailyPercentage is not null))
                    return "100%";
                return data.DesignDailyPercentage is int d ? $"{d}%" : "--";

            case "claudeGPTWeekly":
                return data.GeminiClaudeGptWeeklyPercentage is int cw ? $"{cw}%" : "--";

            default:
                if (metricId.StartsWith("extra:", StringComparison.Ordinal))
                {
                    var rowId = metricId["extra:".Length..];
                    var row = data.GeminiExtraRows.FirstOrDefault(r => r.Id == rowId);
                    if (row is null)
                        return data.DailyPercentage is int dp ? $"{dp}%" : "--";
                    if (row.IsUnavailable) return "100%";
                    return row.Percentage is int rp ? $"{rp}%" : "--";
                }
                return data.Percentage is int p ? $"{p}%" : "--";
        }
    }

    private static string SessionWeeklyDisplay(UsageData data, string metricId, bool fallbackToWeekly = false)
    {
        if (metricId == "weekly")
            return data.WeeklyPercentage is int w ? $"{w}%" : "--";
        var pct = fallbackToWeekly ? (data.DailyPercentage ?? data.WeeklyPercentage) : data.DailyPercentage;
        return pct is int p ? $"{p}%" : "--";
    }

    private string CursorTrayDisplay(UsageData data) => _cursorMetricId switch
    {
        "other" => data.WeeklyPercentage is int w ? $"{w}%" : "--",
        "cursor" => data.SonnetWeeklyPercentage is int c ? $"{c}%" : "--",
        "ondemand" => data.OnDemandUsedDollars is double d ? OnDemandUsage.Format(d) : "--",
        _ => data.WeeklyPercentage is int f ? $"{f}%" : "--"
    };

    public void RefreshAll()
    {
        foreach (var s in Services)
            s.ResetCountdown();
        foreach (var s in VisibleServices)
            s.TriggerRefresh();
    }

    public async Task LogoutAllAsync()
    {
        foreach (var s in Services)
            await s.LogoutAsync();
    }

    public async Task ClearAllCachesAsync()
    {
        foreach (var s in Services)
            await s.ClearCacheAsync();
    }

    public bool IsAnyRefreshing => VisibleServices.Any(s => s.IsRefreshing);

    public int NextRefreshCountdown => VisibleServices.Select(s => s.Countdown).DefaultIfEmpty(0).Min();

    public string CombinedDebugInfo =>
        string.Join("\n\n", Services.Select(s => $"=== {s.Provider.DisplayName} ===\n{s.DebugInfo}"));

    /// <summary>
    /// Builds a hover tooltip summary across all visible providers, safely truncated to
    /// Windows NotifyIcon's 127-character limit so setting NotifyIcon.Text never throws.
    /// </summary>
    public string BuildTooltipText(int maxLength = 127)
    {
        var lines = VisibleServices.Select(s => UsageTooltip.Line(
            s.Provider.DisplayName,
            s.UsageData.DailyPercentage,
            s.UsageData.WeeklyPercentage,
            s.Provider.PrimaryLabel.ToLowerInvariant(),
            s.Provider.SecondaryLabel?.ToLowerInvariant() ?? "weekly"));

        var full = string.Join("\n", lines);
        if (full.Length <= maxLength) return full;
        return full[..(maxLength - 1)] + "…";
    }

    private void PersistHidden()
    {
        _store.SetStringArray(HiddenKey, _hiddenProviderIds.OrderBy(x => x, StringComparer.Ordinal));
    }

    private void NotifyChanged([CallerMemberName] string? name = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        StateChanged?.Invoke();
    }

    public void Dispose()
    {
        foreach (var s in Services)
            s.Dispose();
    }
}
