using System.Net.Http;
using System.Reflection;
using System.Text.Json;

namespace LlmUsageWin.Services;

public sealed record UpdateCheckResult(
    bool UpdateAvailable,
    string CurrentVersion,
    string? LatestVersion,
    string? ReleaseUrl,
    string? ErrorMessage);

/// <summary>
/// Checks GitHub Releases for alanmarcero/LLM-Usage-Win and reports whether a newer
/// release is available.
/// </summary>
public sealed class UpdateService
{
    public const string RepositoryUrl = "https://github.com/alanmarcero/LLM-Usage-Win";
    public static readonly Uri LatestReleaseApiUri = new("https://api.github.com/repos/alanmarcero/LLM-Usage-Win/releases/latest");

    private static readonly HttpClient DefaultHttpClient = new() { Timeout = TimeSpan.FromSeconds(15) };

    public static string CurrentVersionString
    {
        get
        {
            var ver = Assembly.GetExecutingAssembly().GetName().Version;
            return ver is null ? "1.0.0" : $"{ver.Major}.{ver.Minor}.{ver.Build}";
        }
    }

    public async Task<UpdateCheckResult> CheckForUpdatesAsync(HttpClient? httpClient = null, CancellationToken ct = default)
    {
        var current = CurrentVersionString;
        var client = httpClient ?? DefaultHttpClient;

        using var req = new HttpRequestMessage(HttpMethod.Get, LatestReleaseApiUri);
        req.Headers.TryAddWithoutValidation("User-Agent", $"LLM-Usage-Win/{current}");
        req.Headers.TryAddWithoutValidation("Accept", "application/vnd.github+json");

        try
        {
            using var resp = await client.SendAsync(req, ct).ConfigureAwait(false);
            if ((int)resp.StatusCode == 404)
            {
                return new UpdateCheckResult(false, current, current, RepositoryUrl, null);
            }
            if (!resp.IsSuccessStatusCode)
            {
                return new UpdateCheckResult(false, current, null, null, $"Update check failed (HTTP {(int)resp.StatusCode}).");
            }

            var bytes = await resp.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
            using var doc = JsonDocument.Parse(bytes);
            var root = doc.RootElement;
            var tag = root.TryGetProperty("tag_name", out var tEl) && tEl.ValueKind == JsonValueKind.String
                ? tEl.GetString()
                : null;
            var htmlUrl = root.TryGetProperty("html_url", out var uEl) && uEl.ValueKind == JsonValueKind.String
                ? uEl.GetString()
                : RepositoryUrl;

            if (string.IsNullOrWhiteSpace(tag))
                return new UpdateCheckResult(false, current, null, htmlUrl, null);

            var cleanTag = tag.TrimStart('v', 'V');
            var newer = IsNewerVersion(current, cleanTag);
            return new UpdateCheckResult(newer, current, cleanTag, htmlUrl, null);
        }
        catch (Exception ex)
        {
            return new UpdateCheckResult(false, current, null, null, $"Could not check for updates: {ex.Message}");
        }
    }

    public static bool IsNewerVersion(string current, string candidate)
    {
        if (!Version.TryParse(NormalizeSemver(current), out var curVer)) return false;
        if (!Version.TryParse(NormalizeSemver(candidate), out var candVer)) return false;
        return candVer > curVer;
    }

    private static string NormalizeSemver(string raw)
    {
        var cleaned = raw.Trim().TrimStart('v', 'V');
        var dash = cleaned.IndexOf('-');
        if (dash >= 0) cleaned = cleaned[..dash];
        var parts = cleaned.Split('.');
        return parts.Length == 2 ? cleaned + ".0" : cleaned;
    }
}
