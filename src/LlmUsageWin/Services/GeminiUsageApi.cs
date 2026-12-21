using System.Diagnostics;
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
/// Reads Gemini / Antigravity usage the same way `agy -p /usage` does:
/// reads the freshest OAuth token from ~/.gemini/antigravity-cli/antigravity-oauth-token,
/// Windows Credential Manager (`gemini:antigravity`), or ~/.gemini/oauth_creds.json,
/// and posts to Cloud Code's loadCodeAssist, retrieveUserQuotaSummary, and fetchAvailableModels endpoints.
/// </summary>
public static partial class GeminiUsageApi
{
    public static readonly Uri QuotaUri = new("https://daily-cloudcode-pa.googleapis.com/v1internal:retrieveUserQuotaSummary");
    public static readonly Uri LoadCodeAssistUri = new("https://daily-cloudcode-pa.googleapis.com/v1internal:loadCodeAssist");
    public static readonly Uri AvailableModelsUri = new("https://daily-cloudcode-pa.googleapis.com/v1internal:fetchAvailableModels");
    public static readonly Uri FallbackQuotaUri = new("https://cloudcode-pa.googleapis.com/v1internal:retrieveUserQuotaSummary");
    public static readonly Uri FallbackLoadCodeAssistUri = new("https://cloudcode-pa.googleapis.com/v1internal:loadCodeAssist");
    public static readonly Uri FallbackAvailableModelsUri = new("https://cloudcode-pa.googleapis.com/v1internal:fetchAvailableModels");

    public static readonly TimeSpan ProactiveRefreshWindow = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(20);
    public const string ExpiredLoginMessage = "Gemini CLI's login has expired. Run agy in your terminal to renew it.";
    public const string UserAgent = "antigravity/cli/1.5.1 (aidev_client; os_type=windows; arch=amd64; cl=1014269460; auth_method=consumer)";

    private static readonly HttpClient DefaultHttpClient = new() { Timeout = RequestTimeout };

    /// <summary>
    /// Test hook for stubbing CLI login renewal.
    /// </summary>
    public static Func<Login, Login?>? OnRefreshLogin { get; set; }

    [GeneratedRegex(@"\.\d+")]
    private static partial Regex FractionalSecondsRegex();

    [GeneratedRegex(@"\s*\((Low|Medium|High|XHigh|Extra)\)\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex EffortSuffixRegex();

    [GeneratedRegex(@"^Gemini\s+\d+(\.\d+)?\s+")]
    private static partial Regex GeminiPrefixRegex();

    public enum LoginSource
    {
        AntigravityFile,
        OAuthCredsFile,
        CredentialManager,
        Unknown
    }

    public sealed record Login(
        string AccessToken,
        string? RefreshToken = null,
        DateTimeOffset? ExpiresAt = null,
        string? AuthMethod = null,
        string? Email = null,
        string? UserTier = null,
        LoginSource Source = LoginSource.Unknown)
    {
        public bool IsExpiredOrExpiringSoon(DateTimeOffset? now = null, TimeSpan? window = null)
        {
            if (ExpiresAt is null) return false;
            var current = now ?? DateTimeOffset.UtcNow;
            var w = window ?? ProactiveRefreshWindow;
            return (ExpiresAt.Value - current) <= w;
        }
    }

    public static string UserHomeDirectory =>
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    public static string AntigravityTokenPath =>
        Path.Combine(UserHomeDirectory, ".gemini", "antigravity-cli", "antigravity-oauth-token");

    public static string OAuthCredsPath =>
        Path.Combine(UserHomeDirectory, ".gemini", "oauth_creds.json");

    public static Login? ReadLogin()
    {
        var candidates = new[]
        {
            ReadLoginFromFile(AntigravityTokenPath, LoginSource.AntigravityFile),
            ReadLoginFromCredentialManager(),
            ReadLoginFromFile(OAuthCredsPath, LoginSource.OAuthCredsFile)
        }.Where(c => c is not null).Cast<Login>().ToList();

        if (candidates.Count == 0) return null;

        return candidates.OrderByDescending(c => !string.IsNullOrEmpty(c.RefreshToken))
            .ThenByDescending(c => c.ExpiresAt ?? DateTimeOffset.MinValue)
            .First();
    }

    public static Login? ReadLoginFromFile(string path, LoginSource source)
    {
        try
        {
            if (!File.Exists(path)) return null;
            return ParseLogin(File.ReadAllBytes(path), source);
        }
        catch
        {
            return null;
        }
    }

    public static Login? ReadLoginFromCredentialManager()
    {
        string[] targets = ["gemini:antigravity", "gemini"];
        foreach (var target in targets)
        {
            var raw = WindowsCredentialStore.ReadGenericCredentialBytes(target);
            if (raw is null) continue;
            var login = ParseLogin(raw, LoginSource.CredentialManager);
            if (login is not null) return login;
        }
        return null;
    }

    public static Login? ParseLogin(byte[] data, LoginSource source = LoginSource.Unknown)
    {
        var decoded = WindowsCredentialStore.DecodeKeyringPayload(data);
        if (decoded is null) return null;

        try
        {
            using var doc = JsonDocument.Parse(decoded);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;

            // Format 1: antigravity-oauth-token / go-keyring (`{ "token": { "access_token": ..., "expiry": ... } }`)
            if (root.TryGetProperty("token", out var tokenEl) && tokenEl.ValueKind == JsonValueKind.Object)
            {
                var accessToken = GetString(tokenEl, "access_token");
                if (string.IsNullOrEmpty(accessToken)) return null;
                var refreshToken = NonEmpty(GetString(tokenEl, "refresh_token"));
                var expiryStr = GetString(tokenEl, "expiry");
                var expiresAt = expiryStr is not null ? ParseIsoDate(expiryStr) : null;

                return new Login(
                    AccessToken: accessToken,
                    RefreshToken: refreshToken,
                    ExpiresAt: expiresAt,
                    AuthMethod: NonEmpty(GetString(root, "auth_method")),
                    Email: NonEmpty(GetString(root, "id_token_email")),
                    UserTier: NonEmpty(GetString(root, "user_tier")),
                    Source: source);
            }

            // Format 2: ~/.gemini/oauth_creds.json (`{ "access_token": ..., "expiry_date": 1763391512000 }`)
            var flatAccess = GetString(root, "access_token");
            if (string.IsNullOrEmpty(flatAccess)) return null;
            var flatRefresh = NonEmpty(GetString(root, "refresh_token"));

            DateTimeOffset? flatExpires = null;
            if (root.TryGetProperty("expiry_date", out var expNum) && expNum.ValueKind == JsonValueKind.Number && expNum.TryGetDouble(out var ms))
                flatExpires = DateTimeOffset.FromUnixTimeMilliseconds((long)ms);
            else if (GetString(root, "expiry") is string expStr)
                flatExpires = ParseIsoDate(expStr);

            return new Login(
                AccessToken: flatAccess,
                RefreshToken: flatRefresh,
                ExpiresAt: flatExpires,
                AuthMethod: NonEmpty(GetString(root, "auth_method")),
                Email: NonEmpty(GetString(root, "id_token_email")),
                UserTier: NonEmpty(GetString(root, "user_tier")),
                Source: source);
        }
        catch
        {
            return null;
        }
    }

    public static Task<Login?> RefreshLoginAsync(Login login)
    {
        if (OnRefreshLogin is not null)
            return Task.FromResult(OnRefreshLogin(login));

        if (string.IsNullOrEmpty(login.RefreshToken))
            return Task.FromResult<Login?>(null);

        return Task.Run(RefreshLoginViaCli);
    }

    public static Login? RefreshLoginViaCli()
    {
        var cliPath = FindCliExecutable();
        if (cliPath is null) return null;

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = cliPath,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            psi.ArgumentList.Add("-p");
            psi.ArgumentList.Add("/usage");

            using var proc = Process.Start(psi);
            if (proc is null) return null;

            if (!proc.WaitForExit(30_000))
            {
                try { proc.Kill(entireProcessTree: true); } catch { }
                return null;
            }
            if (proc.ExitCode != 0) return null;
            return ReadLogin();
        }
        catch
        {
            return null;
        }
    }

    public static bool IsTrustedCliPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return false;

        string fullPath;
        try { fullPath = Path.GetFullPath(path); }
        catch { return false; }

        if (!fullPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            return false;

        var tempDir = Path.GetFullPath(Path.GetTempPath());
        if (fullPath.StartsWith(tempDir, StringComparison.OrdinalIgnoreCase))
            return false;

        var allowedCandidates = GetCandidateCliPaths();
        if (!allowedCandidates.Any(c => string.Equals(Path.GetFullPath(c), fullPath, StringComparison.OrdinalIgnoreCase)))
            return false;

        return AuthenticodeVerifier.HasValidGoogleAuthenticodeSignature(fullPath);
    }

    public static string? FindCliExecutable()
    {
        foreach (var candidate in GetCandidateCliPaths())
        {
            if (IsTrustedCliPath(candidate))
                return candidate;
        }
        return null;
    }

    private static IReadOnlyList<string> GetCandidateCliPaths()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        return
        [
            Path.Combine(localAppData, "agy", "bin", "agy.exe"),
            Path.Combine(UserHomeDirectory, ".local", "bin", "agy.exe"),
            Path.Combine(programFiles, "agy", "agy.exe")
        ];
    }

    public static async Task<ScrapedUsageResult> FetchResultAsync(
        Login login,
        DateTimeOffset? now = null,
        HttpClient? httpClient = null,
        CancellationToken cancellationToken = default)
    {
        var current = now ?? DateTimeOffset.UtcNow;
        var client = httpClient ?? DefaultHttpClient;
        var currentLogin = login;

        if (currentLogin.IsExpiredOrExpiringSoon(current))
        {
            var renewed = await RenewLoginAsync(currentLogin, requireUnexpiredAt: current).ConfigureAwait(false);
            if (renewed is not null) currentLogin = renewed;
        }

        if (currentLogin.ExpiresAt is DateTimeOffset exp && exp <= current)
        {
            return BuildResult(
                new ScrapedUsageResult { Success = false, Error = ExpiredLoginMessage },
                new Dictionary<string, object?> { ["source"] = "geminiLogin", ["loginExpired"] = true });
        }

        var codeAssistBody = """{"metadata":{"ideType":"ANTIGRAVITY"}}""";
        (byte[] Data, int Status)? codeAssistResult = null;
        try
        {
            codeAssistResult = await PostWithFallbackAsync(
                LoadCodeAssistUri, FallbackLoadCodeAssistUri, codeAssistBody, currentLogin.AccessToken, client, cancellationToken)
                .ConfigureAwait(false);
        }
        catch { }

        if (codeAssistResult?.Status == 401)
        {
            var renewed = await RenewLoginAsync(currentLogin).ConfigureAwait(false);
            if (renewed is not null)
            {
                currentLogin = renewed;
                try
                {
                    codeAssistResult = await PostWithFallbackAsync(
                        LoadCodeAssistUri, FallbackLoadCodeAssistUri, codeAssistBody, currentLogin.AccessToken, client, cancellationToken)
                        .ConfigureAwait(false);
                }
                catch { }
            }
        }

        if (codeAssistResult?.Status == 401)
        {
            return UsageResult(
                codeAssistResult.Value.Data,
                modelsData: null,
                httpStatus: 401,
                email: currentLogin.Email,
                planName: FormatTierName(currentLogin.UserTier));
        }

        var codeAssistData = codeAssistResult?.Status == 200 ? codeAssistResult.Value.Data : null;
        var planName = (codeAssistData is not null ? ParsePlanName(codeAssistData, currentLogin.UserTier) : null)
            ?? FormatTierName(currentLogin.UserTier);
        var projectId = codeAssistData is not null ? ParseProjectId(codeAssistData) : null;
        var quotaBody = projectId is not null
            ? JsonSerializer.Serialize(new Dictionary<string, string> { ["project"] = projectId })
            : "{}";

        try
        {
            var (data, httpStatus) = await PostWithFallbackAsync(
                QuotaUri, FallbackQuotaUri, quotaBody, currentLogin.AccessToken, client, cancellationToken)
                .ConfigureAwait(false);

            if (httpStatus == 401)
            {
                var renewed = await RenewLoginAsync(currentLogin).ConfigureAwait(false);
                if (renewed is not null)
                {
                    currentLogin = renewed;
                    (data, httpStatus) = await PostWithFallbackAsync(
                        QuotaUri, FallbackQuotaUri, quotaBody, currentLogin.AccessToken, client, cancellationToken)
                        .ConfigureAwait(false);
                }
            }

            byte[]? modelsData = null;
            if (httpStatus == 200)
            {
                try
                {
                    var (mData, mStatus) = await PostWithFallbackAsync(
                        AvailableModelsUri, FallbackAvailableModelsUri, quotaBody, currentLogin.AccessToken, client, cancellationToken)
                        .ConfigureAwait(false);
                    if (mStatus == 200) modelsData = mData;
                }
                catch { }
            }

            return UsageResult(data, modelsData, httpStatus, currentLogin.Email, planName);
        }
        catch (Exception ex)
        {
            return BuildResult(
                new ScrapedUsageResult { Success = false, Error = $"Could not reach Google Cloud Code: {ex.Message}" },
                new Dictionary<string, object?> { ["source"] = "geminiLogin" });
        }
    }

    public static ScrapedUsageResult UsageResult(
        byte[] data,
        byte[]? modelsData = null,
        int httpStatus = 200,
        string? email = null,
        string? planName = null,
        TimeZoneInfo? timeZone = null)
    {
        var tz = timeZone ?? TimeZoneInfo.Local;
        var bodyPreview = Encoding.UTF8.GetString(data, 0, Math.Min(data.Length, 4000));
        var debug = new Dictionary<string, object?>
        {
            ["source"] = "geminiLogin",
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
                    new ScrapedUsageResult { Success = false, Error = $"Gemini usage request failed (HTTP {httpStatus}). Will retry automatically." },
                    debug);
            }
            doc = JsonDocument.Parse(data);
        }
        catch
        {
            return BuildResult(
                new ScrapedUsageResult { Success = false, Error = $"Gemini usage request failed (HTTP {httpStatus}). Will retry automatically." },
                debug);
        }

        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return BuildResult(
                    new ScrapedUsageResult { Success = false, Error = $"Gemini usage request failed (HTTP {httpStatus}). Will retry automatically." },
                    debug);
            }

            var groups = root.TryGetProperty("groups", out var gEl) && gEl.ValueKind == JsonValueKind.Array
                ? gEl.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.Object).ToList()
                : [];
            var allBuckets = groups.SelectMany(GetBuckets).ToList();

            JsonElement? geminiGroup = groups.Cast<JsonElement?>().FirstOrDefault(g => GetString(g!.Value, "displayName") == "Gemini Models");
            var geminiBuckets = geminiGroup is not null ? GetBuckets(geminiGroup.Value) : [];

            JsonElement? session = allBuckets.Cast<JsonElement?>().FirstOrDefault(b => GetString(b!.Value, "bucketId") == "gemini-5h")
                ?? geminiBuckets.Cast<JsonElement?>().FirstOrDefault(b => GetString(b!.Value, "window") == "5h");
            JsonElement? weekly = allBuckets.Cast<JsonElement?>().FirstOrDefault(b => GetString(b!.Value, "bucketId") == "gemini-weekly")
                ?? geminiBuckets.Cast<JsonElement?>().FirstOrDefault(b => GetString(b!.Value, "window") == "weekly");

            var scoped = ScopedWeeklyBuckets(groups);
            var firstScoped = scoped.Count > 0 ? scoped[0] : ((string Label, JsonElement Bucket)?)null;
            var secondScoped = scoped.Count > 1 ? scoped[1] : ((string Label, JsonElement Bucket)?)null;

            JsonElement? thirdPartyGroup = groups.Cast<JsonElement?>().FirstOrDefault(g => UsageData.IsClaudeGptLabel(GetString(g!.Value, "displayName")));
            var thirdPartyBuckets = thirdPartyGroup is not null ? GetBuckets(thirdPartyGroup.Value) : [];

            JsonElement? thirdPartySession = thirdPartyBuckets.Cast<JsonElement?>().FirstOrDefault(b =>
                    (GetString(b!.Value, "bucketId")?.Contains("5h", StringComparison.OrdinalIgnoreCase) == true)
                    || GetString(b.Value, "window") == "5h")
                ?? allBuckets.Cast<JsonElement?>().FirstOrDefault(b =>
                {
                    var id = (GetString(b!.Value, "bucketId") ?? string.Empty).ToLowerInvariant();
                    var name = (GetString(b.Value, "displayName") ?? string.Empty).ToLowerInvariant();
                    return (UsageData.IsClaudeGptLabel(id) || UsageData.IsClaudeGptLabel(name))
                        && (id.Contains("5h") || GetString(b.Value, "window") == "5h");
                });

            var extraRows = BuildExtraRows(groups, allBuckets, modelsData, tz);
            var isPrimarySessionDisabled = session is not null && GetBool(session.Value, "disabled");
            var isThirdPartySessionDisabled = thirdPartySession is not null && GetBool(thirdPartySession.Value, "disabled");
            var hasUsage = session is not null || weekly is not null || firstScoped is not null || thirdPartySession is not null || extraRows.Count > 0;

            return BuildResult(new ScrapedUsageResult
            {
                Success = hasUsage,
                Error = hasUsage ? null : "No Gemini usage limits in the response. See body in debug.",
                Percentage = isPrimarySessionDisabled ? null : UsedPercentage(session),
                ResetTime = isPrimarySessionDisabled ? null : ResetTime(session, tz),
                IsSessionDisabled = isPrimarySessionDisabled,
                WeeklyPercentage = UsedPercentage(weekly),
                WeeklyResetTime = ResetTime(weekly, tz),
                GeminiSharedDescription = geminiGroup is not null ? NonEmpty(GetString(geminiGroup.Value, "description")) : null,
                GeminiThirdPartyDescription = thirdPartyGroup is not null ? NonEmpty(GetString(thirdPartyGroup.Value, "description")) : null,
                GeminiExtraRows = extraRows,
                SonnetWeeklyPercentage = firstScoped is not null ? UsedPercentage(firstScoped.Value.Bucket) : null,
                SonnetWeeklyResetTime = firstScoped is not null ? ResetTime(firstScoped.Value.Bucket, tz) : null,
                SonnetWeeklyLabel = firstScoped?.Label,
                DesignDailyPercentage = isThirdPartySessionDisabled ? null : UsedPercentage(thirdPartySession),
                DesignDailyResetTime = isThirdPartySessionDisabled ? null : ResetTime(thirdPartySession, tz),
                DesignDailyLabel = thirdPartySession is not null ? "Session (Opus / Sonnet)" : null,
                DesignWeeklyPercentage = secondScoped is not null ? UsedPercentage(secondScoped.Value.Bucket) : null,
                DesignWeeklyResetTime = secondScoped is not null ? ResetTime(secondScoped.Value.Bucket, tz) : null,
                DesignWeeklyLabel = secondScoped?.Label,
                Email = email,
                PlanName = planName
            }, debug);
        }
    }

    public static string? ParsePlanName(byte[] data, string? fallbackTier = null)
    {
        try
        {
            using var doc = JsonDocument.Parse(data);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return FormatTierName(fallbackTier);

            if (root.TryGetProperty("paidTier", out var paid) && paid.ValueKind == JsonValueKind.Object)
            {
                var paidName = NonEmpty(GetString(paid, "name") ?? GetString(paid, "id"));
                if (paidName is not null) return FormatTierName(paidName);
            }
            if (root.TryGetProperty("currentTier", out var current) && current.ValueKind == JsonValueKind.Object)
            {
                var tierId = NonEmpty(GetString(current, "id") ?? GetString(current, "name"));
                if (tierId is not null) return FormatTierName(tierId);
            }
            return FormatTierName(fallbackTier);
        }
        catch
        {
            return FormatTierName(fallbackTier);
        }
    }

    public static string? ParseProjectId(byte[] data)
    {
        try
        {
            using var doc = JsonDocument.Parse(data);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;
            if (!root.TryGetProperty("cloudaicompanionProject", out var projEl)) return null;
            if (projEl.ValueKind == JsonValueKind.String) return NonEmpty(projEl.GetString());
            if (projEl.ValueKind == JsonValueKind.Object) return NonEmpty(GetString(projEl, "id"));
            return null;
        }
        catch
        {
            return null;
        }
    }

    private static async Task<Login?> RenewLoginAsync(Login login, DateTimeOffset? requireUnexpiredAt = null)
    {
        var refreshed = await RefreshLoginAsync(login).ConfigureAwait(false);
        if (refreshed is not null) return refreshed;

        if (login.Source == LoginSource.Unknown) return null;
        var diskLogin = ReadLogin();
        if (diskLogin is null || diskLogin.AccessToken == login.AccessToken) return null;
        if (requireUnexpiredAt is DateTimeOffset now && diskLogin.IsExpiredOrExpiringSoon(now, TimeSpan.Zero))
            return null;
        return diskLogin;
    }

    private static async Task<(byte[] Data, int Status)> PostWithFallbackAsync(
        Uri primaryUri,
        Uri fallbackUri,
        string body,
        string accessToken,
        HttpClient client,
        CancellationToken cancellationToken)
    {
        try
        {
            var primary = await PostJsonAsync(primaryUri, body, accessToken, client, cancellationToken).ConfigureAwait(false);
            if (primary.Status is 200 or 401)
                return primary;

            try
            {
                var fallback = await PostJsonAsync(fallbackUri, body, accessToken, client, cancellationToken).ConfigureAwait(false);
                if (fallback.Status == 200) return fallback;
            }
            catch { }

            return primary;
        }
        catch
        {
            return await PostJsonAsync(fallbackUri, body, accessToken, client, cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<(byte[] Data, int Status)> PostJsonAsync(
        Uri uri,
        string body,
        string accessToken,
        HttpClient client,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, uri);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Headers.TryAddWithoutValidation("User-Agent", UserAgent);
        request.Content = new StringContent(body, Encoding.UTF8, "application/json");

        using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
        var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
        return (bytes, (int)response.StatusCode);
    }

    private static List<GeminiExtraRow> BuildExtraRows(
        List<JsonElement> groups,
        List<JsonElement> allBuckets,
        byte[]? modelsData,
        TimeZoneInfo tz)
    {
        var rows = new List<GeminiExtraRow>();

        var dedicatedGroups = groups.Where(g =>
        {
            var name = (GetString(g, "displayName") ?? string.Empty).ToLowerInvariant();
            return name != "gemini models" && !UsageData.IsClaudeGptLabel(name);
        });

        foreach (var group in dedicatedGroups)
        {
            var groupName = GetString(group, "displayName");
            var shortName = ShortPoolName(groupName);
            var helpText = NonEmpty(GetString(group, "description"));
            var buckets = GetBuckets(group);

            JsonElement? sessionBucket = buckets.Cast<JsonElement?>().FirstOrDefault(b =>
                (GetString(b!.Value, "bucketId")?.Contains("5h", StringComparison.OrdinalIgnoreCase) == true)
                || GetString(b.Value, "window") == "5h");
            var sessionBucketId = sessionBucket is not null ? GetString(sessionBucket.Value, "bucketId") : null;
            JsonElement? weeklyBucket = buckets.Cast<JsonElement?>().FirstOrDefault(b => GetString(b!.Value, "window") == "weekly")
                ?? buckets.Cast<JsonElement?>().FirstOrDefault(b => GetString(b!.Value, "bucketId") != sessionBucketId);

            var weeklyPct = UsedPercentage(weeklyBucket);
            var linkedWeeklyReached = (weeklyPct ?? 0) >= 100;
            var slug = shortName.ToLowerInvariant().Replace(' ', '-');

            if (sessionBucket is not null)
            {
                var isDisabled = GetBool(sessionBucket.Value, "disabled");
                rows.Add(new GeminiExtraRow(
                    Id: $"{slug}-session",
                    Label: $"Session ({shortName})",
                    Window: "5h",
                    Percentage: isDisabled ? null : UsedPercentage(sessionBucket),
                    ResetTime: isDisabled ? null : ResetTime(sessionBucket, tz),
                    IsDisabled: isDisabled,
                    LinkedWeeklyReached: linkedWeeklyReached,
                    HelpText: helpText));
            }

            if (weeklyBucket is not null)
            {
                rows.Add(new GeminiExtraRow(
                    Id: $"{slug}-weekly",
                    Label: ScopedLabel(groupName, weeklyBucket.Value),
                    Window: "weekly",
                    Percentage: weeklyPct,
                    ResetTime: ResetTime(weeklyBucket, tz),
                    IsDisabled: false,
                    LinkedWeeklyReached: false,
                    HelpText: helpText));
            }
        }

        rows.AddRange(BuildStandaloneModelRows(modelsData, groups, allBuckets, tz));
        return rows;
    }

    private static List<GeminiExtraRow> BuildStandaloneModelRows(
        byte[]? modelsData,
        List<JsonElement> groups,
        List<JsonElement> allBuckets,
        TimeZoneInfo tz)
    {
        if (modelsData is null || modelsData.Length == 0) return [];

        try
        {
            using var doc = JsonDocument.Parse(modelsData);
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return [];
            if (!doc.RootElement.TryGetProperty("models", out var modelsEl) || modelsEl.ValueKind != JsonValueKind.Object)
                return [];

            var coveredGroupText = string.Join(" ", groups.Select(g =>
                $"{GetString(g, "displayName") ?? ""} {GetString(g, "description") ?? ""}".ToLowerInvariant()));

            var groupResetTimes = new HashSet<string>(
                allBuckets.Select(b => GetString(b, "resetTime")).Where(s => s is not null).Cast<string>(),
                StringComparer.Ordinal);

            var standaloneEntries = new List<(string BaseName, string ShortName, JsonElement QuotaInfo, string RawReset, int Pct)>();

            foreach (var prop in modelsEl.EnumerateObject())
            {
                if (prop.Name.StartsWith("tab_", StringComparison.OrdinalIgnoreCase)) continue;
                var info = prop.Value;
                if (info.ValueKind != JsonValueKind.Object) continue;
                if (GetBool(info, "disabled")) continue;

                var rawDisplay = NonEmpty(GetString(info, "displayName"));
                if (rawDisplay is null) continue;
                if (!info.TryGetProperty("quotaInfo", out var quotaInfo) || quotaInfo.ValueKind != JsonValueKind.Object)
                    continue;
                var rawReset = NonEmpty(GetString(quotaInfo, "resetTime"));
                if (rawReset is null || groupResetTimes.Contains(rawReset)) continue;

                var baseName = StripEffortSuffix(rawDisplay);
                var shortName = ShortPoolName(baseName);
                if (coveredGroupText.Contains(baseName.ToLowerInvariant(), StringComparison.Ordinal)
                    || coveredGroupText.Contains(shortName.ToLowerInvariant(), StringComparison.Ordinal))
                {
                    continue;
                }

                var pct = UsedPercentage(quotaInfo) ?? 0;
                standaloneEntries.Add((baseName, shortName, quotaInfo.Clone(), rawReset, pct));
            }

            var grouped = standaloneEntries
                .GroupBy(e => $"{e.RawReset}|{e.Pct}")
                .OrderBy(g => g.Key, StringComparer.Ordinal);

            var rows = new List<GeminiExtraRow>();
            foreach (var pool in grouped)
            {
                var items = pool.ToList();
                var first = items[0];
                var uniqueShort = items.Select(i => i.ShortName).Distinct(StringComparer.Ordinal).OrderBy(s => s, StringComparer.Ordinal).ToList();
                var uniqueBase = items.Select(i => i.BaseName).Distinct(StringComparer.Ordinal).OrderBy(s => s, StringComparer.Ordinal).ToList();
                var poolTitle = string.Join(" & ", uniqueShort);
                var slug = poolTitle.ToLowerInvariant().Replace(' ', '-');

                rows.Add(new GeminiExtraRow(
                    Id: $"model-{slug}",
                    Label: $"Weekly ({poolTitle})",
                    Window: "weekly",
                    Percentage: first.Pct,
                    ResetTime: ResetTime(first.QuotaInfo, tz),
                    IsDisabled: false,
                    LinkedWeeklyReached: false,
                    HelpText: $"Dedicated quota for {string.Join(", ", uniqueBase)}"));
            }

            return rows;
        }
        catch
        {
            return [];
        }
    }

    private static List<(string Label, JsonElement Bucket)> ScopedWeeklyBuckets(List<JsonElement> groups)
    {
        var nonPrimary = groups
            .Where(g => !string.Equals(GetString(g, "displayName"), "Gemini Models", StringComparison.OrdinalIgnoreCase))
            .OrderBy(g => UsageData.IsClaudeGptLabel(GetString(g, "displayName")) ? 0 : 1);

        var result = new List<(string, JsonElement)>();
        foreach (var g in nonPrimary)
        {
            var buckets = GetBuckets(g);
            JsonElement? weekly = buckets.Cast<JsonElement?>().FirstOrDefault(b => GetString(b!.Value, "window") == "weekly")
                ?? (buckets.Count > 0 ? buckets[0] : null);
            if (weekly is null) continue;
            result.Add((ScopedLabel(GetString(g, "displayName"), weekly.Value), weekly.Value));
        }
        return result;
    }

    private static string ScopedLabel(string? groupName, JsonElement bucket)
    {
        var name = groupName ?? GetString(bucket, "displayName") ?? "Models";
        var lower = name.ToLowerInvariant();
        if (lower.Contains("argon")) return "Weekly (Argon)";
        if (lower.Contains("carbon")) return "Weekly (Carbon)";
        if (lower.Contains("hydrogen")) return "Weekly (Hydrogen)";
        if (lower.Contains("neon")) return "Weekly (Neon)";
        if (lower.Contains("claude") || lower.Contains("gpt") || lower.Contains("3p")) return "Weekly (Opus / Sonnet)";
        return $"Weekly ({name})";
    }

    private static string StripEffortSuffix(string displayName) =>
        EffortSuffixRegex().Replace(displayName, string.Empty);

    private static string ShortPoolName(string? rawName)
    {
        var name = NonEmpty(rawName) ?? "Models";
        var lower = name.ToLowerInvariant();
        if (lower.Contains("carbon")) return "Carbon";
        if (lower.Contains("argon")) return "Argon";
        if (lower.Contains("hydrogen")) return "Hydrogen";
        if (lower.Contains("neon")) return "Neon";
        if (UsageData.IsClaudeGptLabel(lower)) return "Opus / Sonnet";
        return GeminiPrefixRegex().Replace(name, string.Empty);
    }

    private static int? UsedPercentage(JsonElement? bucket)
    {
        if (bucket is null) return null;
        double remaining = 0.0;
        if (bucket.Value.TryGetProperty("remainingFraction", out var rf) && rf.ValueKind == JsonValueKind.Number && rf.TryGetDouble(out var val))
            remaining = val;
        var used = (1.0 - remaining) * 100.0;
        return Math.Clamp((int)Math.Round(used, MidpointRounding.AwayFromZero), 0, 100);
    }

    private static string? ResetTime(JsonElement? bucket, TimeZoneInfo tz)
    {
        if (bucket is null) return null;
        var iso = GetString(bucket.Value, "resetTime");
        return iso is not null ? ClaudeCodeUsageApi.ResetText(iso, tz) : null;
    }

    public static string? FormatTierName(string? rawTier)
    {
        var tier = NonEmpty(rawTier);
        if (tier is null) return null;
        return tier.ToLowerInvariant() switch
        {
            "free-tier" or "free" => "Free",
            "g1-pro-tier" => "Google AI Pro",
            "g1-ultra-tier" => "Google AI Ultra",
            "standard-tier" => "Standard",
            _ => tier
        };
    }

    private static DateTimeOffset? ParseIsoDate(string isoDate)
    {
        var withoutFraction = FractionalSecondsRegex().Replace(isoDate, string.Empty);
        return DateTimeOffset.TryParse(withoutFraction, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dto)
            ? dto
            : null;
    }

    private static List<JsonElement> GetBuckets(JsonElement group) =>
        group.TryGetProperty("buckets", out var bEl) && bEl.ValueKind == JsonValueKind.Array
            ? bEl.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.Object).ToList()
            : [];

    private static string? GetString(JsonElement obj, string prop) =>
        obj.TryGetProperty(prop, out var el) && el.ValueKind == JsonValueKind.String ? el.GetString() : null;

    private static bool GetBool(JsonElement obj, string prop) =>
        obj.TryGetProperty(prop, out var el) && el.ValueKind == JsonValueKind.True;

    private static string? NonEmpty(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    private static ScrapedUsageResult BuildResult(ScrapedUsageResult res, Dictionary<string, object?> debug)
    {
        var sorted = new SortedDictionary<string, object?>(debug, StringComparer.Ordinal);
        res.Debug = JsonSerializer.Serialize(sorted, new JsonSerializerOptions { WriteIndented = true });
        return res;
    }
}
