using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using LlmUsageWin.Models;

namespace LlmUsageWin.Services;

/// <summary>
/// Reads Claude usage the same way Claude Code's /usage does: reads the OAuth login
/// from %USERPROFILE%\.claude\.credentials.json (or Windows Credential Manager fallback)
/// and calls Anthropic's usage endpoint. Never refreshes the token so Claude Code stays signed in.
/// </summary>
public static partial class ClaudeCodeUsageApi
{
    public static readonly Uri UsageUri = new("https://api.anthropic.com/api/oauth/usage?cedar_ember=1");
    public const string BetaHeader = "oauth-2025-04-20";
    public const string UserAgent = "claude-cli/2.1.333 (external, cli)";
    public const string CredentialTarget = "Claude Code-credentials";
    public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(20);
    public const string ExpiredLoginMessage = "Claude Code's login has expired. Open Claude Code to renew it.";

    private static readonly HashSet<string> HiddenScopedLimits = new(StringComparer.Ordinal) { "Fable" };
    private static readonly CultureInfo UsCulture = CultureInfo.GetCultureInfo("en-US");
    private static readonly HttpClient DefaultHttpClient = new() { Timeout = RequestTimeout };

    [GeneratedRegex(@"\.\d+")]
    private static partial Regex FractionalSecondsRegex();

    public sealed record Login(string AccessToken, DateTimeOffset? ExpiresAt, string? SubscriptionType);

    public static string CredentialsFilePath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude", ".credentials.json");

    public static Login? ReadLogin()
    {
        try
        {
            if (File.Exists(CredentialsFilePath))
            {
                var bytes = File.ReadAllBytes(CredentialsFilePath);
                var fromFile = ParseLogin(bytes);
                if (fromFile is not null) return fromFile;
            }
        }
        catch
        {
            // Fall through to Credential Manager.
        }

        var credBytes = WindowsCredentialStore.DecodeKeyringPayload(
            WindowsCredentialStore.ReadGenericCredentialBytes(CredentialTarget));
        return credBytes is not null ? ParseLogin(credBytes) : null;
    }

    public static Login? ParseLogin(byte[] data)
    {
        try
        {
            using var doc = JsonDocument.Parse(data);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;
            if (!root.TryGetProperty("claudeAiOauth", out var oauth) || oauth.ValueKind != JsonValueKind.Object)
                return null;
            if (!oauth.TryGetProperty("accessToken", out var tokenEl) || tokenEl.ValueKind != JsonValueKind.String)
                return null;
            var accessToken = tokenEl.GetString();
            if (string.IsNullOrEmpty(accessToken)) return null;

            DateTimeOffset? expiresAt = null;
            if (oauth.TryGetProperty("expiresAt", out var expEl) && expEl.ValueKind == JsonValueKind.Number && expEl.TryGetDouble(out var ms))
                expiresAt = DateTimeOffset.FromUnixTimeMilliseconds((long)ms);

            var sub = oauth.TryGetProperty("subscriptionType", out var subEl) && subEl.ValueKind == JsonValueKind.String
                ? subEl.GetString()
                : null;

            return new Login(accessToken, expiresAt, sub);
        }
        catch
        {
            return null;
        }
    }

    public static async Task<ScrapedUsageResult> FetchResultAsync(
        Login login,
        DateTimeOffset? now = null,
        HttpClient? httpClient = null,
        CancellationToken cancellationToken = default)
    {
        var current = now ?? DateTimeOffset.UtcNow;
        if (login.ExpiresAt is DateTimeOffset exp && exp <= current)
        {
            return BuildResult(
                new ScrapedUsageResult { Success = false, Error = ExpiredLoginMessage },
                new Dictionary<string, object?> { ["source"] = "claudeCodeLogin", ["loginExpired"] = true });
        }

        var client = httpClient ?? DefaultHttpClient;
        using var request = new HttpRequestMessage(HttpMethod.Get, UsageUri);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        request.Headers.TryAddWithoutValidation("anthropic-beta", BetaHeader);
        request.Headers.TryAddWithoutValidation("User-Agent", UserAgent);

        try
        {
            using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
            var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
            return UsageResult(bytes, (int)response.StatusCode, CapitalizeFirst(login.SubscriptionType));
        }
        catch (Exception ex)
        {
            return BuildResult(
                new ScrapedUsageResult { Success = false, Error = $"Could not reach Anthropic: {ex.Message}" },
                new Dictionary<string, object?> { ["source"] = "claudeCodeLogin" });
        }
    }

    public static ScrapedUsageResult UsageResult(
        byte[] data,
        int httpStatus,
        string? planName,
        TimeZoneInfo? timeZone = null)
    {
        var tz = timeZone ?? TimeZoneInfo.Local;
        var bodyPreview = Encoding.UTF8.GetString(data, 0, Math.Min(data.Length, 4000));
        var debug = new Dictionary<string, object?>
        {
            ["source"] = "claudeCodeLogin",
            ["httpStatus"] = httpStatus,
            ["body"] = bodyPreview
        };

        if (httpStatus == 401)
            return BuildResult(new ScrapedUsageResult { Success = false, Error = ExpiredLoginMessage }, debug);

        JsonDocument doc;
        try
        {
            if (httpStatus != 200)
            {
                return BuildResult(
                    new ScrapedUsageResult { Success = false, Error = $"Claude usage request failed (HTTP {httpStatus}). Will retry automatically." },
                    debug);
            }
            doc = JsonDocument.Parse(data);
        }
        catch
        {
            return BuildResult(
                new ScrapedUsageResult { Success = false, Error = $"Claude usage request failed (HTTP {httpStatus}). Will retry automatically." },
                debug);
        }

        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return BuildResult(
                    new ScrapedUsageResult { Success = false, Error = $"Claude usage request failed (HTTP {httpStatus}). Will retry automatically." },
                    debug);
            }

            var limits = root.TryGetProperty("limits", out var limitsEl) && limitsEl.ValueKind == JsonValueKind.Array
                ? limitsEl.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.Object).ToList()
                : [];

            JsonElement? session = FindFirstByKind(limits, "session");
            JsonElement? weekly = FindFirstByKind(limits, "weekly_all");
            var scoped = limits.Where(l =>
                GetString(l, "kind") == "weekly_scoped" &&
                !HiddenScopedLimits.Contains(ScopeName(l) ?? string.Empty)).ToList();

            JsonElement? firstScoped = scoped.Count > 0 ? scoped[0] : null;
            JsonElement? secondScoped = scoped.Count > 1 ? scoped[1] : null;
            var hasUsage = session is not null || weekly is not null;

            var res = new ScrapedUsageResult
            {
                Success = hasUsage,
                Error = hasUsage ? null : "No Claude usage limits in the response. See body in debug.",
                Percentage = GetPercent(session),
                ResetTime = GetReset(session, tz),
                WeeklyPercentage = GetPercent(weekly),
                WeeklyResetTime = GetReset(weekly, tz),
                SonnetWeeklyPercentage = GetPercent(firstScoped),
                SonnetWeeklyResetTime = GetReset(firstScoped, tz),
                SonnetWeeklyLabel = ScopeName(firstScoped) is string s1 ? $"Weekly ({s1})" : null,
                DesignWeeklyPercentage = GetPercent(secondScoped),
                DesignWeeklyResetTime = GetReset(secondScoped, tz),
                DesignWeeklyLabel = ScopeName(secondScoped) is string s2 ? $"Weekly ({s2})" : null,
                PlanName = planName
            };

            if (root.TryGetProperty("cedar_ember", out var cedarEl))
                ApplyResetFields(res, cedarEl, tz);

            if (root.TryGetProperty("extra_usage", out var extraEl))
                ApplyExtraUsageFields(res, extraEl);

            return BuildResult(res, debug);
        }
    }

    private static void ApplyResetFields(ScrapedUsageResult res, JsonElement block, TimeZoneInfo tz)
    {
        if (block.ValueKind != JsonValueKind.Object) return;
        if (!block.TryGetProperty("eligible", out var eligEl) || eligEl.ValueKind != JsonValueKind.True) return;

        var resets = new List<UsageReset>();
        if (block.TryGetProperty("grants", out var grantsEl) && grantsEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var grant in grantsEl.EnumerateArray())
            {
                if (grant.ValueKind != JsonValueKind.Object) continue;
                var rawLabel = GetString(grant, "label");
                var label = string.IsNullOrEmpty(rawLabel) ? null : rawLabel;
                var endsAt = GetString(grant, "ends_at");
                var expires = endsAt is not null ? ExpiryText(endsAt, tz) : null;
                var count = grant.TryGetProperty("resets_left", out var cEl) && cEl.ValueKind == JsonValueKind.Number && cEl.TryGetInt32(out var c) ? c : 0;
                for (int i = 0; i < count; i++)
                    resets.Add(new UsageReset(label, expires));
            }
        }

        res.AvailableResets = resets.Count;
        res.Resets = resets;
    }

    private static void ApplyExtraUsageFields(ScrapedUsageResult res, JsonElement block)
    {
        if (block.ValueKind != JsonValueKind.Object) return;
        if (!block.TryGetProperty("used_credits", out var usedEl) || usedEl.ValueKind != JsonValueKind.Number || !usedEl.TryGetDouble(out var used))
            return;
        if (!block.TryGetProperty("monthly_limit", out var limEl) || limEl.ValueKind != JsonValueKind.Number || !limEl.TryGetDouble(out var limit) || limit <= 0)
            return;

        res.ExtraUsageUsed = used / 100.0;
        res.ExtraUsageLimit = limit / 100.0;
    }

    public static string? ResetText(string isoDate, TimeZoneInfo? timeZone = null)
    {
        var formatted = FormatIsoDate(isoDate, "MMM d, yyyy h:mm tt", timeZone ?? TimeZoneInfo.Local, includeZoneAbbrev: false);
        return formatted is not null ? $"Resets {formatted}" : null;
    }

    public static string? ExpiryText(string isoDate, TimeZoneInfo? timeZone = null)
    {
        return FormatIsoDate(isoDate, "MMM d 'at' h:mm tt", timeZone ?? TimeZoneInfo.Local, includeZoneAbbrev: true);
    }

    private static string? FormatIsoDate(string isoDate, string format, TimeZoneInfo timeZone, bool includeZoneAbbrev)
    {
        var withoutFraction = FractionalSecondsRegex().Replace(isoDate, string.Empty);
        if (!DateTimeOffset.TryParse(withoutFraction, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dto))
            return null;

        var unixSeconds = dto.ToUnixTimeSeconds();
        var roundedSeconds = (long)Math.Round(unixSeconds / 60.0, MidpointRounding.AwayFromZero) * 60;
        var roundedUtc = DateTimeOffset.FromUnixTimeSeconds(roundedSeconds);
        var local = TimeZoneInfo.ConvertTime(roundedUtc, timeZone);

        var formatted = local.ToString(format, UsCulture);
        if (!includeZoneAbbrev) return formatted;

        var abbrev = FormatTimeZoneAbbreviation(timeZone, local);
        return string.IsNullOrEmpty(abbrev) ? formatted : $"{formatted} {abbrev}";
    }

    public static string FormatTimeZoneAbbreviation(TimeZoneInfo tz, DateTimeOffset instant)
    {
        var isDst = tz.IsDaylightSavingTime(instant);
        var name = isDst ? tz.DaylightName : tz.StandardName;
        if (string.Equals(name, "UTC", StringComparison.OrdinalIgnoreCase)
            || string.Equals(name, "Coordinated Universal Time", StringComparison.OrdinalIgnoreCase))
        {
            return "UTC";
        }

        // Convert standard Windows/IANA names like "Eastern Standard Time" -> "EST", "Eastern Daylight Time" -> "EDT"
        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length >= 2)
        {
            var sb = new StringBuilder(words.Length);
            foreach (var word in words)
                sb.Append(char.ToUpperInvariant(word[0]));
            return sb.ToString();
        }
        return name;
    }

    private static JsonElement? FindFirstByKind(List<JsonElement> limits, string kind)
    {
        foreach (var l in limits)
        {
            if (GetString(l, "kind") == kind) return l;
        }
        return null;
    }

    private static int? GetPercent(JsonElement? limit)
    {
        if (limit is null) return null;
        if (limit.Value.TryGetProperty("percent", out var el) && el.ValueKind == JsonValueKind.Number && el.TryGetDouble(out var d))
            return (int)Math.Round(d, MidpointRounding.AwayFromZero);
        return null;
    }

    private static string? GetReset(JsonElement? limit, TimeZoneInfo tz)
    {
        if (limit is null) return null;
        var resetsAt = GetString(limit.Value, "resets_at");
        return resetsAt is not null ? ResetText(resetsAt, tz) : null;
    }

    private static string? ScopeName(JsonElement? limit)
    {
        if (limit is null) return null;
        if (!limit.Value.TryGetProperty("scope", out var scope) || scope.ValueKind != JsonValueKind.Object)
            return null;
        if (scope.TryGetProperty("model", out var model) && model.ValueKind == JsonValueKind.Object)
        {
            var modelName = GetString(model, "display_name");
            if (modelName is not null) return modelName;
        }
        if (scope.TryGetProperty("surface", out var surface))
        {
            if (surface.ValueKind == JsonValueKind.Object)
            {
                var surfName = GetString(surface, "display_name");
                if (surfName is not null) return surfName;
            }
            else if (surface.ValueKind == JsonValueKind.String)
            {
                return surface.GetString();
            }
        }
        return null;
    }

    private static string? GetString(JsonElement obj, string prop) =>
        obj.TryGetProperty(prop, out var el) && el.ValueKind == JsonValueKind.String ? el.GetString() : null;

    private static string? CapitalizeFirst(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        return char.ToUpperInvariant(value[0]) + value[1..];
    }

    private static ScrapedUsageResult BuildResult(ScrapedUsageResult res, Dictionary<string, object?> debug)
    {
        var sorted = new SortedDictionary<string, object?>(debug, StringComparer.Ordinal);
        res.Debug = JsonSerializer.Serialize(sorted, new JsonSerializerOptions { WriteIndented = true });
        return res;
    }
}
