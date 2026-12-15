using System.Text.Json;
using LlmUsageWin.Models;

namespace LlmUsageWin.Services;

/// <summary>
/// Unified result returned by both CLI API clients and WebView2 JS scraping scripts.
/// </summary>
public sealed class ScrapedUsageResult
{
    public bool Success { get; set; }
    public string? Error { get; set; }
    public string Debug { get; set; } = string.Empty;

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
    public double? OnDemandUsed { get; set; }
    public double? ExtraUsageUsed { get; set; }
    public double? ExtraUsageLimit { get; set; }

    public static ScrapedUsageResult FromJsonElement(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            return new ScrapedUsageResult
            {
                Success = false,
                Error = "Invalid response format"
            };
        }

        return new ScrapedUsageResult
        {
            Success = GetBool(root, "success"),
            Error = GetString(root, "error"),
            Debug = GetString(root, "debug") ?? string.Empty,
            Percentage = GetInt(root, "percentage"),
            ResetTime = GetString(root, "resetTime"),
            IsSessionDisabled = GetBool(root, "isSessionDisabled"),
            WeeklyPercentage = GetInt(root, "weeklyPercentage"),
            WeeklyResetTime = GetString(root, "weeklyResetTime"),
            GeminiSharedDescription = GetString(root, "geminiSharedDescription"),
            GeminiThirdPartyDescription = GetString(root, "geminiThirdPartyDescription"),
            GeminiExtraRows = root.TryGetProperty("geminiExtraRows", out var extraEl)
                ? GeminiExtraRow.ListFromJson(extraEl)
                : [],
            SonnetWeeklyPercentage = GetInt(root, "sonnetWeeklyPercentage"),
            SonnetWeeklyResetTime = GetString(root, "sonnetWeeklyResetTime"),
            SonnetWeeklyLabel = GetString(root, "sonnetWeeklyLabel"),
            DesignDailyPercentage = GetInt(root, "designDailyPercentage"),
            DesignDailyResetTime = GetString(root, "designDailyResetTime"),
            DesignDailyLabel = GetString(root, "designDailyLabel"),
            DesignWeeklyPercentage = GetInt(root, "designWeeklyPercentage"),
            DesignWeeklyResetTime = GetString(root, "designWeeklyResetTime"),
            DesignWeeklyLabel = GetString(root, "designWeeklyLabel"),
            Email = GetString(root, "email"),
            OrganizationName = GetString(root, "orgName"),
            PlanName = GetString(root, "planName"),
            AvailableResets = GetInt(root, "availableResets"),
            Resets = root.TryGetProperty("resets", out var resetsEl)
                ? UsageReset.ListFromJson(resetsEl)
                : [],
            CreditsUsed = GetDouble(root, "creditsUsed"),
            CreditsLimit = GetDouble(root, "creditsLimit"),
            OnDemandUsed = GetDouble(root, "onDemandUsed"),
            ExtraUsageUsed = GetDouble(root, "extraUsageUsed"),
            ExtraUsageLimit = GetDouble(root, "extraUsageLimit")
        };
    }

    private static bool GetBool(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out var el) && el.ValueKind == JsonValueKind.True;

    private static string? GetString(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out var el) && el.ValueKind == JsonValueKind.String ? el.GetString() : null;

    private static int? GetInt(JsonElement obj, string name)
    {
        if (!obj.TryGetProperty(name, out var el) || el.ValueKind != JsonValueKind.Number)
            return null;
        if (el.TryGetInt32(out var i)) return i;
        if (el.TryGetDouble(out var d) && double.IsFinite(d))
            return (int)Math.Round(d, MidpointRounding.AwayFromZero);
        return null;
    }

    private static double? GetDouble(JsonElement obj, string name)
    {
        if (!obj.TryGetProperty(name, out var el) || el.ValueKind != JsonValueKind.Number)
            return null;
        return el.TryGetDouble(out var d) && double.IsFinite(d) ? d : null;
    }
}
