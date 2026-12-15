using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using LlmUsageWin.Models;
using Microsoft.Win32;
using WpfBrush = System.Windows.Media.Brush;
using WpfColor = System.Windows.Media.Color;

namespace LlmUsageWin.Services;

public sealed record ProviderBrandStyle(
    WpfBrush Accent,
    WpfBrush SoftFill,
    WpfBrush SoftBorder);

public sealed record ThemePalette(
    bool IsDark,
    WpfBrush WindowBackground,
    WpfBrush WindowBorder,
    WpfBrush HeaderBackground,
    WpfBrush CardBackground,
    WpfBrush CardHoverBackground,
    WpfBrush ElevatedSurface,
    WpfBrush SubtleFill,
    WpfBrush HoverFill,
    WpfBrush PressedFill,
    WpfBrush BorderBrush,
    WpfBrush DividerBrush,
    WpfBrush TextPrimary,
    WpfBrush TextSecondary,
    WpfBrush TextTertiary,
    WpfBrush AccentBrush,
    WpfBrush AccentHoverBrush,
    WpfBrush AccentFillBrush,
    WpfBrush AccentForeground,
    WpfBrush SuccessBrush,
    WpfBrush SuccessFillBrush,
    WpfBrush WarningBrush,
    WpfBrush WarningFillBrush,
    WpfBrush DangerBrush,
    WpfBrush DangerFillBrush,
    WpfBrush ProgressTrackBrush,
    WpfBrush ThresholdTickBrush,
    WpfBrush ScrollThumbBrush,
    WpfBrush ScrollThumbHoverBrush,
    WpfBrush TopHighlightBrush);

public static class ThemeHelper
{
    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaWindowCornerPreference = 33;
    private const int DwmwcpRound = 2;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    /// <summary>
    /// Optional override for deterministic rendering tests (null follows AppConfig.Shared.ThemeMode).
    /// </summary>
    public static bool? ForcedDarkMode { get; set; }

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

    public static bool IsDarkModeActive()
    {
        if (ForcedDarkMode is bool forced) return forced;
        return AppConfig.Shared.ThemeMode switch
        {
            AppThemeMode.Dark => true,
            AppThemeMode.Light => false,
            _ => IsSystemDarkMode()
        };
    }

    public static ThemePalette CurrentPalette() => IsDarkModeActive() ? DarkPalette : LightPalette;

    public static ProviderBrandStyle BrandFor(string providerId, bool? isDark = null)
    {
        var dark = isDark ?? IsDarkModeActive();
        return (providerId, dark) switch
        {
            ("claude", true) => new(Brush(0xE8, 0x8A, 0x67), Brush(0x28, 0xD9, 0x77, 0x57), Brush(0x55, 0xD9, 0x77, 0x57)),
            ("claude", false) => new(Brush(0xC2, 0x57, 0x35), Brush(0x1D, 0xD9, 0x77, 0x57), Brush(0x45, 0xD9, 0x77, 0x57)),

            ("codex", true) => new(Brush(0x34, 0xD3, 0x99), Brush(0x24, 0x10, 0xB9, 0x81), Brush(0x50, 0x10, 0xB9, 0x81)),
            ("codex", false) => new(Brush(0x05, 0x96, 0x69), Brush(0x1A, 0x10, 0xB9, 0x81), Brush(0x42, 0x10, 0xB9, 0x81)),

            ("cursor", true) => new(Brush(0x81, 0x8C, 0xF8), Brush(0x28, 0x63, 0x66, 0xF1), Brush(0x58, 0x63, 0x66, 0xF1)),
            ("cursor", false) => new(Brush(0x4F, 0x46, 0xE5), Brush(0x1A, 0x63, 0x66, 0xF1), Brush(0x42, 0x63, 0x66, 0xF1)),

            ("gemini", true) => new(Brush(0x60, 0xA5, 0xFA), Brush(0x28, 0x3B, 0x82, 0xF6), Brush(0x58, 0x60, 0xA5, 0xFA)),
            ("gemini", false) => new(Brush(0x25, 0x63, 0xEB), Brush(0x1A, 0x3B, 0x82, 0xF6), Brush(0x42, 0x3B, 0x82, 0xF6)),

            (_, true) => new(Brush(0x38, 0xBD, 0xF8), Brush(0x28, 0x38, 0xBD, 0xF8), Brush(0x55, 0x38, 0xBD, 0xF8)),
            (_, false) => new(Brush(0x02, 0x84, 0xC7), Brush(0x1A, 0x02, 0x84, 0xC7), Brush(0x42, 0x02, 0x84, 0xC7))
        };
    }

    public static readonly ThemePalette DarkPalette = new(
        IsDark: true,
        WindowBackground: Brush(0x12, 0x14, 0x1A),
        WindowBorder: Brush(0x32, 0xFF, 0xFF, 0xFF),
        HeaderBackground: Brush(0x18, 0x1B, 0x23),
        CardBackground: Brush(0x1C, 0x20, 0x2A),
        CardHoverBackground: Brush(0x22, 0x27, 0x33),
        ElevatedSurface: Brush(0x23, 0x28, 0x36),
        SubtleFill: Brush(0x16, 0xFF, 0xFF, 0xFF),
        HoverFill: Brush(0x24, 0xFF, 0xFF, 0xFF),
        PressedFill: Brush(0x32, 0xFF, 0xFF, 0xFF),
        BorderBrush: Brush(0x24, 0xFF, 0xFF, 0xFF),
        DividerBrush: Brush(0x1C, 0xFF, 0xFF, 0xFF),
        TextPrimary: Brush(0xF8, 0xFA, 0xFC),
        TextSecondary: Brush(0x9C, 0xA9, 0xBE),
        TextTertiary: Brush(0x6B, 0x78, 0x8E),
        AccentBrush: Brush(0x38, 0xBD, 0xF8),
        AccentHoverBrush: Brush(0x7D, 0xD3, 0xFC),
        AccentFillBrush: Brush(0x2E, 0x38, 0xBD, 0xF8),
        AccentForeground: Brush(0x08, 0x12, 0x1E),
        SuccessBrush: Brush(0x34, 0xD3, 0x99),
        SuccessFillBrush: Brush(0x24, 0x10, 0xB9, 0x81),
        WarningBrush: Brush(0xFB, 0x92, 0x3C),
        WarningFillBrush: Brush(0x24, 0xF9, 0x73, 0x16),
        DangerBrush: Brush(0xF8, 0x71, 0x71),
        DangerFillBrush: Brush(0x28, 0xEF, 0x44, 0x44),
        ProgressTrackBrush: Brush(0x24, 0x94, 0xA3, 0xB8),
        ThresholdTickBrush: Brush(0x45, 0xFF, 0xFF, 0xFF),
        ScrollThumbBrush: Brush(0x40, 0xFF, 0xFF, 0xFF),
        ScrollThumbHoverBrush: Brush(0x66, 0xFF, 0xFF, 0xFF),
        TopHighlightBrush: Brush(0x18, 0xFF, 0xFF, 0xFF)
    );

    public static readonly ThemePalette LightPalette = new(
        IsDark: false,
        WindowBackground: Brush(0xF3, 0xF5, 0xF9),
        WindowBorder: Brush(0x26, 0x0F, 0x17, 0x2A),
        HeaderBackground: Brush(0xFA, 0xFB, 0xFD),
        CardBackground: Brush(0xFF, 0xFF, 0xFF),
        CardHoverBackground: Brush(0xF8, 0xFA, 0xFC),
        ElevatedSurface: Brush(0xFF, 0xFF, 0xFF),
        SubtleFill: Brush(0x0E, 0x0F, 0x17, 0x2A),
        HoverFill: Brush(0x18, 0x0F, 0x17, 0x2A),
        PressedFill: Brush(0x24, 0x0F, 0x17, 0x2A),
        BorderBrush: Brush(0x1C, 0x0F, 0x17, 0x2A),
        DividerBrush: Brush(0x14, 0x0F, 0x17, 0x2A),
        TextPrimary: Brush(0x0F, 0x17, 0x2A),
        TextSecondary: Brush(0x52, 0x62, 0x7A),
        TextTertiary: Brush(0x88, 0x96, 0xAA),
        AccentBrush: Brush(0x02, 0x84, 0xC7),
        AccentHoverBrush: Brush(0x03, 0x69, 0xA1),
        AccentFillBrush: Brush(0x1E, 0x02, 0x84, 0xC7),
        AccentForeground: Brush(0xFF, 0xFF, 0xFF),
        SuccessBrush: Brush(0x05, 0x96, 0x69),
        SuccessFillBrush: Brush(0x1C, 0x10, 0xB9, 0x81),
        WarningBrush: Brush(0xC2, 0x41, 0x0C),
        WarningFillBrush: Brush(0x1C, 0xF9, 0x73, 0x16),
        DangerBrush: Brush(0xDC, 0x26, 0x26),
        DangerFillBrush: Brush(0x1E, 0xEF, 0x44, 0x44),
        ProgressTrackBrush: Brush(0x22, 0x0F, 0x17, 0x2A),
        ThresholdTickBrush: Brush(0x36, 0x0F, 0x17, 0x2A),
        ScrollThumbBrush: Brush(0x36, 0x0F, 0x17, 0x2A),
        ScrollThumbHoverBrush: Brush(0x5A, 0x0F, 0x17, 0x2A),
        TopHighlightBrush: Brush(0x80, 0xFF, 0xFF, 0xFF)
    );

    public static void ApplyToResources(ResourceDictionary target, ThemePalette? palette = null)
    {
        var p = palette ?? CurrentPalette();
        target["Brush.WindowBg"] = p.WindowBackground;
        target["Brush.WindowBorder"] = p.WindowBorder;
        target["Brush.HeaderBg"] = p.HeaderBackground;
        target["Brush.CardBg"] = p.CardBackground;
        target["Brush.CardHoverBg"] = p.CardHoverBackground;
        target["Brush.ElevatedBg"] = p.ElevatedSurface;
        target["Brush.SubtleFill"] = p.SubtleFill;
        target["Brush.HoverFill"] = p.HoverFill;
        target["Brush.PressedFill"] = p.PressedFill;
        target["Brush.Border"] = p.BorderBrush;
        target["Brush.Divider"] = p.DividerBrush;
        target["Brush.TextPrimary"] = p.TextPrimary;
        target["Brush.TextSecondary"] = p.TextSecondary;
        target["Brush.TextTertiary"] = p.TextTertiary;
        target["Brush.Accent"] = p.AccentBrush;
        target["Brush.AccentHover"] = p.AccentHoverBrush;
        target["Brush.AccentFill"] = p.AccentFillBrush;
        target["Brush.AccentFg"] = p.AccentForeground;
        target["Brush.Success"] = p.SuccessBrush;
        target["Brush.SuccessFill"] = p.SuccessFillBrush;
        target["Brush.Warning"] = p.WarningBrush;
        target["Brush.WarningFill"] = p.WarningFillBrush;
        target["Brush.Danger"] = p.DangerBrush;
        target["Brush.DangerFill"] = p.DangerFillBrush;
        target["Brush.ProgressTrack"] = p.ProgressTrackBrush;
        target["Brush.ScrollThumb"] = p.ScrollThumbBrush;
        target["Brush.ScrollThumbHover"] = p.ScrollThumbHoverBrush;
    }

    public static void ApplyToApplication()
    {
        var app = Application.Current;
        if (app is null) return;
        ApplyToResources(app.Resources);
    }

    public static void ApplyWindowChrome(Window window)
    {
        void Apply()
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;
            var dark = IsDarkModeActive() ? 1 : 0;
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
