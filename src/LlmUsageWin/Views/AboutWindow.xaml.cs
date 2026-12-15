using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using LlmUsageWin.Models;
using LlmUsageWin.Resources;
using LlmUsageWin.Services;

namespace LlmUsageWin.Views;

public partial class AboutWindow : Window
{
    public AboutWindow()
    {
        InitializeComponent();
        ThemeHelper.ApplyWindowChrome(this);
        AppConfig.Shared.PropertyChanged += OnConfigChanged;
        Closed += (_, _) => AppConfig.Shared.PropertyChanged -= OnConfigChanged;
        VersionText.Text = $"Version {UpdateService.CurrentVersionString}";
        ApplyTheme();
    }

    private void OnConfigChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AppConfig.ThemeMode))
            Dispatcher.BeginInvoke(ApplyTheme);
    }

    public void ApplyTheme()
    {
        var p = ThemeHelper.CurrentPalette();
        ThemeHelper.ApplyToResources(Resources, p);
        ThemeHelper.ApplyWindowChrome(this);

        Background = p.WindowBackground;
        HeroHalo.BorderBrush = p.WindowBorder;
        HeroGaugeTrackHost.Content = Icons.CreateStrokeIcon(Icons.GaugeTrack, new SolidColorBrush(Color.FromArgb(0x45, 0x94, 0xA3, 0xB8)), 58, 2.5);
        HeroGaugeFillHost.Content = Icons.CreateStrokeIcon(
            Icons.GaugeFill,
            new LinearGradientBrush(Color.FromRgb(0x10, 0xB9, 0x81), Color.FromRgb(0x38, 0xBD, 0xF8), new Point(0, 1), new Point(1, 0)),
            58,
            2.5);
        HeroSparkHost.Content = Icons.CreateFilledIcon(Icons.BrandGemini, Brushes.White, 22);
        TitleText.Foreground = p.TextPrimary;
        VersionPill.Background = p.AccentFillBrush;
        VersionText.Foreground = p.AccentBrush;
        DescriptionText.Foreground = p.TextSecondary;
        FooterText.Foreground = p.TextTertiary;

        BrandStrip.Children.Clear();
        foreach (var provider in UsageProvider.All)
        {
            var brand = ThemeHelper.BrandFor(provider.Id, p.IsDark);
            var chip = new Border
            {
                Background = brand.SoftFill,
                BorderBrush = brand.SoftBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(7, 3, 8, 3),
                Margin = new Thickness(3, 0, 3, 0)
            };
            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(Icons.CreateProviderIcon(provider.Id, brand.Accent, 11));
            row.Children.Add(new TextBlock
            {
                Text = provider.DisplayName,
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = brand.Accent,
                Margin = new Thickness(4, 0, 0, 0)
            });
            chip.Child = row;
            BrandStrip.Children.Add(chip);
        }

        var ghContent = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        ghContent.Children.Add(new TextBlock { Text = "View on GitHub", FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = p.AccentForeground });
        var ext = Icons.CreateStrokeIcon(Icons.ExternalLink, p.AccentForeground, 12.5, 2.1);
        if (ext is FrameworkElement fe) fe.Margin = new Thickness(7, 0, 0, 0);
        ghContent.Children.Add(ext);
        GitHubButton.Content = ghContent;
    }

    private void OnGitHubClick(object sender, RoutedEventArgs e)
    {
        WindowManager.OpenExternalUrl(UpdateService.RepositoryUrl);
    }
}
