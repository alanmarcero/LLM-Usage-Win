using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Windows.Threading;
using LlmUsageWin.Models;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace LlmUsageWin.Services;

/// <summary>
/// Manages usage polling, CLI credential fetching, background WebView2 scraping,
/// visible browser coordination, reset countdowns, and timeout recovery for a single provider.
/// </summary>
public sealed class UsageService : INotifyPropertyChanged, IDisposable
{
    public const int RefreshIntervalSeconds = 120;
    public const int ClaudeCodeRefreshIntervalSeconds = 120;
    public const double InitialRefreshDelaySeconds = 2.0;
    public const double ScrapeDelaySeconds = 2.0;
    public const double RefreshTimeoutSeconds = 30.0;

    private readonly ISettingsStore _settingsStore;
    private readonly WebViewNavigationPolicy _policy;
    private readonly DispatcherTimer? _timer;
    private readonly bool _enableWebView;

    private WebView2? _backgroundWebView;
    private bool _backgroundEventsWired;
    private CoreWebView2? _visibleBrowserCore;
    private CancellationTokenSource? _pendingScrapeCts;
    private CancellationTokenSource? _pendingHydrationCts;
    private int _scrapeGeneration;
    private bool _isCheckingClaudeResets;

    private string? _rawDailyResetTime;
    private string? _rawWeeklyResetTime;
    private string? _rawSonnetWeeklyResetTime;
    private string? _rawDesignDailyResetTime;
    private string? _rawDesignWeeklyResetTime;

    private UsageData _usageData = new();
    private bool _isRefreshing;
    private int _countdown = RefreshIntervalSeconds;
    private string? _dailyResetCountdown;
    private string? _weeklyResetCountdown;
    private string? _sonnetWeeklyResetCountdown;
    private string? _designDailyResetCountdown;
    private string? _designWeeklyResetCountdown;
    private string _debugInfo = string.Empty;
    private bool _isUsingCliLogin;

    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action? StateChanged;

    public UsageProvider Provider { get; }
    public WebViewNavigationPolicy NavigationPolicy => _policy;

    public UsageData UsageData
    {
        get => _usageData;
        private set { _usageData = value; OnStateChanged(); }
    }

    public bool IsRefreshing
    {
        get => _isRefreshing;
        internal set
        {
            if (_isRefreshing == value) return;
            _isRefreshing = value;
            OnStateChanged();
        }
    }

    public int Countdown
    {
        get => _countdown;
        internal set
        {
            if (_countdown == value) return;
            _countdown = value;
            OnStateChanged();
        }
    }

    public string? DailyResetCountdown
    {
        get => _dailyResetCountdown;
        private set { if (_dailyResetCountdown != value) { _dailyResetCountdown = value; OnPropertyChanged(); } }
    }

    public string? WeeklyResetCountdown
    {
        get => _weeklyResetCountdown;
        private set { if (_weeklyResetCountdown != value) { _weeklyResetCountdown = value; OnPropertyChanged(); } }
    }

    public string? SonnetWeeklyResetCountdown
    {
        get => _sonnetWeeklyResetCountdown;
        private set { if (_sonnetWeeklyResetCountdown != value) { _sonnetWeeklyResetCountdown = value; OnPropertyChanged(); } }
    }

    public string? DesignDailyResetCountdown
    {
        get => _designDailyResetCountdown;
        private set { if (_designDailyResetCountdown != value) { _designDailyResetCountdown = value; OnPropertyChanged(); } }
    }

    public string? DesignWeeklyResetCountdown
    {
        get => _designWeeklyResetCountdown;
        private set { if (_designWeeklyResetCountdown != value) { _designWeeklyResetCountdown = value; OnPropertyChanged(); } }
    }

    public string DebugInfo
    {
        get => _debugInfo;
        private set { if (_debugInfo != value) { _debugInfo = value; OnPropertyChanged(); } }
    }

    public bool IsUsingCliLogin
    {
        get => _isUsingCliLogin;
        internal set
        {
            if (_isUsingCliLogin == value) return;
            _isUsingCliLogin = value;
            OnStateChanged();
        }
    }

    public bool IsUsageBrowserOpen { get; private set; }
    public DateTimeOffset? RefreshStartTime { get; internal set; }
    public int CompletedRefreshes { get; internal set; }
    public bool IsRefreshPaused { get; set; }

    public int CurrentRefreshIntervalSeconds =>
        IsUsingCliLogin ? ClaudeCodeRefreshIntervalSeconds : RefreshIntervalSeconds;

    public string? GeminiClaudeGptWeeklyResetCountdown
    {
        get
        {
            if (UsageData.IsClaudeGptLabel(UsageData.SonnetWeeklyLabel))
                return SonnetWeeklyResetCountdown;
            if (UsageData.IsClaudeGptLabel(UsageData.DesignWeeklyLabel))
                return DesignWeeklyResetCountdown;
            if (UsageData.SonnetWeeklyLabel is not null || UsageData.DesignWeeklyLabel is not null)
                return null;
            return DesignWeeklyResetCountdown ?? SonnetWeeklyResetCountdown;
        }
    }

    public UsageService(
        UsageProvider? provider = null,
        ISettingsStore? settingsStore = null,
        bool enableAutoRefresh = true,
        bool enableWebView = true)
    {
        Provider = provider ?? UsageProvider.Claude;
        _settingsStore = settingsStore ?? JsonFileSettingsStore.Default;
        _policy = new WebViewNavigationPolicy(Provider);
        _enableWebView = enableWebView;
        _usageData.WeeklyBlocksPrimary = Provider.WeeklyBlocksPrimary;

        RestoreCachedUsage();

        if (enableAutoRefresh)
        {
            _timer = new DispatcherTimer(DispatcherPriority.Background)
            {
                Interval = TimeSpan.FromSeconds(1)
            };
            _timer.Tick += (_, _) => HandleTimerTick();
            _timer.Start();

            _ = Task.Delay(TimeSpan.FromSeconds(InitialRefreshDelaySeconds)).ContinueWith(_ =>
            {
                var dispatcher = System.Windows.Application.Current?.Dispatcher;
                if (dispatcher is not null && !dispatcher.HasShutdownStarted)
                    dispatcher.BeginInvoke(TriggerRefresh);
            });
        }
    }

    private void RestoreCachedUsage()
    {
        var snapshot = UsageCache.Load(Provider.Id, _settingsStore);
        if (snapshot is null) return;

        _usageData.Percentage = snapshot.Percentage;
        _usageData.ResetTime = snapshot.ResetTime;
        _usageData.IsSessionDisabled = snapshot.IsSessionDisabled ?? false;
        _usageData.WeeklyPercentage = snapshot.WeeklyPercentage;
        _usageData.WeeklyResetTime = snapshot.WeeklyResetTime;
        _usageData.GeminiSharedDescription = snapshot.GeminiSharedDescription;
        _usageData.GeminiThirdPartyDescription = snapshot.GeminiThirdPartyDescription;
        _usageData.GeminiExtraRows = snapshot.GeminiExtraRows ?? [];
        _usageData.SonnetWeeklyPercentage = snapshot.SonnetWeeklyPercentage;
        _usageData.SonnetWeeklyResetTime = snapshot.SonnetWeeklyResetTime;
        _usageData.DesignDailyPercentage = snapshot.DesignDailyPercentage;
        _usageData.DesignDailyResetTime = snapshot.DesignDailyResetTime;
        _usageData.DesignWeeklyPercentage = snapshot.DesignWeeklyPercentage;
        _usageData.DesignWeeklyResetTime = snapshot.DesignWeeklyResetTime;
        _usageData.SonnetWeeklyLabel = snapshot.SonnetWeeklyLabel;
        _usageData.DesignDailyLabel = snapshot.DesignDailyLabel;
        _usageData.DesignWeeklyLabel = snapshot.DesignWeeklyLabel;
        _usageData.CreditsUsed = snapshot.CreditsUsed;
        _usageData.CreditsLimit = snapshot.CreditsLimit;
        _usageData.OnDemandUsedDollars = snapshot.OnDemandUsedDollars;
        _usageData.ExtraUsageUsedDollars = snapshot.ExtraUsageUsedDollars;
        _usageData.ExtraUsageLimitDollars = snapshot.ExtraUsageLimitDollars;
        _usageData.LastUpdated = snapshot.LastUpdated;

        _rawDailyResetTime = snapshot.ResetTime;
        _rawWeeklyResetTime = snapshot.WeeklyResetTime;
        _rawSonnetWeeklyResetTime = snapshot.SonnetWeeklyResetTime;
        _rawDesignDailyResetTime = snapshot.DesignDailyResetTime;
        _rawDesignWeeklyResetTime = snapshot.DesignWeeklyResetTime;
        UpdateResetCountdowns();
    }

    public void SetUsageBrowserOpen(bool open)
    {
        IsUsageBrowserOpen = open;
        CancelPendingHydration();

        if (open)
        {
            InvalidatePendingScrapes();
            try { _backgroundWebView?.CoreWebView2?.Stop(); } catch { }
            IsRefreshing = false;
            RefreshStartTime = null;
        }
        else
        {
            _visibleBrowserCore = null;
            if (!IsRefreshing)
                TriggerRefresh();
        }
    }

    public void RegisterUsageBrowserWebView(CoreWebView2 core)
    {
        if (!IsUsageBrowserOpen) return;
        _visibleBrowserCore = core;
    }

    public void ScheduleVisibleBrowserScrapeAfterHydration(CoreWebView2 core, double delaySeconds = 2.5)
    {
        if (!IsUsageBrowserOpen) return;
        CancelPendingHydration();
        var cts = new CancellationTokenSource();
        _pendingHydrationCts = cts;

        _ = Task.Delay(TimeSpan.FromSeconds(delaySeconds), cts.Token).ContinueWith(t =>
        {
            if (t.IsCanceled) return;
            System.Windows.Application.Current?.Dispatcher.BeginInvoke(() => NoteVisibleBrowserReadyToScrape(core));
        });
    }

    public void NoteVisibleBrowserReadyToScrape(CoreWebView2 core)
    {
        if (IsRefreshPaused || !IsUsageBrowserOpen) return;
        if (!Uri.TryCreate(core.Source, UriKind.Absolute, out var uri)) return;
        if (!Provider.IsUsagePage(uri) && !Provider.CanScrapeUsageFromUrl(uri)) return;

        _visibleBrowserCore = core;
        if (!IsRefreshing)
        {
            InvalidatePendingScrapes();
            IsRefreshing = true;
            RefreshStartTime = DateTimeOffset.UtcNow;
            UsageData.ErrorMessage = null;
            OnStateChanged();
        }
        ScheduleScrape(core);
    }

    public void TriggerRefresh()
    {
        if (IsRefreshPaused || IsRefreshing) return;
        InvalidatePendingScrapes();
        IsRefreshing = true;
        RefreshStartTime = DateTimeOffset.UtcNow;
        UsageData.ErrorMessage = null;
        OnStateChanged();

        if (!_enableWebView && !Provider.ReadsClaudeCodeLogin && !Provider.ReadsGeminiLogin && Provider.Id != UsageProvider.Cursor.Id)
            return;

        if (Provider.Id == UsageProvider.Cursor.Id)
        {
            _ = RefreshCursorAsync();
            return;
        }

        if (!Provider.ReadsGeminiLogin && !Provider.ReadsClaudeCodeLogin && IsUsageBrowserOpen)
        {
            if (BeginRefreshFromVisibleBrowserIfReady()) return;
            IsRefreshing = false;
            RefreshStartTime = null;
            return;
        }

        if (Provider.ReadsGeminiLogin)
        {
            _ = RefreshGeminiAsync();
            return;
        }

        if (!Provider.ReadsClaudeCodeLogin)
        {
            if (!IsUsageBrowserOpen)
                _ = LoadUsagePageInBackgroundAsync();
            else
            {
                IsRefreshing = false;
                RefreshStartTime = null;
            }
            return;
        }

        _ = RefreshClaudeAsync();
    }

    private async Task RefreshCursorAsync()
    {
        var login = await Task.Run(CursorUsageApi.ReadLogin);
        if (login is null)
        {
            if (!IsUsageBrowserOpen && _enableWebView)
            {
                await LoadUsagePageInBackgroundAsync();
            }
            else
            {
                IsRefreshing = false;
                RefreshStartTime = null;
            }
            return;
        }

        var result = await CursorUsageApi.FetchResultAsync(login);
        HandleScrapingResult(result);
    }

    private async Task RefreshGeminiAsync()
    {
        var login = await Task.Run(GeminiUsageApi.ReadLogin);
        IsUsingCliLogin = login is not null;
        if (login is null)
        {
            if (_enableWebView)
                await LoadUsagePageInBackgroundAsync();
            else
                SetError("Run agy in your terminal to sign in.");
            return;
        }

        var result = await GeminiUsageApi.FetchResultAsync(login);
        HandleScrapingResult(result);
    }

    private async Task RefreshClaudeAsync()
    {
        var login = await Task.Run(ClaudeCodeUsageApi.ReadLogin);
        IsUsingCliLogin = login is not null;
        if (login is null)
        {
            _isCheckingClaudeResets = false;
            if (_enableWebView)
                await LoadUsagePageInBackgroundAsync();
            else
                SetError("Click the sign-in icon next to Claude to log in.");
            return;
        }

        var result = await ClaudeCodeUsageApi.FetchResultAsync(login);
        HandleScrapingResult(result);

        if (result.AvailableResets is not null)
        {
            ApplyClaudeResets(result.AvailableResets, result.Resets);
        }
        else if (_enableWebView && !IsUsageBrowserOpen)
        {
            _isCheckingClaudeResets = true;
            await LoadUsagePageInBackgroundAsync();
        }
    }

    private void ApplyClaudeResets(int? availableResets, List<UsageReset>? resets)
    {
        var count = availableResets ?? 0;
        UsageData.AvailableResets = count > 0 ? count : null;
        UsageData.Resets = resets ?? [];
        OnStateChanged();
    }

    private bool BeginRefreshFromVisibleBrowserIfReady()
    {
        if (!IsUsageBrowserOpen || _visibleBrowserCore is null) return false;
        if (!Uri.TryCreate(_visibleBrowserCore.Source, UriKind.Absolute, out var uri)) return false;
        if (!Provider.IsUsagePage(uri) && !Provider.CanScrapeUsageFromUrl(uri)) return false;

        ScheduleScrape(_visibleBrowserCore);
        return true;
    }

    private async Task LoadUsagePageInBackgroundAsync()
    {
        if (!_enableWebView) return;
        try
        {
            var webView = await BackgroundWebViewHost.Shared.GetOrCreateWebViewAsync(Provider);
            _backgroundWebView = webView;
            if (!_backgroundEventsWired)
            {
                WireBackgroundEvents(webView.CoreWebView2);
                _backgroundEventsWired = true;
            }
            webView.CoreWebView2.Navigate(Provider.UsageUri.AbsoluteUri);
        }
        catch (Exception ex)
        {
            HandleNavigationFailure($"WebView2 unavailable: {ex.Message}");
        }
    }

    private void WireBackgroundEvents(CoreWebView2 core)
    {
        core.NavigationStarting += (_, args) =>
        {
            if (!Uri.TryCreate(args.Uri, UriKind.Absolute, out var uri) || !_policy.IsAllowedBackgroundNavigation(uri))
            {
                args.Cancel = true;
                return;
            }
            InvalidatePendingScrapes();
        };

        core.NewWindowRequested += (_, args) =>
        {
            args.Handled = true;
        };

        core.NavigationCompleted += (_, args) =>
        {
            if (!args.IsSuccess)
            {
                if (args.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled)
                    HandleNavigationFailure($"Load failed ({args.WebErrorStatus})");
                return;
            }
            HandleBackgroundNavigationFinished(core);
        };
    }

    private void HandleNavigationFailure(string message)
    {
        if (IsUsingCliLogin)
        {
            if (_isCheckingClaudeResets)
                FinishClaudeResetsCheck(null);
            return;
        }
        SetError(message);
    }

    private void HandleBackgroundNavigationFinished(CoreWebView2 core)
    {
        if (!Uri.TryCreate(core.Source, UriKind.Absolute, out var url)) return;

        if (IsUsingCliLogin)
        {
            if (_isCheckingClaudeResets)
                HandleResetsCheckNavigation(core, url);
            return;
        }

        var urlString = url.AbsoluteUri.ToLowerInvariant();
        if (Provider.IsLoginPage(urlString))
        {
            DebugInfo = NavigationDiagnostic("loginPage", urlString);
            SetLoggedOut();
            SetError($"Click the sign-in icon next to {Provider.DisplayName} to log in.");
            return;
        }

        if (Provider.IsUsagePage(url) || Provider.CanScrapeUsageFromUrl(url))
        {
            ScheduleScrape(core);
            return;
        }

        if (urlString.Contains("/callback"))
        {
            DebugInfo = NavigationDiagnostic("oauthCallback", urlString);
            ScheduleUsagePageReload(core, 1.5);
            return;
        }

        if (Provider.IsOAuthHandshakeUrl(url))
        {
            DebugInfo = NavigationDiagnostic("oauthHandshake", urlString);
            SetLoggedOut();
            SetError($"Click the sign-in icon next to {Provider.DisplayName} to log in.");
            return;
        }

        if (Provider.IsPrimaryHost(url.Host) && !urlString.Contains("/oauth") && !urlString.Contains("/callback"))
        {
            DebugInfo = NavigationDiagnostic("redirectingToUsage", urlString);
            core.Navigate(Provider.UsageUri.AbsoluteUri);
            return;
        }

        DebugInfo = NavigationDiagnostic("unhandled", urlString);
        SetError($"Couldn't load {Provider.DisplayName} usage. Will retry automatically.");
    }

    private void HandleResetsCheckNavigation(CoreWebView2 core, Uri url)
    {
        if (!_policy.ShouldRunResetsCheck(url))
        {
            FinishClaudeResetsCheck(null);
            return;
        }

        _ = Task.Run(async () =>
        {
            await Task.Delay(TimeSpan.FromSeconds(ScrapeDelaySeconds));
            var dispatcher = System.Windows.Application.Current?.Dispatcher;
            if (dispatcher is null || dispatcher.HasShutdownStarted) return;

            await dispatcher.InvokeAsync(async () =>
            {
                if (!Uri.TryCreate(core.Source, UriKind.Absolute, out var currentUrl) || !_policy.ShouldRunResetsCheck(currentUrl))
                {
                    FinishClaudeResetsCheck(null);
                    return;
                }
                try
                {
                    var el = await WebViewEnvironmentManager.ExecuteAsyncJavaScriptAsync(
                        core, Provider, ScrapingScripts.ClaudeResets, TimeSpan.FromSeconds(15));
                    FinishClaudeResetsCheck(el);
                }
                catch
                {
                    FinishClaudeResetsCheck(null);
                }
            });
        });
    }

    private void FinishClaudeResetsCheck(JsonElement? element)
    {
        _isCheckingClaudeResets = false;
        if (element is JsonElement el && el.ValueKind == JsonValueKind.Object)
        {
            int? count = el.TryGetProperty("availableResets", out var cEl) && cEl.ValueKind == JsonValueKind.Number && cEl.TryGetInt32(out var c) ? c : null;
            var resets = el.TryGetProperty("resets", out var rEl) ? UsageReset.ListFromJson(rEl) : [];
            var dbg = el.TryGetProperty("debug", out var dEl) && dEl.ValueKind == JsonValueKind.String ? dEl.GetString() : "ok";
            ApplyClaudeResets(count, resets);
            DebugInfo += $"\n\nclaudeResets: {dbg}";
        }
        else
        {
            ApplyClaudeResets(0, []);
            DebugInfo += "\n\nclaudeResets: no usage page";
        }
    }

    private void ScheduleScrape(CoreWebView2 core)
    {
        CancelPendingScrape();
        var generation = _scrapeGeneration;
        var cts = new CancellationTokenSource();
        _pendingScrapeCts = cts;

        _ = Task.Delay(TimeSpan.FromSeconds(ScrapeDelaySeconds), cts.Token).ContinueWith(t =>
        {
            if (t.IsCanceled) return;
            var dispatcher = System.Windows.Application.Current?.Dispatcher;
            if (dispatcher is not null && !dispatcher.HasShutdownStarted)
                dispatcher.BeginInvoke(() => _ = ScrapeUsageAsync(core, generation, cts.Token));
        });
    }

    private void ScheduleUsagePageReload(CoreWebView2 core, double delaySeconds)
    {
        CancelPendingScrape();
        var generation = _scrapeGeneration;
        var cts = new CancellationTokenSource();
        _pendingScrapeCts = cts;

        _ = Task.Delay(TimeSpan.FromSeconds(delaySeconds), cts.Token).ContinueWith(t =>
        {
            if (t.IsCanceled) return;
            var dispatcher = System.Windows.Application.Current?.Dispatcher;
            if (dispatcher is not null && !dispatcher.HasShutdownStarted)
            {
                dispatcher.BeginInvoke(() =>
                {
                    if (generation == _scrapeGeneration && core == _backgroundWebView?.CoreWebView2)
                        core.Navigate(Provider.UsageUri.AbsoluteUri);
                });
            }
        });
    }

    private async Task ScrapeUsageAsync(CoreWebView2 core, int generation, CancellationToken ct)
    {
        if (generation != _scrapeGeneration || !IsScrapeWebView(core)) return;
        if (!Uri.TryCreate(core.Source, UriKind.Absolute, out var sourceUri)) return;
        if (!Provider.IsUsagePage(sourceUri) && !Provider.CanScrapeUsageFromUrl(sourceUri)) return;

        try
        {
            var json = await WebViewEnvironmentManager.ExecuteAsyncJavaScriptAsync(
                core, Provider, Provider.ScrapingScript, TimeSpan.FromSeconds(25), ct);

            if (generation != _scrapeGeneration || !IsScrapeWebView(core)) return;

            if (json is null)
            {
                SetError("Invalid response format");
                return;
            }

            HandleScrapingResult(ScrapedUsageResult.FromJsonElement(json.Value));
        }
        catch (OperationCanceledException)
        {
            // Stale or superseded scrape.
        }
        catch (Exception ex)
        {
            if (generation != _scrapeGeneration) return;
            DebugInfo = JsonSerializer.Serialize(new
            {
                provider = Provider.Id,
                error = ex.Message,
                url = sourceUri.AbsoluteUri
            }, new JsonSerializerOptions { WriteIndented = true });
            SetError($"Script error: {ex.Message}");
        }
    }

    private bool IsScrapeWebView(CoreWebView2 core) =>
        core == _backgroundWebView?.CoreWebView2 || (IsUsageBrowserOpen && core == _visibleBrowserCore);

    internal void HandleScrapingResult(ScrapedUsageResult result)
    {
        DebugInfo = result.Debug;
        if (!result.Success)
        {
            SetError(result.Error ?? "Failed to parse usage");
            return;
        }
        ApplyScrapedData(result);
    }

    private void ApplyScrapedData(ScrapedUsageResult data)
    {
        _usageData.Percentage = data.Percentage;
        _usageData.ResetTime = data.ResetTime;
        _usageData.IsSessionDisabled = data.IsSessionDisabled;
        _usageData.WeeklyPercentage = data.WeeklyPercentage;
        _usageData.WeeklyResetTime = data.WeeklyResetTime;
        _usageData.GeminiSharedDescription = data.GeminiSharedDescription;
        _usageData.GeminiThirdPartyDescription = data.GeminiThirdPartyDescription;
        _usageData.GeminiExtraRows = data.GeminiExtraRows;
        _usageData.SonnetWeeklyPercentage = data.SonnetWeeklyPercentage;
        _usageData.SonnetWeeklyResetTime = data.SonnetWeeklyResetTime;
        _usageData.DesignDailyPercentage = data.DesignDailyPercentage;
        _usageData.DesignDailyResetTime = data.DesignDailyResetTime;
        _usageData.DesignWeeklyPercentage = data.DesignWeeklyPercentage;
        _usageData.DesignWeeklyResetTime = data.DesignWeeklyResetTime;
        _usageData.SonnetWeeklyLabel = data.SonnetWeeklyLabel;
        _usageData.DesignDailyLabel = data.DesignDailyLabel;
        _usageData.DesignWeeklyLabel = data.DesignWeeklyLabel;
        _usageData.Email = data.Email;
        _usageData.OrganizationName = data.OrganizationName;
        _usageData.PlanName = data.PlanName;
        _usageData.CreditsUsed = data.CreditsUsed;
        _usageData.CreditsLimit = data.CreditsLimit;
        _usageData.OnDemandUsedDollars = data.OnDemandUsed;
        _usageData.ExtraUsageUsedDollars = data.ExtraUsageUsed;
        _usageData.ExtraUsageLimitDollars = data.ExtraUsageLimit;

        if (!IsUsingCliLogin)
        {
            _usageData.AvailableResets = data.AvailableResets;
            _usageData.Resets = data.Resets;
        }

        _usageData.LastUpdated = DateTimeOffset.UtcNow;
        _usageData.IsLoggedIn = true;
        _usageData.ErrorMessage = null;

        UsageCache.Save(new UsageSnapshot
        {
            Percentage = data.Percentage,
            ResetTime = data.ResetTime,
            WeeklyPercentage = data.WeeklyPercentage,
            WeeklyResetTime = data.WeeklyResetTime,
            SonnetWeeklyPercentage = data.SonnetWeeklyPercentage,
            SonnetWeeklyResetTime = data.SonnetWeeklyResetTime,
            DesignDailyPercentage = data.DesignDailyPercentage,
            DesignDailyResetTime = data.DesignDailyResetTime,
            DesignWeeklyPercentage = data.DesignWeeklyPercentage,
            DesignWeeklyResetTime = data.DesignWeeklyResetTime,
            SonnetWeeklyLabel = data.SonnetWeeklyLabel,
            DesignDailyLabel = data.DesignDailyLabel,
            DesignWeeklyLabel = data.DesignWeeklyLabel,
            CreditsUsed = data.CreditsUsed,
            CreditsLimit = data.CreditsLimit,
            OnDemandUsedDollars = data.OnDemandUsed,
            LastUpdated = _usageData.LastUpdated,
            IsSessionDisabled = data.IsSessionDisabled,
            GeminiSharedDescription = data.GeminiSharedDescription,
            GeminiThirdPartyDescription = data.GeminiThirdPartyDescription,
            GeminiExtraRows = data.GeminiExtraRows,
            ExtraUsageUsedDollars = data.ExtraUsageUsed,
            ExtraUsageLimitDollars = data.ExtraUsageLimit
        }, Provider.Id, _settingsStore);

        _rawDailyResetTime = data.ResetTime;
        _rawWeeklyResetTime = data.WeeklyResetTime;
        _rawSonnetWeeklyResetTime = data.SonnetWeeklyResetTime;
        _rawDesignDailyResetTime = data.DesignDailyResetTime;
        _rawDesignWeeklyResetTime = data.DesignWeeklyResetTime;
        UpdateResetCountdowns();

        IsRefreshing = false;
        RefreshStartTime = null;
        ResetCountdown();
        OnStateChanged();

        CompletedRefreshes++;
        if (CacheMaintenance.ShouldPurge(CompletedRefreshes))
            _ = WebViewEnvironmentManager.PurgeHttpCacheAsync(_backgroundWebView?.CoreWebView2);
    }

    public async Task LogoutAsync()
    {
        await WebViewEnvironmentManager.ClearAllProviderDataAsync(_backgroundWebView?.CoreWebView2, Provider);
        ResetToLoggedOut();
    }

    public async Task ClearCacheAsync()
    {
        await WebViewEnvironmentManager.ClearAllProviderDataAsync(_backgroundWebView?.CoreWebView2, Provider);
        ResetToLoggedOut();
        DestroyBackgroundWebView();
    }

    public void SetError(string message)
    {
        _usageData.ErrorMessage = message;
        IsRefreshing = false;
        RefreshStartTime = null;
        ResetCountdown();
        OnStateChanged();
    }

    public void SetLoggedOut()
    {
        _usageData.IsLoggedIn = false;
        _usageData.Percentage = null;
        IsRefreshing = false;
        RefreshStartTime = null;
        ResetCountdown();
        OnStateChanged();
    }

    public void ResetCountdown()
    {
        Countdown = CurrentRefreshIntervalSeconds;
    }

    public void CheckForRefreshTimeout(DateTimeOffset? currentDate = null)
    {
        if (RefreshStartTime is null) return;
        var now = currentDate ?? DateTimeOffset.UtcNow;
        if ((now - RefreshStartTime.Value).TotalSeconds > RefreshTimeoutSeconds)
            RecoverFromStuckRefresh();
    }

    public void RecoverFromStuckRefresh()
    {
        InvalidatePendingScrapes();
        RefreshStartTime = null;
        IsRefreshing = false;
        DestroyBackgroundWebView();
        SetError("Refresh timed out. Will retry automatically.");
    }

    public string? ExtraRowCountdown(GeminiExtraRow row) =>
        row.Window == "5h"
            ? DailyCountdownCalculator.Calculate(row.ResetTime)
            : WeeklyCountdownCalculator.Calculate(row.ResetTime);

    private void HandleTimerTick()
    {
        if (IsRefreshPaused) return;
        UpdateResetCountdowns();
        if (IsUsageBrowserOpen) return;

        if (IsRefreshing)
        {
            CheckForRefreshTimeout();
            return;
        }

        if (Countdown > 0)
            Countdown--;
        else
            TriggerRefresh();
    }

    private void UpdateResetCountdowns()
    {
        DailyResetCountdown = DailyCountdownCalculator.Calculate(_rawDailyResetTime);
        WeeklyResetCountdown = WeeklyCountdownCalculator.Calculate(_rawWeeklyResetTime);
        SonnetWeeklyResetCountdown = WeeklyCountdownCalculator.Calculate(_rawSonnetWeeklyResetTime);
        DesignDailyResetCountdown = DailyCountdownCalculator.Calculate(_rawDesignDailyResetTime);
        DesignWeeklyResetCountdown = WeeklyCountdownCalculator.Calculate(_rawDesignWeeklyResetTime);
    }

    private void ResetToLoggedOut()
    {
        InvalidatePendingScrapes();
        _usageData = new UsageData { WeeklyBlocksPrimary = Provider.WeeklyBlocksPrimary };
        DailyResetCountdown = null;
        WeeklyResetCountdown = null;
        SonnetWeeklyResetCountdown = null;
        DesignDailyResetCountdown = null;
        DesignWeeklyResetCountdown = null;
        _rawDailyResetTime = null;
        _rawWeeklyResetTime = null;
        _rawSonnetWeeklyResetTime = null;
        _rawDesignDailyResetTime = null;
        _rawDesignWeeklyResetTime = null;
        UsageCache.Clear(Provider.Id, _settingsStore);
        SetLoggedOut();
        _usageData.ErrorMessage = $"Logged out. Click the sign-in icon next to {Provider.DisplayName} to sign in.";
        OnStateChanged();
    }

    private void InvalidatePendingScrapes()
    {
        CancelPendingScrape();
        _scrapeGeneration++;
    }

    private void CancelPendingScrape()
    {
        try { _pendingScrapeCts?.Cancel(); } catch { }
        _pendingScrapeCts?.Dispose();
        _pendingScrapeCts = null;
    }

    private void CancelPendingHydration()
    {
        try { _pendingHydrationCts?.Cancel(); } catch { }
        _pendingHydrationCts?.Dispose();
        _pendingHydrationCts = null;
    }

    private void DestroyBackgroundWebView()
    {
        if (_backgroundWebView is null) return;
        _backgroundWebView = null;
        _backgroundEventsWired = false;
        if (_enableWebView)
            BackgroundWebViewHost.Shared.DestroyWebView(Provider.Id);
    }

    private string NavigationDiagnostic(string state, string url) =>
        JsonSerializer.Serialize(new
        {
            provider = Provider.Id,
            navigationState = state,
            finalURL = url,
            expectedUsageFragment = Provider.UsagePathFragment,
            primaryHost = Provider.PrimaryHost
        }, new JsonSerializerOptions { WriteIndented = true });

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    private void OnStateChanged([CallerMemberName] string? name = null)
    {
        OnPropertyChanged(name);
        StateChanged?.Invoke();
    }

    public void Dispose()
    {
        _timer?.Stop();
        CancelPendingScrape();
        CancelPendingHydration();
    }
}
