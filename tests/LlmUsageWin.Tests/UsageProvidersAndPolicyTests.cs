using LlmUsageWin.Models;
using LlmUsageWin.Services;
using Microsoft.Web.WebView2.Core;

namespace LlmUsageWin.Tests;

public sealed class UsageProvidersAndPolicyTests
{
    [Fact]
    public void UsageProviders_VisibilityGuardsAndMigrations()
    {
        var store = new InMemorySettingsStore();
        store.SetString(UsageProviders.SelectionKey, "grokbot");
        store.SetString(UsageProviders.CursorMetricKey, "included");
        store.SetString(UsageProviders.GeminiMetricKey, "opus");

        using var providers = new UsageProviders(UsageProvider.All, store, enableAutoRefresh: false, enableWebView: false);

        Assert.Equal(["claude", "codex", "cursor", "gemini"], providers.VisibleServices.Select(s => s.Provider.Id));
        Assert.Equal("cursor", providers.SelectedTrayProviderId);
        Assert.Equal("other", providers.CursorTrayMetricId);
        Assert.Equal("claudeGPTSession", providers.GeminiTrayMetricId);

        // Hide providers down to last remaining visible
        providers.SetProviderVisible(false, "cursor");
        providers.SetProviderVisible(false, "codex");
        providers.SetProviderVisible(false, "gemini");
        providers.SetProviderVisible(false, "claude"); // blocked (last visible)

        Assert.Equal(["claude"], providers.VisibleServices.Select(s => s.Provider.Id));
        Assert.Equal("claude", providers.SelectedTrayProviderId);

        // Tooltip always respects Windows 127-char limit
        Assert.True(providers.BuildTooltipText(127).Length <= 127);
    }

    [Fact]
    public void UsageProviders_MetricSelectionAndDisplay()
    {
        var store = new InMemorySettingsStore();
        using var providers = new UsageProviders(UsageProvider.All, store, enableAutoRefresh: false, enableWebView: false);

        var cursor = providers.Services.First(s => s.Provider.Id == "cursor");
        cursor.UsageData.Percentage = 10;
        cursor.UsageData.WeeklyPercentage = 70;
        cursor.UsageData.SonnetWeeklyPercentage = 30;
        cursor.UsageData.OnDemandUsedDollars = 12.34;

        providers.SetCursorTrayMetric("other");
        Assert.Equal("70%", providers.TrayDisplayFor(cursor));
        Assert.Equal("cursor", providers.SelectedTrayProviderId);

        providers.SetCursorTrayMetric("cursor");
        Assert.Equal("30%", providers.TrayDisplayFor(cursor));

        providers.SetCursorTrayMetric("ondemand");
        Assert.Equal("$12.34", providers.TrayDisplayFor(cursor));
        Assert.Null(providers.TrayNumericPercentageFor(cursor));

        var codex = providers.Services.First(s => s.Provider.Id == "codex");
        codex.UsageData.WeeklyPercentage = 90;
        Assert.Equal("90%", providers.TrayDisplayFor(codex));

        var gemini = providers.Services.First(s => s.Provider.Id == "gemini");
        gemini.UsageData.Percentage = 42;
        gemini.UsageData.WeeklyPercentage = 15;
        gemini.UsageData.DesignDailyPercentage = 25;
        gemini.UsageData.DesignDailyLabel = "Session (Opus / Sonnet)";
        gemini.UsageData.SonnetWeeklyPercentage = 80;
        gemini.UsageData.SonnetWeeklyLabel = "Weekly (Opus / Sonnet)";

        providers.SetGeminiTrayMetric("session");
        Assert.Equal("42%", providers.TrayDisplayFor(gemini));
        providers.SetGeminiTrayMetric("weekly");
        Assert.Equal("15%", providers.TrayDisplayFor(gemini));
        providers.SetGeminiTrayMetric("claudeGPTSession");
        Assert.Equal("25%", providers.TrayDisplayFor(gemini));
        providers.SetGeminiTrayMetric("claudeGPTWeekly");
        Assert.Equal("80%", providers.TrayDisplayFor(gemini));
    }

    [Fact]
    public void UsageProviders_ClaudeAndCodexSessionWeeklyToggleAndPersistence()
    {
        Assert.Equal("Session", UsageProvider.Claude.PrimaryLabel);
        Assert.Equal("Weekly", UsageProvider.Claude.SecondaryLabel);
        Assert.Equal("Session", UsageProvider.Codex.PrimaryLabel);
        Assert.Equal("Weekly", UsageProvider.Codex.SecondaryLabel);
        Assert.Equal("Session", UsageProvider.Gemini.PrimaryLabel);
        Assert.Equal(["session", "weekly"], UsageProviders.MetricOptionsFor("claude").Select(o => o.Id));
        Assert.Equal(["session", "weekly"], UsageProviders.MetricOptionsFor("codex").Select(o => o.Id));
        Assert.Equal(["other", "cursor", "ondemand"], UsageProviders.MetricOptionsFor("cursor").Select(o => o.Id));
        Assert.Equal(["session", "weekly", "claudeGPTSession", "claudeGPTWeekly"], UsageProviders.MetricOptionsFor("gemini").Select(o => o.Id));

        var store = new InMemorySettingsStore();
        using var providers = new UsageProviders(UsageProvider.All, store, enableAutoRefresh: false, enableWebView: false);

        var claude = providers.Services.First(s => s.Provider.Id == "claude");
        claude.UsageData.Percentage = 34;
        claude.UsageData.WeeklyPercentage = 68;

        Assert.Equal("session", providers.ClaudeTrayMetricId);
        Assert.Equal("session", providers.TrayMetricIdFor("claude"));
        Assert.Equal("34%", providers.TrayDisplayFor(claude));
        Assert.Equal(34, providers.TrayNumericPercentageFor(claude));

        providers.SetTrayMetric("claude", "weekly");
        Assert.Equal("weekly", providers.ClaudeTrayMetricId);
        Assert.Equal("68%", providers.TrayDisplayFor(claude));
        Assert.Equal(68, providers.TrayNumericPercentageFor(claude));
        Assert.Equal("claude", providers.SelectedTrayProviderId);

        providers.SetTrayMetric("claude", "bogus");
        Assert.Equal("weekly", providers.ClaudeTrayMetricId);

        var codex = providers.Services.First(s => s.Provider.Id == "codex");
        codex.UsageData.Percentage = 25;
        codex.UsageData.WeeklyPercentage = 78;

        Assert.Equal("session", providers.CodexTrayMetricId);
        Assert.Equal("25%", providers.TrayDisplayFor(codex));

        providers.SetTrayMetric("codex", "weekly");
        Assert.Equal("weekly", providers.CodexTrayMetricId);
        Assert.Equal("78%", providers.TrayDisplayFor(codex));
        Assert.Equal("codex", providers.SelectedTrayProviderId);

        codex.UsageData.WeeklyPercentage = null;
        Assert.Equal("--", providers.TrayDisplayFor(codex));

        providers.SetTrayMetric("codex", "bogus");
        Assert.Equal("weekly", providers.CodexTrayMetricId);

        using var restored = new UsageProviders(UsageProvider.All, store, enableAutoRefresh: false, enableWebView: false);
        Assert.Equal("weekly", restored.ClaudeTrayMetricId);
        Assert.Equal("weekly", restored.CodexTrayMetricId);
    }

    [Fact]
    public void WebViewNavigationPolicy_EnforcesHttpsAndHostAllowlists()
    {
        var claude = new WebViewNavigationPolicy(UsageProvider.Claude);
        Assert.True(claude.IsAllowedHost("claude.ai"));
        Assert.True(claude.IsAllowedHost("www.claude.ai"));
        Assert.True(claude.IsAllowedHost("accounts.google.com"));
        Assert.False(claude.IsAllowedHost("evilclaude.ai"));
        Assert.False(claude.IsAllowedHost("fakeclaude.ai.evil.com"));
        Assert.False(claude.IsAllowedHost("example.com"));

        Assert.True(claude.OpensInBrowser(new Uri("https://example.com/")));
        Assert.False(claude.OpensInBrowser(new Uri("https://claude.ai/settings/usage")));
        Assert.False(claude.OpensInBrowser(new Uri("about:blank")));

        Assert.True(claude.IsAllowedBackgroundNavigation(new Uri("https://claude.ai/settings/usage")));
        Assert.False(claude.IsAllowedBackgroundNavigation(new Uri("http://claude.ai/settings/usage")));
        Assert.False(claude.IsAllowedBackgroundNavigation(new Uri("https://evilclaude.ai/settings/usage")));

        Assert.True(claude.IsAllowedVisibleNavigation(new Uri("about:blank"), isTopLevel: true));
        Assert.False(claude.IsAllowedVisibleNavigation(new Uri("file:///C:/Windows/win.ini"), isTopLevel: true));
        Assert.False(claude.IsAllowedVisibleNavigation(new Uri("http://claude.ai/login"), isTopLevel: true));
        Assert.True(claude.IsAllowedVisibleNavigation(new Uri("https://challenges.cloudflare.com/"), isTopLevel: false));
        Assert.False(claude.IsAllowedVisibleNavigation(new Uri("http://challenges.cloudflare.com/"), isTopLevel: false));

        Assert.True(claude.ShouldRunResetsCheck(new Uri("https://claude.ai/settings/usage")));
        Assert.False(claude.ShouldRunResetsCheck(new Uri("http://claude.ai/settings/usage")));
        Assert.False(claude.ShouldRunResetsCheck(new Uri("https://evilclaude.ai/settings/usage")));

        Assert.True(UsageProvider.Cursor.IsUsagePage("https://cursor.com/dashboard/usage"));
        Assert.True(UsageProvider.Cursor.IsUsagePage("https://cursor.com/dashboard/spending"));
        Assert.True(UsageProvider.Cursor.CanScrapeUsageFromUrl(new Uri("https://cursor.com/dashboard")));
        Assert.False(UsageProvider.Cursor.CanScrapeUsageFromUrl(new Uri("http://cursor.com/dashboard")));
        Assert.True(UsageProvider.Cursor.IsOAuthHandshakeUrl(new Uri("https://authenticator.cursor.sh/password")));
    }

    [Fact]
    public void CacheMaintenance_AndRefreshTimeoutBoundaries()
    {
        Assert.False(CacheMaintenance.ShouldPurge(0));
        Assert.True(CacheMaintenance.ShouldPurge(1));
        Assert.False(CacheMaintenance.ShouldPurge(2));
        Assert.True(CacheMaintenance.ShouldPurge(CacheMaintenance.PurgeEveryNRefreshes));
        Assert.False(CacheMaintenance.ShouldPurge(CacheMaintenance.PurgeEveryNRefreshes - 1));
        Assert.False(CacheMaintenance.ShouldPurge(10, every: 0));

        // Ensure HTTP cache purge NEVER clears cookies or local storage
        Assert.False(CacheMaintenance.HttpCacheDataKinds.HasFlag(CoreWebView2BrowsingDataKinds.Cookies));
        Assert.False(CacheMaintenance.HttpCacheDataKinds.HasFlag(CoreWebView2BrowsingDataKinds.LocalStorage));
        Assert.False(CacheMaintenance.HttpCacheDataKinds.HasFlag(CoreWebView2BrowsingDataKinds.IndexedDb));
        Assert.True(CacheMaintenance.HttpCacheDataKinds.HasFlag(CoreWebView2BrowsingDataKinds.DiskCache));

        using var service = new UsageService(UsageProvider.Claude, new InMemorySettingsStore(), enableAutoRefresh: false, enableWebView: false);
        var start = new DateTimeOffset(2026, 1, 15, 10, 0, 0, TimeSpan.Zero);
        service.RefreshStartTime = start;
        service.IsRefreshing = true;

        // Exact boundary does not trigger (> not >=)
        service.CheckForRefreshTimeout(start.AddSeconds(UsageService.RefreshTimeoutSeconds));
        Assert.True(service.IsRefreshing);

        service.CheckForRefreshTimeout(start.AddSeconds(UsageService.RefreshTimeoutSeconds + 0.1));
        Assert.False(service.IsRefreshing);
        Assert.Null(service.RefreshStartTime);
        Assert.Equal("Refresh timed out. Will retry automatically.", service.UsageData.ErrorMessage);
    }

    [Fact]
    public void AppConfig_ModelPriceCatalog_TrayIconRenderer_AndUpdateService()
    {
        var store = new InMemorySettingsStore();
        var cfg = new AppConfig(store);
        Assert.Equal(55, cfg.YellowThreshold);
        Assert.Equal(85, cfg.RedThreshold);
        Assert.Equal(UsageSeverity.Low, cfg.SeverityForPercentage(54));
        Assert.Equal(UsageSeverity.Medium, cfg.SeverityForPercentage(55));
        Assert.Equal(UsageSeverity.High, cfg.SeverityForPercentage(85));

        cfg.YellowThreshold = 60;
        cfg.RedThreshold = 90;
        cfg.ThemeMode = AppThemeMode.Dark;
        var reloaded = new AppConfig(store);
        Assert.Equal(60, reloaded.YellowThreshold);
        Assert.Equal(90, reloaded.RedThreshold);
        Assert.Equal(AppThemeMode.Dark, reloaded.ThemeMode);

        Assert.Equal("47", TrayIconRenderer.FormatBadgeText("47%"));
        Assert.Equal("100", TrayIconRenderer.FormatBadgeText("100%"));
        Assert.Equal("$12", TrayIconRenderer.FormatBadgeText("$12.34"));
        Assert.Equal("--", TrayIconRenderer.FormatBadgeText("--"));

        using var icon = TrayIconRenderer.CreateBadgeIcon("47%", 47, cfg);
        Assert.True(icon.Width >= 16);
        foreach (var sz in new[] { 16, 24, 32, 48 })
        {
            using var bmp = TrayIconRenderer.RenderBadgeBitmap("88%", 88, cfg, sz);
            Assert.Equal(sz, bmp.Width);
            Assert.Equal(sz, bmp.Height);
        }

        var groupsAll = ModelPriceCatalog.GroupedByPlatform(includeLegacy: true);
        var groupsNoLegacy = ModelPriceCatalog.GroupedByPlatform(includeLegacy: false);
        Assert.Equal(4, groupsAll.Count);
        Assert.True(groupsNoLegacy.Sum(g => g.Models.Count) < groupsAll.Sum(g => g.Models.Count));

        var cursorGroup = groupsAll.First(g => g.PlatformId == "cursor");
        var subs = ModelPriceCatalog.CursorPriceSubgroups(cursorGroup.Models);
        Assert.Equal(["Cursor Models", "Other Models"], subs.Select(s => s.Title));

        var claudeModels = groupsAll.First(g => g.PlatformId == "claude").Models.ToDictionary(m => m.Name);
        Assert.DoesNotContain("Claude Opus 4.5", claudeModels.Keys);
        Assert.DoesNotContain("Claude Sonnet 4.5", claudeModels.Keys);

        var codexModels = groupsAll.First(g => g.PlatformId == "codex").Models.ToDictionary(m => m.Name);
        Assert.Equal((8.00, 40.00), (codexModels["GPT-6.3-Astra"].InputPrice, codexModels["GPT-6.3-Astra"].OutputPrice));
        Assert.DoesNotContain("GPT-5.6-Sol", codexModels.Keys);
        Assert.DoesNotContain("GPT-5.6-Terra", codexModels.Keys);

        var cursorModels = cursorGroup.Models.ToDictionary(m => m.Name);
        Assert.Equal((8.00, 40.00), (cursorModels["GPT-6.3 Astra"].InputPrice, cursorModels["GPT-6.3 Astra"].OutputPrice));
        Assert.Equal((4.00, 20.00), (cursorModels["Gemini 4 Carbon"].InputPrice, cursorModels["Gemini 4 Carbon"].OutputPrice));
        Assert.Equal((1.50, 7.50), (cursorModels["Gemini Helium"].InputPrice, cursorModels["Gemini Helium"].OutputPrice));
        Assert.Equal((0.07, 0.35), (cursorModels["Muse Ember 1.1"].InputPrice, cursorModels["Muse Ember 1.1"].OutputPrice));
        Assert.DoesNotContain("GPT-5.6 Sol", cursorModels.Keys);
        Assert.DoesNotContain("Gemini 4 Argon", cursorModels.Keys);

        var geminiModels = groupsAll.First(g => g.PlatformId == "gemini").Models.ToDictionary(m => m.Name);
        Assert.Equal((4.00, 20.00), (geminiModels["Gemini 4 Carbon"].InputPrice, geminiModels["Gemini 4 Carbon"].OutputPrice));
        Assert.Equal((1.50, 7.50), (geminiModels["Gemini Helium"].InputPrice, geminiModels["Gemini Helium"].OutputPrice));
        Assert.DoesNotContain("Gemini 4 Argon", geminiModels.Keys);
        Assert.DoesNotContain("Gemini 3.7 Flash", geminiModels.Keys);
        Assert.DoesNotContain("Gemini 2.5 Pro", geminiModels.Keys);
        Assert.DoesNotContain("Gemini 2.5 Flash", geminiModels.Keys);

        var prefs = new ModelPriceCheatSheetPreferences(store);
        Assert.True(prefs.ShowLegacy);
        prefs.ShowLegacy = false;
        Assert.False(new ModelPriceCheatSheetPreferences(store).ShowLegacy);

        Assert.True(UpdateService.IsNewerVersion("1.0.0", "1.0.1"));
        Assert.True(UpdateService.IsNewerVersion("1.0.0", "v2.0.0"));
        Assert.False(UpdateService.IsNewerVersion("1.2.0", "1.2.0"));
        Assert.False(UpdateService.IsNewerVersion("1.2.0", "1.1.9"));
    }
}
