using System.Windows;
using LlmUsageWin.Services;

namespace LlmUsageWin.Views;

public partial class AboutWindow : Window
{
    public AboutWindow()
    {
        InitializeComponent();
        ThemeHelper.ApplyWindowChrome(this);
        ApplyTheme();
        VersionText.Text = $"Version {UpdateService.CurrentVersionString}";
    }

    private void ApplyTheme()
    {
        var p = ThemeHelper.CurrentPalette();
        Background = p.WindowBackground;
        IconCircle.Background = p.AccentFillBrush;
        IconLabel.Foreground = p.AccentBrush;
        TitleText.Foreground = p.TextPrimary;
        VersionText.Foreground = p.TextSecondary;
        DescriptionText.Foreground = p.TextSecondary;
        FooterText.Foreground = p.TextSecondary;
        GitHubButton.Background = p.AccentFillBrush;
        GitHubButton.Foreground = p.AccentBrush;
        GitHubButton.BorderBrush = p.AccentBrush;
    }

    private void OnGitHubClick(object sender, RoutedEventArgs e)
    {
        WindowManager.OpenExternalUrl(UpdateService.RepositoryUrl);
    }
}
