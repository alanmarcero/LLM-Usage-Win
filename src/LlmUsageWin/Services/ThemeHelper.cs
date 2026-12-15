using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;
using WpfBrush = System.Windows.Media.Brush;
using WpfColor = System.Windows.Media.Color;

namespace LlmUsageWin.Services;

public sealed record ThemePalette(
    bool IsDark,
    WpfBrush WindowBackground,
    WpfBrush HeaderBackground,
    WpfBrush CardBackground,
    WpfBrush SubtleFill,
    WpfBrush HoverFill,
    WpfBrush BorderBrush,
    WpfBrush DividerBrush,
    WpfBrush TextPrimary,
    WpfBrush TextSecondary,
    WpfBrush AccentBrush,
    WpfBrush AccentFillBrush,
    WpfBrush WarningFillBrush,
    WpfBrush WarningTextBrush,
    WpfBrush ProgressTrackBrush);

public static class ThemeHelper
{
    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaWindowCornerPreference = 33;
    private const int DwmwcpRound = 2;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    public static bool IsSystemDarkMode()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (key?.GetValue("AppsUseLightTheme") is int val)
                return val == 0;
        }
        catch { }
        return true;
    }

    public static ThemePalette CurrentPalette()
    {
        return IsSystemDarkMode() ? DarkPalette : LightPalette;
    }

    public static readonly ThemePalette DarkPalette = new(
        IsDark: true,
        WindowBackground: Brush(0x18, 0x1A, 0x20),
        HeaderBackground: Brush(0x20, 0x23, 0x2B),
        CardBackground: Brush(0x22, 0x26, 0x30),
        SubtleFill: Brush(0x22, 0xFF, 0xFF, 0xFF),
        HoverFill: Brush(0x30, 0xFF, 0xFF, 0xFF),
        BorderBrush: Brush(0x38, 0xFF, 0xFF, 0xFF),
        DividerBrush: Brush(0x24, 0xFF, 0xFF, 0xFF),
        TextPrimary: Brush(0xF1, 0xF5, 0xF9),
        TextSecondary: Brush(0x94, 0xA3, 0xB8),
        AccentBrush: Brush(0x38, 0xBD, 0xF8),
        AccentFillBrush: Brush(0x38, 0x38, 0xBD, 0xF8),
        WarningFillBrush: Brush(0x28, 0xF9, 0x73, 0x16),
        WarningTextBrush: Brush(0xFB, 0x92, 0x3C),
        ProgressTrackBrush: Brush(0x30, 0x94, 0xA3, 0xB8)
    );

    public static readonly ThemePalette LightPalette = new(
        IsDark: false,
        WindowBackground: Brush(0xF8, 0xFA, 0xFC),
        HeaderBackground: Brush(0xF1, 0xF5, 0xF9),
        CardBackground: Brush(0xFF, 0xFF, 0xFF),
        SubtleFill: Brush(0x10, 0x0F, 0x17, 0x2A),
        HoverFill: Brush(0x1C, 0x0F, 0x17, 0x2A),
        BorderBrush: Brush(0x26, 0x0F, 0x17, 0x2A),
        DividerBrush: Brush(0x1A, 0x0F, 0x17, 0x2A),
        TextPrimary: Brush(0x0F, 0x17, 0x2A),
        TextSecondary: Brush(0x64, 0x74, 0x8B),
        AccentBrush: Brush(0x02, 0x84, 0xC7),
        AccentFillBrush: Brush(0x28, 0x02, 0x84, 0xC7),
        WarningFillBrush: Brush(0x22, 0xF9, 0x73, 0x16),
        WarningTextBrush: Brush(0xC2, 0x41, 0x0C),
        ProgressTrackBrush: Brush(0x38, 0x94, 0xA3, 0xB8)
    );

    public static void ApplyWindowChrome(Window window)
    {
        void Apply()
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;
            var dark = IsSystemDarkMode() ? 1 : 0;
            _ = DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkMode, ref dark, sizeof(int));
            var corner = DwmwcpRound;
            _ = DwmSetWindowAttribute(hwnd, DwmwaWindowCornerPreference, ref corner, sizeof(int));
        }

        if (new WindowInteropHelper(window).Handle != IntPtr.Zero)
            Apply();
        else
            window.SourceInitialized += (_, _) => Apply();
    }

    private static SolidColorBrush Brush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(WpfColor.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private static SolidColorBrush Brush(byte a, byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(WpfColor.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }
}
