using Microsoft.Web.WebView2.Core;

namespace LlmUsageWin.Services;

/// <summary>
/// Keeps per-provider WebView2 disk caches small by purging only HTTP response caches
/// on the first refresh after launch and every ~1 hour thereafter, while preserving
/// cookies, localStorage, and IndexedDB sessions.
/// </summary>
public static class CacheMaintenance
{
    public const int PurgeEveryNRefreshes = 30; // ~1 hour at a 2-minute refresh interval

    public const CoreWebView2BrowsingDataKinds HttpCacheDataKinds =
        CoreWebView2BrowsingDataKinds.DiskCache |
        CoreWebView2BrowsingDataKinds.CacheStorage;

    public const CoreWebView2BrowsingDataKinds LogoutDataKinds =
        CoreWebView2BrowsingDataKinds.AllProfile;

    public static bool ShouldPurge(int refreshCount, int every = PurgeEveryNRefreshes)
    {
        if (every <= 0 || refreshCount <= 0) return false;
        return refreshCount == 1 || refreshCount % every == 0;
    }
}
