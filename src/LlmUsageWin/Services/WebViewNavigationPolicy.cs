using LlmUsageWin.Models;

namespace LlmUsageWin.Services;

/// <summary>
/// Strict URL/host allowlist policy for both visible login WebView2 windows and
/// background scraping WebView2 hosts (matching macOS WebViewCoordinator).
/// </summary>
public sealed class WebViewNavigationPolicy
{
    public UsageProvider Provider { get; }

    public WebViewNavigationPolicy(UsageProvider provider)
    {
        Provider = provider;
    }

    public bool IsAllowedHost(string? host) => Provider.IsAllowedHost(host);

    public bool IsAllowedVisibleTopLevelUrl(Uri? url) =>
        url is not null
        && string.Equals(url.Scheme, "https", StringComparison.OrdinalIgnoreCase)
        && IsAllowedHost(url.Host);

    public bool IsAllowedVisibleNavigation(Uri? url, bool isTopLevel)
    {
        if (url is null) return false;
        var lowered = url.AbsoluteUri.ToLowerInvariant();
        if (isTopLevel)
            return IsAllowedVisibleTopLevelUrl(url) || lowered == "about:blank";

        return string.Equals(url.Scheme, "https", StringComparison.OrdinalIgnoreCase)
            || lowered is "about:blank" or "about:srcdoc";
    }

    public bool IsAllowedBackgroundNavigation(Uri? url) =>
        url is not null
        && string.Equals(url.Scheme, "https", StringComparison.OrdinalIgnoreCase)
        && Provider.IsAllowedHost(url.Host);

    /// <summary>
    /// Any HTTP/HTTPS navigation outside the provider + SSO host allowlist opens in the
    /// user's default system browser rather than inside the signed-in provider window.
    /// </summary>
    public bool OpensInBrowser(Uri? url)
    {
        if (url is null) return false;
        if (!string.Equals(url.Scheme, "http", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(url.Scheme, "https", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }
        return !IsAllowedHost(url.Host);
    }

    public bool ShouldRunResetsCheck(Uri? url) =>
        url is not null
        && string.Equals(url.Scheme, "https", StringComparison.OrdinalIgnoreCase)
        && Provider.IsPrimaryHost(url.Host)
        && url.AbsoluteUri.Contains(Provider.UsagePathFragment, StringComparison.OrdinalIgnoreCase);

    public bool IsAuthPage(string urlString)
    {
        string[] tokens = ["/login", "/signin", "/oauth", "/callback", "/auth"];
        return tokens.Any(t => urlString.Contains(t, StringComparison.OrdinalIgnoreCase));
    }

    public bool IsProviderMainPage(string host, string urlString)
    {
        var isPrimary = string.Equals(host, Provider.PrimaryHost, StringComparison.OrdinalIgnoreCase)
            || string.Equals(host, "www." + Provider.PrimaryHost, StringComparison.OrdinalIgnoreCase);
        return isPrimary && !IsAuthPage(urlString);
    }
}
