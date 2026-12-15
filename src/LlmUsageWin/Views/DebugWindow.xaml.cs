using System.Windows;
using System.Windows.Controls;
using LlmUsageWin.Models;
using LlmUsageWin.Resources;
using LlmUsageWin.Services;

namespace LlmUsageWin.Views;

public partial class DebugWindow : Window
{
    public DebugWindow(string text)
    {
        InitializeComponent();
        ThemeHelper.ApplyWindowChrome(this);
        AppConfig.Shared.PropertyChanged += OnConfigChanged;
        Closed += (_, _) => AppConfig.Shared.PropertyChanged -= OnConfigChanged;
        ApplyTheme();
        SetDebugText(text);
    }

    private void OnConfigChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AppConfig.ThemeMode))
            Dispatcher.BeginInvoke(ApplyTheme);
    }

    public void SetDebugText(string text)
    {
        var display = string.IsNullOrWhiteSpace(text) ? "No debug data available" : text;
        DebugTextBox.Text = display;
        var lines = display.Split('\n').Length;
        StatsText.Text = $"{lines:N0} lines · {display.Length:N0} chars";
    }

    public void ApplyTheme()
    {
        var p = ThemeHelper.CurrentPalette();
        ThemeHelper.ApplyToResources(Resources, p);
        ThemeHelper.ApplyWindowChrome(this);

        Background = p.WindowBackground;
        HeaderBar.Background = p.HeaderBackground;
        Divider.Background = p.DividerBrush;

        IconBadge.Background = p.AccentFillBrush;
        IconHost.Content = Icons.CreateStrokeIcon(Icons.Bug, p.AccentBrush, 15, 1.9);
        TitleText.Foreground = p.TextPrimary;
        StatsText.Foreground = p.TextSecondary;

        CodeCard.Background = p.CardBackground;
        CodeCard.BorderBrush = p.BorderBrush;
        DebugTextBox.Foreground = p.TextPrimary;

        SetCopyButtonContent(copied: false, p);
    }

    private void SetCopyButtonContent(bool copied, ThemePalette p)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var brush = copied ? p.SuccessBrush : p.TextPrimary;
        sp.Children.Add(Icons.CreateStrokeIcon(copied ? Icons.Check : Icons.Copy, brush, 13, 1.9));
        sp.Children.Add(new TextBlock
        {
            Text = copied ? "Copied!" : "Copy to Clipboard",
            FontSize = 12,
            FontWeight = FontWeights.Medium,
            Foreground = brush,
            Margin = new Thickness(6, 0, 0, 0)
        });
        CopyButton.Content = sp;
    }

    private async void OnCopyClick(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(DebugTextBox.Text);
            var p = ThemeHelper.CurrentPalette();
            SetCopyButtonContent(copied: true, p);
            await Task.Delay(1600);
            SetCopyButtonContent(copied: false, ThemeHelper.CurrentPalette());
        }
        catch { }
    }
}
