using System.Globalization;
using System.Text.Json;

namespace LlmUsageWin.Models;

public sealed record UsageReset(string? Title, string? Expires)
{
    public static List<UsageReset> ListFromJson(JsonElement? element)
    {
        if (element is null || element.Value.ValueKind != JsonValueKind.Array)
            return [];

        var list = new List<UsageReset>();
        foreach (var item in element.Value.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object) continue;
            var title = item.TryGetProperty("title", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() : null;
            var expires = item.TryGetProperty("expires", out var e) && e.ValueKind == JsonValueKind.String ? e.GetString() : null;
            list.Add(new UsageReset(title, expires));
        }
        return list;
    }
}

public sealed record GeminiExtraRow(
    string Id,
    string Label,
    string Window,
    int? Percentage,
    string? ResetTime,
    bool IsDisabled,
    bool LinkedWeeklyReached,
    string? HelpText
)
{
    public bool IsUnavailable => IsDisabled || LinkedWeeklyReached;

    public static List<GeminiExtraRow> ListFromJson(JsonElement? element)
    {
        if (element is null || element.Value.ValueKind != JsonValueKind.Array)
            return [];

        var list = new List<GeminiExtraRow>();
        foreach (var item in element.Value.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object) continue;
            var id = item.TryGetProperty("id", out var idEl) && idEl.ValueKind == JsonValueKind.String ? idEl.GetString() : null;
            var label = item.TryGetProperty("label", out var lEl) && lEl.ValueKind == JsonValueKind.String ? lEl.GetString() : null;
            var window = item.TryGetProperty("window", out var wEl) && wEl.ValueKind == JsonValueKind.String ? wEl.GetString() : null;
            if (id is null || label is null || window is null) continue;

            int? pct = null;
            if (item.TryGetProperty("percentage", out var pEl) && pEl.ValueKind == JsonValueKind.Number && pEl.TryGetInt32(out var pVal))
                pct = pVal;

            var resetTime = item.TryGetProperty("resetTime", out var rEl) && rEl.ValueKind == JsonValueKind.String ? rEl.GetString() : null;
            var isDisabled = item.TryGetProperty("isDisabled", out var dEl) && dEl.ValueKind == JsonValueKind.True;
            var linkedWeeklyReached = item.TryGetProperty("linkedWeeklyReached", out var lwEl) && lwEl.ValueKind == JsonValueKind.True;
            var helpText = item.TryGetProperty("helpText", out var hEl) && hEl.ValueKind == JsonValueKind.String ? hEl.GetString() : null;

            list.Add(new GeminiExtraRow(id, label, window, pct, resetTime, isDisabled, linkedWeeklyReached, helpText));
        }
        return list;
    }
}

public sealed class UsageData
{
    public int? Percentage { get; set; }
    public string? ResetTime { get; set; }
    public bool IsSessionDisabled { get; set; }

    public int? WeeklyPercentage { get; set; }
    public string? WeeklyResetTime { get; set; }
    public string? GeminiSharedDescription { get; set; }
    public string? GeminiThirdPartyDescription { get; set; }
    public List<GeminiExtraRow> GeminiExtraRows { get; set; } = [];

    public int? SonnetWeeklyPercentage { get; set; }
    public string? SonnetWeeklyResetTime { get; set; }
    public string? SonnetWeeklyLabel { get; set; }

    public int? DesignDailyPercentage { get; set; }
    public string? DesignDailyResetTime { get; set; }
    public string? DesignDailyLabel { get; set; }

    public int? DesignWeeklyPercentage { get; set; }
    public string? DesignWeeklyResetTime { get; set; }
    public string? DesignWeeklyLabel { get; set; }

    public string? Email { get; set; }
    public string? OrganizationName { get; set; }
    public string? PlanName { get; set; }
    public int? AvailableResets { get; set; }
    public List<UsageReset> Resets { get; set; } = [];
    public double? CreditsUsed { get; set; }
    public double? CreditsLimit { get; set; }
    public double? OnDemandUsedDollars { get; set; }
    public double? ExtraUsageUsedDollars { get; set; }
    public double? ExtraUsageLimitDollars { get; set; }
    public DateTimeOffset? LastUpdated { get; set; }
    public bool IsLoggedIn { get; set; }
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// Providers whose pools are independent (Cursor) set this false: a spent
    /// secondary limit must not make the primary one read as full.
    /// </summary>
    public bool WeeklyBlocksPrimary { get; set; } = true;

    public bool IsWeeklyLimitReached => (WeeklyPercentage ?? 0) >= 100;

    public bool IsDesignWeeklyLimitReached => (DesignWeeklyPercentage ?? 0) >= 100;

    public int? DailyPercentage => WeeklyBlocksPrimary && IsWeeklyLimitReached ? 100 : Percentage;

    public bool IsPrimarySessionUnavailable(UsageProvider provider)
    {
        if (provider.Id == UsageProvider.Cursor.Id || provider.SecondaryLabel is null)
            return false;
        return IsSessionDisabled || IsWeeklyLimitReached;
    }

    public static bool IsClaudeGptLabel(string? label)
    {
        if (string.IsNullOrEmpty(label)) return false;
        var lower = label.ToLowerInvariant();
        return lower.Contains("claude") || lower.Contains("gpt") || lower.Contains("3p") || lower.Contains("opus / sonnet");
    }

    public int? GeminiClaudeGptWeeklyPercentage
    {
        get
        {
            if (IsClaudeGptLabel(SonnetWeeklyLabel))
                return SonnetWeeklyPercentage;
            if (IsClaudeGptLabel(DesignWeeklyLabel))
                return DesignWeeklyPercentage;
            if (SonnetWeeklyLabel is not null || DesignWeeklyLabel is not null)
                return null;
            return DesignWeeklyPercentage ?? SonnetWeeklyPercentage;
        }
    }

    public string GeminiClaudeGptWeeklyLabel => "Weekly (Opus / Sonnet)";

    public int? GeminiExtraScopedWeeklyPercentage
    {
        get
        {
            if (SonnetWeeklyLabel is not null && !IsClaudeGptLabel(SonnetWeeklyLabel))
                return SonnetWeeklyPercentage;
            if (DesignWeeklyLabel is not null && !IsClaudeGptLabel(DesignWeeklyLabel))
                return DesignWeeklyPercentage;
            return null;
        }
    }

    public bool IsDesignSessionUnavailable
    {
        get
        {
            if (DesignDailyLabel is not null && DesignDailyPercentage is null)
                return true;
            if (IsClaudeGptLabel(DesignWeeklyLabel))
                return (DesignWeeklyPercentage ?? 0) >= 100;
            if (IsClaudeGptLabel(SonnetWeeklyLabel))
                return (SonnetWeeklyPercentage ?? 0) >= 100;
            return IsDesignWeeklyLimitReached;
        }
    }

    public string DisplayPercentage => DailyPercentage is int pct ? $"{pct}%" : "--";

    public bool HasDailyLimit => Percentage is not null || ResetTime is not null || IsSessionDisabled;
}

public sealed record UsageSnapshot
{
    public int? Percentage { get; init; }
    public string? ResetTime { get; init; }
    public int? WeeklyPercentage { get; init; }
    public string? WeeklyResetTime { get; init; }
    public int? SonnetWeeklyPercentage { get; init; }
    public string? SonnetWeeklyResetTime { get; init; }
    public int? DesignDailyPercentage { get; init; }
    public string? DesignDailyResetTime { get; init; }
    public int? DesignWeeklyPercentage { get; init; }
    public string? DesignWeeklyResetTime { get; init; }
    public string? SonnetWeeklyLabel { get; init; }
    public string? DesignDailyLabel { get; init; }
    public string? DesignWeeklyLabel { get; init; }
    public double? CreditsUsed { get; init; }
    public double? CreditsLimit { get; init; }
    public double? OnDemandUsedDollars { get; init; }
    public DateTimeOffset? LastUpdated { get; init; }
    public bool? IsSessionDisabled { get; init; }
    public string? GeminiSharedDescription { get; init; }
    public string? GeminiThirdPartyDescription { get; init; }
    public List<GeminiExtraRow>? GeminiExtraRows { get; init; }
    public double? ExtraUsageUsedDollars { get; init; }
    public double? ExtraUsageLimitDollars { get; init; }
}

public static class UsageCache
{
    public static string KeyFor(string providerId) => $"lastUsageSnapshot.{providerId}";

    public static void Save(UsageSnapshot snapshot, string providerId, ISettingsStore? store = null)
    {
        (store ?? JsonFileSettingsStore.Default).SetJson(KeyFor(providerId), snapshot);
    }

    public static UsageSnapshot? Load(string providerId, ISettingsStore? store = null)
    {
        return (store ?? JsonFileSettingsStore.Default).GetJson<UsageSnapshot>(KeyFor(providerId));
    }

    public static void Clear(string providerId, ISettingsStore? store = null)
    {
        (store ?? JsonFileSettingsStore.Default).Remove(KeyFor(providerId));
    }
}

public static class UsageTooltip
{
    public static string Line(
        string provider,
        int? daily,
        int? weekly,
        string primaryWord = "daily",
        string secondaryWord = "weekly")
    {
        var parts = new List<string>(2);
        if (daily is int d) parts.Add($"{d}% {primaryWord}");
        if (weekly is int w) parts.Add($"{w}% {secondaryWord}");
        return parts.Count == 0 ? $"{provider}: no data yet" : $"{provider}: {string.Join(", ", parts)}";
    }
}

public static class CreditUsage
{
    public const double DollarsPerCredit = 0.04;
    private static readonly CultureInfo UsCulture = CultureInfo.GetCultureInfo("en-US");

    public static int? Percentage(double used, double limit) =>
        limit > 0 ? (int)Math.Round(used / limit * 100.0, MidpointRounding.AwayFromZero) : null;

    public static string Summary(double used, double limit) =>
        $"{WholeNumber(used)} of {WholeNumber(limit)} monthly credits used";

    public static string EstimatedSpend(double used)
    {
        var spend = (used * DollarsPerCredit).ToString("C2", UsCulture);
        var rate = DollarsPerCredit.ToString("C2", UsCulture);
        return $"≈ {spend} spent at {rate} per credit";
    }

    private static string WholeNumber(double value) =>
        ((int)Math.Round(value, MidpointRounding.AwayFromZero)).ToString("N0", UsCulture);
}

public static class OnDemandUsage
{
    private static readonly CultureInfo UsCulture = CultureInfo.GetCultureInfo("en-US");

    public static string Format(double dollars) => dollars.ToString("C2", UsCulture);
}

public static class RelativeTime
{
    public static string Format(DateTimeOffset date, DateTimeOffset? now = null)
    {
        var current = now ?? DateTimeOffset.UtcNow;
        var seconds = (int)(current - date).TotalSeconds;
        if (seconds < 5) return "just now";
        if (seconds < 60) return $"{seconds}s ago";
        var minutes = seconds / 60;
        if (minutes < 60) return $"{minutes}m ago";
        var hours = minutes / 60;
        if (hours < 24) return $"{hours}h ago";
        return $"{hours / 24}d ago";
    }

    public static bool IsStale(DateTimeOffset date, DateTimeOffset? now = null, double thresholdSeconds = 240)
    {
        var current = now ?? DateTimeOffset.UtcNow;
        return (current - date).TotalSeconds > thresholdSeconds;
    }
}
