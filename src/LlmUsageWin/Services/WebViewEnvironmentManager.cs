using System.Collections.Concurrent;
using System.IO;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using LlmUsageWin.Models;
using Microsoft.Web.WebView2.Core;

namespace LlmUsageWin.Services;

/// <summary>
/// Manages isolated per-provider WebView2 environments (separate UserDataFolder per provider),
/// async JS scrape execution, cache purging, and TLS certificate retrieval via Chromium CDP.
/// </summary>
public sealed class WebViewEnvironmentManager
{
    public static WebViewEnvironmentManager Shared { get; } = new();

    private readonly ConcurrentDictionary<string, Task<CoreWebView2Environment>> _environments = new(StringComparer.Ordinal);

    public static string UserDataRootDirectory =>
        Path.Combine(JsonFileSettingsStore.AppDataDirectory, "WebView2");

    public static string GetUserDataFolder(UsageProvider provider) =>
        Path.Combine(UserDataRootDirectory, provider.Id);

    public Task<CoreWebView2Environment> GetOrCreateEnvironmentAsync(UsageProvider provider)
    {
        return _environments.GetOrAdd(provider.Id, _ => CreateEnvironmentAsync(provider));
    }

    private static async Task<CoreWebView2Environment> CreateEnvironmentAsync(UsageProvider provider)
    {
        var folder = GetUserDataFolder(provider);
        Directory.CreateDirectory(folder);
        var options = new CoreWebView2EnvironmentOptions
        {
            AdditionalBrowserArguments = "--disable-background-timer-throttling --disable-renderer-backgrounding"
        };
        return await CoreWebView2Environment.CreateAsync(browserExecutableFolder: null, userDataFolder: folder, options: options);
    }

    /// <summary>
    /// Executes an async JavaScript body (same contract as WKWebView.callAsyncJavaScript)
    /// and returns the resolved JSON value using a random one-time message correlation ID.
    /// </summary>
    public static async Task<JsonElement?> ExecuteAsyncJavaScriptAsync(
        CoreWebView2 webView,
        UsageProvider provider,
        string asyncBody,
        TimeSpan timeout,
        CancellationToken cancellationToken = default)
    {
        var scrapeId = Guid.NewGuid().ToString("N");
        var tcs = new TaskCompletionSource<JsonElement?>(TaskCreationOptions.RunContinuationsAsynchronously);

        void Handler(object? sender, CoreWebView2WebMessageReceivedEventArgs args)
        {
            try
            {
                if (!Uri.TryCreate(args.Source, UriKind.Absolute, out var sourceUri)
                    || !string.Equals(sourceUri.Scheme, "https", StringComparison.OrdinalIgnoreCase)
                    || !provider.IsAllowedHost(sourceUri.Host))
                {
                    return;
                }

                var raw = args.TryGetWebMessageAsString();
                if (string.IsNullOrEmpty(raw)) return;

                using var doc = JsonDocument.Parse(raw);
                var root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object) return;
                if (!root.TryGetProperty("__llmUsageScrapeId", out var idEl) || idEl.GetString() != scrapeId)
                    return;

                if (root.TryGetProperty("ok", out var okEl) && okEl.ValueKind == JsonValueKind.True)
                {
                    if (root.TryGetProperty("value", out var valEl))
                        tcs.TrySetResult(valEl.Clone());
                    else
                        tcs.TrySetResult(null);
                }
                else
                {
                    var err = root.TryGetProperty("error", out var eEl) ? eEl.GetString() : "Script error";
                    tcs.TrySetException(new InvalidOperationException(err ?? "Script error"));
                }
            }
            catch
            {
                // Ignore unrelated page postMessage payloads.
            }
        }

        webView.WebMessageReceived += Handler;
        try
        {
            var wrappedScript = $$"""
                (async () => {
                    try {
                        const __fn = async () => {
                            {{asyncBody}}
                        };
                        const __val = await __fn();
                        window.chrome.webview.postMessage(JSON.stringify({
                            __llmUsageScrapeId: "{{scrapeId}}",
                            ok: true,
                            value: __val
                        }));
                    } catch (e) {
                        window.chrome.webview.postMessage(JSON.stringify({
                            __llmUsageScrapeId: "{{scrapeId}}",
                            ok: false,
                            error: (e && e.message) ? String(e.message) : String(e)
                        }));
                    }
                })();
                """;

            await webView.ExecuteScriptAsync(wrappedScript);

            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            linkedCts.CancelAfter(timeout);
            using var reg = linkedCts.Token.Register(() => tcs.TrySetCanceled(linkedCts.Token));

            return await tcs.Task;
        }
        finally
        {
            webView.WebMessageReceived -= Handler;
        }
    }

    public static async Task PurgeHttpCacheAsync(CoreWebView2? webView)
    {
        if (webView is null) return;
        try
        {
            await webView.Profile.ClearBrowsingDataAsync(CacheMaintenance.HttpCacheDataKinds);
        }
        catch
        {
            // Best-effort cache maintenance.
        }
    }

    public static async Task ClearAllProviderDataAsync(CoreWebView2? webView, UsageProvider provider)
    {
        if (webView is not null)
        {
            try
            {
                await webView.Profile.ClearBrowsingDataAsync(CacheMaintenance.LogoutDataKinds);
                return;
            }
            catch { }
        }

        // If no WebView2 instance is active yet, clearing cookies/storage happens cleanly
        // when the userDataFolder is next initialized or by removing cached profile files.
        try
        {
            var folder = GetUserDataFolder(provider);
            if (Directory.Exists(folder))
            {
                var defaultProfile = Path.Combine(folder, "EBWebView", "Default");
                if (Directory.Exists(defaultProfile))
                {
                    string[] filesToRemove = ["Cookies", "Cookies-journal", "Network\\Cookies", "Network\\Cookies-journal"];
                    foreach (var rel in filesToRemove)
                    {
                        var full = Path.Combine(defaultProfile, rel);
                        if (File.Exists(full))
                        {
                            try { File.Delete(full); } catch { }
                        }
                    }
                }
            }
        }
        catch { }
    }

    /// <summary>
    /// Queries Chromium DevTools Protocol `Network.getCertificate` for the current HTTPS origin
    /// and returns parsed X509Certificate2 objects for the TLS details popup & Windows Certificate viewer.
    /// </summary>
    public static async Task<X509Certificate2[]> GetOriginCertificatesAsync(CoreWebView2 webView, Uri uri)
    {
        if (!string.Equals(uri.Scheme, "https", StringComparison.OrdinalIgnoreCase))
            return [];

        try
        {
            var origin = uri.GetLeftPart(UriPartial.Authority);
            var paramJson = JsonSerializer.Serialize(new { origin });
            var responseJson = await webView.CallDevToolsProtocolMethodAsync("Network.getCertificate", paramJson);
            using var doc = JsonDocument.Parse(responseJson);
            if (!doc.RootElement.TryGetProperty("tableNames", out var namesEl) || namesEl.ValueKind != JsonValueKind.Array)
                return [];

            var certs = new List<X509Certificate2>();
            foreach (var item in namesEl.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.String) continue;
                var b64 = item.GetString();
                if (string.IsNullOrEmpty(b64)) continue;
                try
                {
                    var der = Convert.FromBase64String(b64);
                    certs.Add(new X509Certificate2(der));
                }
                catch { }
            }
            return certs.ToArray();
        }
        catch
        {
            return [];
        }
    }
}
