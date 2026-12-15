using System.Windows;
using LlmUsageWin.Services;

namespace LlmUsageWin.Views;

public partial class DebugWindow : Window
{
    public DebugWindow(string text)
    {
        InitializeComponent();
        ThemeHelper.ApplyWindowChrome(this);
        ApplyTheme();
        SetDebugText(text);
    }

    public void SetDebugText(string text)
    {
        DebugTextBox.Text = string.IsNullOrWhiteSpace(text) ? "No debug data available" : text;
    }

    private void ApplyTheme()
    {
        var p = ThemeHelper.CurrentPalette();
        Background = p.WindowBackground;
        DebugTextBox.Background = p.CardBackground;
        DebugTextBox.Foreground = p.TextPrimary;
        DebugTextBox.BorderBrush = p.BorderBrush;
        CopyButton.Background = p.CardBackground;
        CopyButton.Foreground = p.TextPrimary;
        CopyButton.BorderBrush = p.BorderBrush;
        CopiedLabel.Foreground = p.AccentBrush;
    }

    private async void OnCopyClick(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(DebugTextBox.Text);
            CopiedLabel.Visibility = Visibility.Visible;
            await Task.Delay(1500);
            CopiedLabel.Visibility = Visibility.Collapsed;
        }
        catch { }
    }
}
