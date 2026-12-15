using System.Windows;
using System.Windows.Media;
using LlmUsageWin.Models;
using LlmUsageWin.Services;
using Drawing = System.Drawing;
using WinForms = System.Windows.Forms;

namespace LlmUsageWin.Views;

/// <summary>
/// Owns the Windows system tray NotifyIcon, dynamic percentage badge icon,
/// right-click quick menu, and positioning of the TrayPopoverWindow near the taskbar.
/// </summary>
public sealed class TrayController : IDisposable
{
    private WinForms.NotifyIcon? _notifyIcon;
    private Drawing.Icon? _currentIcon;
    private UsageProviders? _providers;
    private UpdateService? _updateService;
    private WindowManager? _windowManager;
    private TrayPopoverWindow? _popover;
    private string? _lastIconKey;
    private bool _disposed;

    public void Initialize()
    {
        // 1. Show the tray icon immediately with placeholder "--" before starting providers.
        _currentIcon = TrayIconRenderer.CreateBadgeIcon("--", null, AppConfig.Shared);
        _notifyIcon = new WinForms.NotifyIcon
        {
            Icon = _currentIcon,
            Text = "LLM Usage",
            Visible = true,
            ContextMenuStrip = BuildContextMenu()
        };
        _notifyIcon.MouseUp += OnTrayMouseUp;

        // 2. Initialize providers, update service, window manager, and flyout.
        _providers = new UsageProviders();
        _updateService = new UpdateService();
        _windowManager = new WindowManager();
        _popover = new TrayPopoverWindow(
            _providers,
            _updateService,
            _windowManager,
            () => _ = CheckForUpdatesInteractiveAsync(),
            QuitApplication);

        _providers.StateChanged += () =>
        {
            Application.Current?.Dispatcher.BeginInvoke(UpdateTrayIconAndTooltip);
        };
        AppConfig.Shared.PropertyChanged += (_, _) =>
        {
            _lastIconKey = null;
            Application.Current?.Dispatcher.BeginInvoke(UpdateTrayIconAndTooltip);
        };

        UpdateTrayIconAndTooltip();

        if (AppConfig.Shared.AutoCheckUpdates)
            _ = CheckForUpdatesSilentlyAsync();
    }

    private WinForms.ContextMenuStrip BuildContextMenu()
    {
        var menu = new WinForms.ContextMenuStrip
        {
            ShowImageMargin = false,
            Font = new Drawing.Font("Segoe UI", 9.5f),
            Padding = new WinForms.Padding(4)
        };
        ApplyContextMenuTheme(menu);

        menu.Items.Add("Show Usage", null, (_, _) => TogglePopover());
        menu.Items.Add("Refresh All", null, (_, _) => _providers?.RefreshAll());
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add("Model Price Cheat Sheet…", null, (_, _) => _windowManager?.ShowModelPriceCheatSheet());
        menu.Items.Add("Settings…", null, (_, _) => _windowManager?.ShowSettings());
        menu.Items.Add("Check for Updates…", null, (_, _) => _ = CheckForUpdatesInteractiveAsync());
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add("About", null, (_, _) => _windowManager?.ShowAbout());
        menu.Items.Add("Quit", null, (_, _) => QuitApplication());
        menu.Opening += (_, _) => ApplyContextMenuTheme(menu);
        return menu;
    }

    private static void ApplyContextMenuTheme(WinForms.ContextMenuStrip menu)
    {
        var dark = ThemeHelper.IsDarkModeActive();
        var bg = dark ? Drawing.Color.FromArgb(24, 27, 35) : Drawing.Color.FromArgb(250, 251, 253);
        var fg = dark ? Drawing.Color.FromArgb(241, 245, 249) : Drawing.Color.FromArgb(15, 23, 42);
        var hover = dark ? Drawing.Color.FromArgb(39, 45, 59) : Drawing.Color.FromArgb(226, 232, 240);
        var border = dark ? Drawing.Color.FromArgb(51, 59, 77) : Drawing.Color.FromArgb(203, 213, 225);

        menu.BackColor = bg;
        menu.ForeColor = fg;
        menu.Renderer = new WinForms.ToolStripProfessionalRenderer(new TrayMenuColorTable(bg, hover, border));
        foreach (WinForms.ToolStripItem item in menu.Items)
            item.ForeColor = fg;
    }

    private sealed class TrayMenuColorTable(Drawing.Color bg, Drawing.Color hover, Drawing.Color border) : WinForms.ProfessionalColorTable
    {
        public override Drawing.Color MenuItemSelected => hover;
        public override Drawing.Color MenuItemSelectedGradientBegin => hover;
        public override Drawing.Color MenuItemSelectedGradientEnd => hover;
        public override Drawing.Color MenuItemBorder => Drawing.Color.Transparent;
        public override Drawing.Color MenuBorder => border;
        public override Drawing.Color ToolStripDropDownBackground => bg;
        public override Drawing.Color SeparatorDark => border;
        public override Drawing.Color SeparatorLight => bg;
    }

    private void OnTrayMouseUp(object? sender, WinForms.MouseEventArgs e)
    {
        if (e.Button == WinForms.MouseButtons.Left)
            TogglePopover();
    }

    private void TogglePopover()
    {
        if (_popover is null) return;

        if (_popover.IsVisible || _popover.WasJustDismissed)
        {
            _popover.Hide();
            return;
        }

        _popover.RefreshNow();
        PositionPopoverNearTray(_popover);
        _popover.Show();
        _popover.Activate();
    }

    private static void PositionPopoverNearTray(Window popover)
    {
        var cursorPx = WinForms.Control.MousePosition;
        var screen = WinForms.Screen.FromPoint(cursorPx);
        var workAreaPx = screen.WorkingArea;

        // Measure desired height before showing so bottom-right anchoring is exact.
        popover.Measure(new Size(popover.Width, 720));
        var popW = popover.Width;
        var popH = Math.Min(popover.DesiredSize.Height > 0 ? popover.DesiredSize.Height : 480, 720);

        var dpiScaleX = 1.0;
        var dpiScaleY = 1.0;
        var source = PresentationSource.FromVisual(popover);
        if (source?.CompositionTarget is not null)
        {
            dpiScaleX = source.CompositionTarget.TransformToDevice.M11;
            dpiScaleY = source.CompositionTarget.TransformToDevice.M22;
        }
        else
        {
            var dpi = VisualTreeHelper.GetDpi(popover);
            dpiScaleX = dpi.DpiScaleX;
            dpiScaleY = dpi.DpiScaleY;
        }

        var workLeft = workAreaPx.Left / dpiScaleX;
        var workTop = workAreaPx.Top / dpiScaleY;
        var workRight = workAreaPx.Right / dpiScaleX;
        var workBottom = workAreaPx.Bottom / dpiScaleY;
        var cursorX = cursorPx.X / dpiScaleX;

        var left = cursorX - popW / 2.0;
        left = Math.Max(workLeft + 6, Math.Min(left, workRight - popW - 6));

        var top = workBottom - popH - 6;
        if (top < workTop + 6)
            top = workTop + 6;

        popover.Left = left;
        popover.Top = top;
    }

    private void UpdateTrayIconAndTooltip()
    {
        if (_notifyIcon is null || _providers is null) return;

        _notifyIcon.Text = _providers.BuildTooltipText(127);

        var selected = _providers.SelectedService;
        var display = selected is not null ? _providers.TrayDisplayFor(selected) : "--";
        var numericPct = selected is not null ? _providers.TrayNumericPercentageFor(selected) : null;
        var severity = AppConfig.Shared.SeverityForPercentage(numericPct);

        var key = $"{display}|{severity}";
        if (key == _lastIconKey) return;
        _lastIconKey = key;

        var nextIcon = TrayIconRenderer.CreateBadgeIcon(display, numericPct, AppConfig.Shared);
        var oldIcon = _currentIcon;
        _currentIcon = nextIcon;
        _notifyIcon.Icon = nextIcon;
        oldIcon?.Dispose();
    }

    private async Task CheckForUpdatesInteractiveAsync()
    {
        if (_updateService is null) return;
        var result = await _updateService.CheckForUpdatesAsync();
        if (result.ErrorMessage is not null)
        {
            MessageBox.Show(result.ErrorMessage, "Check for Updates", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (result.UpdateAvailable && result.ReleaseUrl is not null)
        {
            var answer = MessageBox.Show(
                $"A new version (v{result.LatestVersion}) is available. You are running v{result.CurrentVersion}.\n\nOpen the GitHub release page to download?",
                "Update Available",
                MessageBoxButton.YesNo,
                MessageBoxImage.Information);
            if (answer == MessageBoxResult.Yes)
                WindowManager.OpenExternalUrl(result.ReleaseUrl);
        }
        else
        {
            MessageBox.Show(
                $"You're up to date (v{result.CurrentVersion}).",
                "Check for Updates",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
    }

    private async Task CheckForUpdatesSilentlyAsync()
    {
        if (_updateService is null || _notifyIcon is null) return;
        await Task.Delay(TimeSpan.FromSeconds(8));
        var result = await _updateService.CheckForUpdatesAsync();
        if (result.UpdateAvailable && result.LatestVersion is not null)
        {
            _notifyIcon.BalloonTipTitle = "LLM Usage Update Available";
            _notifyIcon.BalloonTipText = $"Version v{result.LatestVersion} is available on GitHub.";
            _notifyIcon.ShowBalloonTip(5000);
        }
    }

    private void QuitApplication()
    {
        Dispose();
        Application.Current?.Shutdown(0);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        try { _popover?.Close(); } catch { }
        _windowManager?.CloseAll();
        _providers?.Dispose();

        if (_notifyIcon is not null)
        {
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
            _notifyIcon = null;
        }

        _currentIcon?.Dispose();
        _currentIcon = null;
    }
}
