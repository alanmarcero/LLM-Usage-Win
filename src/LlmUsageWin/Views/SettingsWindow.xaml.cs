using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using LlmUsageWin.Models;
using LlmUsageWin.Services;

namespace LlmUsageWin.Views;

public partial class SettingsWindow : Window
{
    private readonly AppConfig _config = AppConfig.Shared;
    private bool _initializing = true;

    public SettingsWindow()
    {
        InitializeComponent();
        ThemeHelper.ApplyWindowChrome(this);

        LaunchAtStartupCheck.IsChecked = AppConfig.IsLaunchAtStartupEnabled();
        AutoUpdateCheck.IsChecked = _config.AutoCheckUpdates;
        _initializing = false;

        ApplyTheme();
        RefreshLabelsAndPreviews();
    }

    public void ApplyTheme()
    {
        var p = ThemeHelper.CurrentPalette();
        ThemeHelper.ApplyToResources(Resources, p);
        ThemeHelper.ApplyWindowChrome(this);

        Background = p.WindowBackground;

        ThresholdSectionTitle.Foreground = p.TextTertiary;
        AppearanceSectionTitle.Foreground = p.TextTertiary;
        WindowsSectionTitle.Foreground = p.TextTertiary;

        foreach (var card in new[] { ThresholdCard, AppearanceCard, WindowsCard })
        {
            card.Background = p.CardBackground;
            card.BorderBrush = p.BorderBrush;
        }

        PreviewDivider.Background = p.DividerBrush;
        WindowsDivider.Background = p.DividerBrush;

        OrangeLabel.Foreground = p.TextPrimary;
        RedLabel.Foreground = p.TextPrimary;
        ZoneGreenLegend.Foreground = p.SuccessBrush;
        ZoneOrangeLegend.Foreground = p.WarningBrush;
        ZoneRedLegend.Foreground = p.DangerBrush;

        PreviewTitle.Foreground = p.TextPrimary;
        PreviewSub.Foreground = p.TextTertiary;
        ThemeTitle.Foreground = p.TextPrimary;
        ThemeSub.Foreground = p.TextTertiary;
        StartupTitle.Foreground = p.TextPrimary;
        StartupSub.Foreground = p.TextTertiary;
        UpdateTitle.Foreground = p.TextPrimary;
        UpdateSub.Foreground = p.TextTertiary;

        ThemeSegmentedBorder.Background = p.WindowBackground;
        ThemeSegmentedBorder.BorderBrush = p.BorderBrush;

        StyleThemeChip(ThemeSystemBtn, _config.ThemeMode == AppThemeMode.System, p);
        StyleThemeChip(ThemeDarkBtn, _config.ThemeMode == AppThemeMode.Dark, p);
        StyleThemeChip(ThemeLightBtn, _config.ThemeMode == AppThemeMode.Light, p);
    }

    private static void StyleThemeChip(System.Windows.Controls.Button btn, bool active, ThemePalette p)
    {
        btn.Background = active ? p.AccentFillBrush : Brushes.Transparent;
        btn.BorderBrush = active ? p.AccentBrush : Brushes.Transparent;
        btn.Foreground = active ? p.AccentBrush : p.TextSecondary;
        btn.FontWeight = active ? FontWeights.SemiBold : FontWeights.Medium;
    }

    private void RefreshLabelsAndPreviews()
    {
        var y = _config.YellowThreshold;
        var r = _config.RedThreshold;

        OrangeLabel.Text = $"Orange at {y}% and above";
        RedLabel.Text = $"Red at {r}% and above";

        ZoneGreenCol.Width = new GridLength(Math.Max(1, y), GridUnitType.Star);
        ZoneOrangeCol.Width = new GridLength(Math.Max(1, r - y), GridUnitType.Star);
        ZoneRedCol.Width = new GridLength(Math.Max(1, 100 - r), GridUnitType.Star);

        ZoneGreenLegend.Text = $"0–{y - 1}% Green";
        ZoneOrangeLegend.Text = $"{y}–{r - 1}% Orange";
        ZoneRedLegend.Text = $"{r}–100% Red";

        OrangeMinus.IsEnabled = y > 1;
        OrangePlus.IsEnabled = y < r - 1;
        RedMinus.IsEnabled = r > y + 1;
        RedPlus.IsEnabled = r < 100;

        var lowSample = Math.Max(5, y / 2);
        var medSample = Math.Min(r - 1, Math.Max(y, (y + r) / 2));
        var highSample = Math.Min(100, Math.Max(r, (r + 100) / 2));

        TrayPreviewLow.Source = RenderPreview($"{lowSample}%", lowSample);
        TrayPreviewMed.Source = RenderPreview($"{medSample}%", medSample);
        TrayPreviewHigh.Source = RenderPreview($"{highSample}%", highSample);
    }

    private BitmapImage RenderPreview(string display, int pct)
    {
        using var bmp = TrayIconRenderer.RenderBadgeBitmap(display, pct, _config, 48);
        using var ms = new MemoryStream();
        bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
        ms.Position = 0;

        var bi = new BitmapImage();
        bi.BeginInit();
        bi.CacheOption = BitmapCacheOption.OnLoad;
        bi.StreamSource = ms;
        bi.EndInit();
        bi.Freeze();
        return bi;
    }

    private void OnOrangeMinus(object sender, RoutedEventArgs e)
    {
        _config.YellowThreshold -= 1;
        RefreshLabelsAndPreviews();
    }

    private void OnOrangePlus(object sender, RoutedEventArgs e)
    {
        _config.YellowThreshold += 1;
        RefreshLabelsAndPreviews();
    }

    private void OnRedMinus(object sender, RoutedEventArgs e)
    {
        _config.RedThreshold -= 1;
        RefreshLabelsAndPreviews();
    }

    private void OnRedPlus(object sender, RoutedEventArgs e)
    {
        _config.RedThreshold += 1;
        RefreshLabelsAndPreviews();
    }

    private void OnThemeSystem(object sender, RoutedEventArgs e) { _config.ThemeMode = AppThemeMode.System; ApplyTheme(); }
    private void OnThemeDark(object sender, RoutedEventArgs e) { _config.ThemeMode = AppThemeMode.Dark; ApplyTheme(); }
    private void OnThemeLight(object sender, RoutedEventArgs e) { _config.ThemeMode = AppThemeMode.Light; ApplyTheme(); }

    private void OnStartupToggled(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        AppConfig.SetLaunchAtStartup(LaunchAtStartupCheck.IsChecked == true);
    }

    private void OnAutoUpdateToggled(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        _config.AutoCheckUpdates = AutoUpdateCheck.IsChecked == true;
    }
}
