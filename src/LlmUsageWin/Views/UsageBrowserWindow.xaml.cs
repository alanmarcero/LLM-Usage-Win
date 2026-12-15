using System.Security.Cryptography.X509Certificates;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using LlmUsageWin.Models;
using LlmUsageWin.Services;
using Microsoft.Web.WebView2.Core;

namespace LlmUsageWin.Views;

public partial class UsageBrowserWindow : Window
{
    private readonly UsageProvider _provider;
    private readonly UsageService _service;
    private readonly WebViewNavigationPolicy _policy;
    private X509Certificate2? _leafCert;
    private X509Certificate2? _issuerCert;

    public UsageBrowserWindow(UsageProvider provider, UsageService service)
    {
        InitializeComponent();
        _provider = provider;
        _service = service;
        _policy = new WebViewNavigationPolicy(provider);

        Title = $"{provider.DisplayName} Usage";
        HeaderTitleText.Text = $"{provider.DisplayName} Usage";
        ProviderGlyphText.Text = provider.BadgeGlyph;
        AddressTextBox.Text = provider.UsageUri.AbsoluteUri;

        ThemeHelper.ApplyWindowChrome(this);
        ApplyTheme();

        _service.StateChanged += OnServiceStateChanged;
        Loaded += OnWindowLoaded;
        Closed += OnWindowClosed;
    }

    private void ApplyTheme()
    {
        var p = ThemeHelper.CurrentPalette();
        Background = p.WindowBackground;
        ToolbarPanel.Background = p.HeaderBackground;
        AddressBarPanel.Background = p.CardBackground;
        Divider1.Background = p.DividerBrush;
        Divider2.Background = p.DividerBrush;

        ProviderGlyphBadge.Background = p.AccentFillBrush;
        ProviderGlyphText.Foreground = p.AccentBrush;
        HeaderTitleText.Foreground = p.TextPrimary;
        RefreshingBadge.Foreground = p.TextSecondary;
        AddressTextBox.Foreground = p.TextPrimary;

        foreach (var btn in new[] { BackButton, ForwardButton, ReloadButton, CertButton, ViewFullCertButton })
        {
            btn.Background = p.CardBackground;
            btn.Foreground = p.TextPrimary;
            btn.BorderBrush = p.BorderBrush;
        }
        DoneButton.Background = p.AccentFillBrush;
        DoneButton.Foreground = p.AccentBrush;
        DoneButton.BorderBrush = p.AccentBrush;

        CertSubjectInlineText.Foreground = p.TextSecondary;
        CertPopupBorder.Background = p.CardBackground;
        CertPopupBorder.BorderBrush = p.BorderBrush;
        CertPopupHeader.Foreground = p.TextPrimary;
        CertPopupDivider.Background = p.DividerBrush;
        CertHostCaption.Foreground = p.TextSecondary;
        CertSubjectCaption.Foreground = p.TextSecondary;
        CertIssuerCaption.Foreground = p.TextSecondary;
        CertHostValue.Foreground = p.TextPrimary;
        CertSubjectValue.Foreground = p.TextPrimary;
        CertIssuerValue.Foreground = p.TextPrimary;
        CertPendingNote.Foreground = p.TextSecondary;
        WebViewErrorText.Foreground = p.WarningTextBrush;
    }

    private async void OnWindowLoaded(object sender, RoutedEventArgs e)
    {
        _service.SetUsageBrowserOpen(true);
        UpdateRefreshingIndicator();

        try
        {
            var env = await WebViewEnvironmentManager.Shared.GetOrCreateEnvironmentAsync(_provider);
            await Browser.EnsureCoreWebView2Async(env);

            var core = Browser.CoreWebView2;
            core.NavigationStarting += OnNavigationStarting;
            core.FrameNavigationStarting += OnFrameNavigationStarting;
            core.NewWindowRequested += OnNewWindowRequested;
            core.SourceChanged += OnSourceChanged;
            core.HistoryChanged += (_, _) => UpdateNavigationButtons();
            core.NavigationCompleted += OnNavigationCompleted;

            _service.RegisterUsageBrowserWebView(core);
            core.Navigate(_provider.UsageUri.AbsoluteUri);
        }
        catch (Exception ex)
        {
            Browser.Visibility = Visibility.Collapsed;
            WebViewErrorText.Text = $"Microsoft Edge WebView2 Runtime could not start: {ex.Message}";
            WebViewErrorText.Visibility = Visibility.Visible;
        }
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        _service.StateChanged -= OnServiceStateChanged;
        _service.SetUsageBrowserOpen(false);
        DisposeCertificates();
        try { Browser.Dispose(); } catch { }
    }

    private void OnServiceStateChanged()
    {
        Dispatcher.BeginInvoke(UpdateRefreshingIndicator);
    }

    private void UpdateRefreshingIndicator()
    {
        RefreshingBadge.Visibility = _service.IsRefreshing ? Visibility.Visible : Visibility.Collapsed;
        ReloadButton.IsEnabled = !_service.IsRefreshing;
    }

    private void OnNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
    {
        if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri))
        {
            e.Cancel = true;
            return;
        }

        if (_policy.OpensInBrowser(uri))
        {
            WindowManager.OpenExternalUrl(uri.AbsoluteUri);
            e.Cancel = true;
            return;
        }

        if (!_policy.IsAllowedVisibleNavigation(uri, isTopLevel: true))
        {
            e.Cancel = true;
            return;
        }
    }

    private void OnFrameNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
    {
        if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri)
            || !_policy.IsAllowedVisibleNavigation(uri, isTopLevel: false))
        {
            e.Cancel = true;
        }
    }

    private void OnNewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs e)
    {
        e.Handled = true;
        if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri)) return;

        if (_policy.OpensInBrowser(uri))
        {
            WindowManager.OpenExternalUrl(uri.AbsoluteUri);
            return;
        }

        if (_policy.IsAllowedVisibleTopLevelUrl(uri))
            Browser.CoreWebView2?.Navigate(uri.AbsoluteUri);
    }

    private void OnSourceChanged(object? sender, CoreWebView2SourceChangedEventArgs e)
    {
        if (Browser.CoreWebView2 is null) return;
        AddressTextBox.Text = Browser.CoreWebView2.Source;
        _service.RegisterUsageBrowserWebView(Browser.CoreWebView2);
        UpdateNavigationButtons();
    }

    private async void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        if (Browser.CoreWebView2 is null) return;
        var core = Browser.CoreWebView2;
        AddressTextBox.Text = core.Source;
        UpdateNavigationButtons();
        _service.RegisterUsageBrowserWebView(core);

        if (Uri.TryCreate(core.Source, UriKind.Absolute, out var uri))
        {
            await RefreshCertificateAsync(core, uri);

            if (e.IsSuccess && _provider.IsUsagePage(uri))
                _service.ScheduleVisibleBrowserScrapeAfterHydration(core);
        }
    }

    private async Task RefreshCertificateAsync(CoreWebView2 core, Uri uri)
    {
        var isHttps = string.Equals(uri.Scheme, "https", StringComparison.OrdinalIgnoreCase);
        LockIconText.Text = isHttps ? "🔒" : "⚠";
        LockIconText.Foreground = isHttps
            ? new SolidColorBrush(Color.FromRgb(0x22, 0xC5, 0x5E))
            : new SolidColorBrush(Color.FromRgb(0xF9, 0x73, 0x16));
        CertPopupLock.Text = LockIconText.Text;
        CertPopupLock.Foreground = LockIconText.Foreground;
        CertPopupHeader.Text = isHttps ? "Connection is secure (HTTPS)" : "Connection security warning";
        CertHostValue.Text = uri.Host;

        DisposeCertificates();
        var certs = await WebViewEnvironmentManager.GetOriginCertificatesAsync(core, uri);
        if (certs.Length > 0)
        {
            _leafCert = certs[0];
            _issuerCert = certs.Length > 1 ? certs[1] : null;
            for (int i = 2; i < certs.Length; i++) certs[i].Dispose();

            var subj = _leafCert.GetNameInfo(X509NameType.SimpleName, forIssuer: false);
            var issuer = _issuerCert?.GetNameInfo(X509NameType.SimpleName, forIssuer: false)
                ?? _leafCert.GetNameInfo(X509NameType.SimpleName, forIssuer: true);

            CertSubjectInlineText.Text = subj;
            CertSubjectValue.Text = subj;
            CertIssuerValue.Text = issuer;
            CertPendingNote.Visibility = Visibility.Collapsed;
            ViewFullCertButton.Visibility = Visibility.Visible;
        }
        else
        {
            CertSubjectInlineText.Text = isHttps ? uri.Host : string.Empty;
            CertSubjectValue.Text = "—";
            CertIssuerValue.Text = "—";
            CertPendingNote.Visibility = Visibility.Visible;
            ViewFullCertButton.Visibility = Visibility.Collapsed;
        }
    }

    private void UpdateNavigationButtons()
    {
        if (Browser.CoreWebView2 is null) return;
        BackButton.IsEnabled = Browser.CoreWebView2.CanGoBack;
        ForwardButton.IsEnabled = Browser.CoreWebView2.CanGoForward;
    }

    private void OnBackClick(object sender, RoutedEventArgs e) => Browser.CoreWebView2?.GoBack();
    private void OnForwardClick(object sender, RoutedEventArgs e) => Browser.CoreWebView2?.GoForward();

    private void OnReloadClick(object sender, RoutedEventArgs e)
    {
        Browser.CoreWebView2?.Reload();
        _service.TriggerRefresh();
    }

    private void OnDoneClick(object sender, RoutedEventArgs e) => Close();

    private void OnCertButtonClick(object sender, RoutedEventArgs e)
    {
        CertPopup.IsOpen = !CertPopup.IsOpen;
    }

    private void OnViewFullCertClick(object sender, RoutedEventArgs e)
    {
        CertPopup.IsOpen = false;
        if (_leafCert is null) return;
        var hwnd = new WindowInteropHelper(this).Handle;
        X509Certificate2UI.DisplayCertificate(_leafCert, hwnd);
    }

    private void DisposeCertificates()
    {
        _leafCert?.Dispose();
        _leafCert = null;
        _issuerCert?.Dispose();
        _issuerCert = null;
    }
}
