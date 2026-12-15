using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace LlmUsageWin.Services;

/// <summary>
/// Reads Cursor usage from https://cursor.com/api/usage-summary using the Cursor CLI/desktop
/// access token from Windows Credential Manager or Cursor's state.vscdb, sent as the WorkOS session cookie.
/// </summary>
public static class CursorUsageApi
{
    public static readonly Uri UsageUri = new("https://cursor.com/api/usage-summary");
    public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(20);
    public const string ExpiredLoginMessage = "Cursor's login has expired. Open Cursor to sign in again.";

    private static readonly HttpClient DefaultHttpClient = new() { Timeout = RequestTimeout };

    public sealed record Login(string AccessToken, DateTimeOffset? ExpiresAt);

    public static string CursorStateDbPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Cursor", "User", "globalStorage", "state.vscdb");

    public static Login? ReadLogin()
    {
        // 1. Check Windows Credential Manager (go-keyring / keytar targets)
        string[] targets = ["cursor-access-token:cursor-user", "cursor-access-token"];
        foreach (var target in targets)
        {
            var bytes = WindowsCredentialStore.DecodeKeyringPayload(
                WindowsCredentialStore.ReadGenericCredentialBytes(target));
            if (bytes is not null)
            {
                var token = Encoding.UTF8.GetString(bytes).Trim();
                if (!string.IsNullOrEmpty(token) && JwtPayload(token) is not null)
                    return new Login(token, Expiry(token));
            }
        }

        // 2. Check Cursor Desktop's SQLite state.vscdb
        var dbToken = WindowsCredentialStore.ReadCursorStateDbValue(CursorStateDbPath, "cursorAuth/accessToken")?.Trim();
        if (!string.IsNullOrEmpty(dbToken) && JwtPayload(dbToken) is not null)
            return new Login(dbToken, Expiry(dbToken));

        return null;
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
                new Dictionary<string, object?> { ["source"] = "cursorLogin", ["loginExpired"] = true });
        }

        var cookie = SessionCookie(login.AccessToken);
        if (cookie is null)
        {
            return BuildResult(
                new ScrapedUsageResult { Success = false, Error = ExpiredLoginMessage },
                new Dictionary<string, object?> { ["source"] = "cursorLogin", ["sessionCookie"] = false });
        }

        var client = httpClient ?? DefaultHttpClient;
        using var request = new HttpRequestMessage(HttpMethod.Get, UsageUri);
        request.Headers.TryAddWithoutValidation("Cookie", cookie);
        request.Headers.TryAddWithoutValidation("Accept", "application/json");
        request.Headers.TryAddWithoutValidation("Origin", "https://cursor.com");

        try
        {
            using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
            var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
            return UsageResult(bytes, (int)response.StatusCode);
        }
        catch (Exception ex)
        {
            return BuildResult(
                new ScrapedUsageResult { Success = false, Error = $"Could not reach Cursor: {ex.Message}" },
                new Dictionary<string, object?> { ["source"] = "cursorLogin" });
        }
    }

    public static ScrapedUsageResult UsageResult(byte[] data, int httpStatus, TimeZoneInfo? timeZone = null)
    {
        var tz = timeZone ?? TimeZoneInfo.Local;
        var bodyPreview = Encoding.UTF8.GetString(data, 0, Math.Min(data.Length, 4000));
        var debug = new Dictionary<string, object?>
        {
            ["source"] = "cursorLogin",
            ["httpStatus"] = httpStatus,
            ["body"] = bodyPreview
        };

        if (httpStatus is 401 or 403)
            return BuildResult(new ScrapedUsageResult { Success = false, Error = ExpiredLoginMessage }, debug);

        JsonDocument doc;
        try
        {
            if (httpStatus != 200)
            {
                return BuildResult(
                    new ScrapedUsageResult { Success = false, Error = $"Cursor usage request failed (HTTP {httpStatus}). Will retry automatically." },
                    debug);
            }
            doc = JsonDocument.Parse(data);
        }
        catch
        {
            return BuildResult(
                new ScrapedUsageResult { Success = false, Error = $"Cursor usage request failed (HTTP {httpStatus}). Will retry automatically." },
                debug);
        }

        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return BuildResult(
                    new ScrapedUsageResult { Success = false, Error = $"Cursor usage request failed (HTTP {httpStatus}). Will retry automatically." },
                    debug);
            }

            JsonElement? individual = root.TryGetProperty("individualUsage", out var indEl) && indEl.ValueKind == JsonValueKind.Object ? indEl : null;
            JsonElement? plan = individual?.TryGetProperty("plan", out var planEl) == true && planEl.ValueKind == JsonValueKind.Object ? planEl : null;

            var billingCycleEnd = root.TryGetProperty("billingCycleEnd", out var bceEl) && bceEl.ValueKind == JsonValueKind.String
                ? bceEl.GetString()
                : null;
            var reset = billingCycleEnd is not null ? ClaudeCodeUsageApi.ResetText(billingCycleEnd, tz) : null;

            var percentage = RoundedPercent(plan, "totalPercentUsed");
            if (percentage is null)
            {
                var used = GetDouble(plan, "used");
                var limit = GetDouble(plan, "limit");
                if (used is double u && limit is double l && l > 0)
                    percentage = (int)Math.Round(u / l * 100.0, MidpointRounding.AwayFromZero);
            }

            var otherModels = RoundedPercent(plan, "apiPercentUsed");
            var cursorModels = RoundedPercent(plan, "autoPercentUsed");

            double? onDemand = null;
            if (individual?.TryGetProperty("onDemand", out var odEl) == true && odEl.ValueKind == JsonValueKind.Object)
            {
                var usedCents = GetDouble(odEl, "used");
                if (usedCents is double cents)
                    onDemand = cents / 100.0;
            }

            var membership = root.TryGetProperty("membershipType", out var mEl) && mEl.ValueKind == JsonValueKind.String
                ? mEl.GetString()
                : null;

            var hasUsage = percentage is not null || otherModels is not null || cursorModels is not null || onDemand is not null;

            return BuildResult(new ScrapedUsageResult
            {
                Success = hasUsage,
                Error = hasUsage ? null : "No Cursor usage in the response. See body in debug.",
                Percentage = percentage,
                ResetTime = reset,
                WeeklyPercentage = otherModels,
                WeeklyResetTime = reset,
                SonnetWeeklyPercentage = cursorModels,
                SonnetWeeklyResetTime = reset,
                SonnetWeeklyLabel = cursorModels is not null ? "Cursor Models" : null,
                PlanName = PlanDisplayName(membership),
                OnDemandUsed = onDemand
            }, debug);
        }
    }

    public static string? SessionCookie(string accessToken)
    {
        var payload = JwtPayload(accessToken);
        if (payload is null || !payload.TryGetValue("sub", out var subEl) || subEl.ValueKind != JsonValueKind.String)
            return null;

        var subject = subEl.GetString();
        if (string.IsNullOrEmpty(subject)) return null;

        var pipeIdx = subject.LastIndexOf('|');
        var userId = pipeIdx >= 0 ? subject[(pipeIdx + 1)..] : subject;
        if (string.IsNullOrEmpty(userId)) return null;

        var raw = $"{userId}::{accessToken}";
        var encoded = Uri.EscapeDataString(raw);
        return $"WorkosCursorSessionToken={encoded}";
    }

    public static string? PlanDisplayName(string? membershipType)
    {
        if (string.IsNullOrWhiteSpace(membershipType)) return null;
        var parts = membershipType.Split('_', StringSplitOptions.RemoveEmptyEntries);
        return string.Join(" ", parts.Select(p => char.ToUpperInvariant(p[0]) + p[1..]));
    }

    public static Dictionary<string, JsonElement>? JwtPayload(string token)
    {
        var parts = token.Split('.');
        if (parts.Length < 2) return null;

        var b64 = parts[1].Replace('-', '+').Replace('_', '/');
        var pad = (4 - b64.Length % 4) % 4;
        if (pad > 0) b64 += new string('=', pad);

        try
        {
            var bytes = Convert.FromBase64String(b64);
            return JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(bytes);
        }
        catch
        {
            return null;
        }
    }

    private static DateTimeOffset? Expiry(string token)
    {
        var payload = JwtPayload(token);
        if (payload is not null && payload.TryGetValue("exp", out var expEl) && expEl.ValueKind == JsonValueKind.Number && expEl.TryGetDouble(out var exp))
            return DateTimeOffset.FromUnixTimeSeconds((long)exp);
        return null;
    }

    private static int? RoundedPercent(JsonElement? obj, string prop)
    {
        var d = GetDouble(obj, prop);
        return d is double val && double.IsFinite(val) ? (int)Math.Round(val, MidpointRounding.AwayFromZero) : null;
    }

    private static double? GetDouble(JsonElement? obj, string prop)
    {
        if (obj is null) return null;
        if (obj.Value.TryGetProperty(prop, out var el) && el.ValueKind == JsonValueKind.Number && el.TryGetDouble(out var d) && double.IsFinite(d))
            return d;
        return null;
    }

    private static ScrapedUsageResult BuildResult(ScrapedUsageResult res, Dictionary<string, object?> debug)
    {
        var sorted = new SortedDictionary<string, object?>(debug, StringComparer.Ordinal);
        res.Debug = JsonSerializer.Serialize(sorted, new JsonSerializerOptions { WriteIndented = true });
        return res;
    }
}
