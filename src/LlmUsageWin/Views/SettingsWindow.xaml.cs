using System.Windows;
using System.Windows.Controls;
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
        ApplyTheme();

        LaunchAtStartupCheck.IsChecked = AppConfig.IsLaunchAtStartupEnabled();
        AutoUpdateCheck.IsChecked = _config.AutoCheckUpdates;
        _initializing = false;

        RefreshLabels();
    }

    private void ApplyTheme()
    {
        var p = ThemeHelper.CurrentPalette();
        Background = p.WindowBackground;
        SectionTitle.Foreground = p.TextPrimary;
        WindowsSectionTitle.Foreground = p.TextPrimary;

        ThresholdCard.Background = p.CardBackground;
        ThresholdCard.BorderBrush = p.BorderBrush;
        WindowsCard.Background = p.CardBackground;
        WindowsCard.BorderBrush = p.BorderBrush;

        OrangeLabel.Foreground = p.TextPrimary;
        RedLabel.Foreground = p.TextPrimary;
        GreenLabel.Foreground = p.TextSecondary;
        LaunchAtStartupCheck.Foreground = p.TextPrimary;
        AutoUpdateCheck.Foreground = p.TextPrimary;

        foreach (var btn in new[] { OrangeMinus, OrangePlus, RedMinus, RedPlus })
        {
            btn.Background = p.HeaderBackground;
            btn.Foreground = p.TextPrimary;
            btn.BorderBrush = p.BorderBrush;
        }
    }

    private void RefreshLabels()
    {
        OrangeLabel.Text = $"Orange at {_config.YellowThreshold}% and above";
        RedLabel.Text = $"Red at {_config.RedThreshold}% and above";
        GreenLabel.Text = $"Below {_config.YellowThreshold}% shows green";

        OrangeMinus.IsEnabled = _config.YellowThreshold > 1;
        OrangePlus.IsEnabled = _config.YellowThreshold < _config.RedThreshold - 1;
        RedMinus.IsEnabled = _config.RedThreshold > _config.YellowThreshold + 1;
        RedPlus.IsEnabled = _config.RedThreshold < 100;
    }

    private void OnOrangeMinus(object sender, RoutedEventArgs e)
    {
        _config.YellowThreshold -= 1;
        RefreshLabels();
    }

    private void OnOrangePlus(object sender, RoutedEventArgs e)
    {
        _config.YellowThreshold += 1;
        RefreshLabels();
    }

    private void OnRedMinus(object sender, RoutedEventArgs e)
    {
        _config.RedThreshold -= 1;
        RefreshLabels();
    }

    private void OnRedPlus(object sender, RoutedEventArgs e)
    {
        _config.RedThreshold += 1;
        RefreshLabels();
    }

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
