using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace LlmUsageWin.Resources;

/// <summary>
/// Razor-sharp vector geometry icons authored in a true 24x24 viewBox.
/// Paths are placed directly in a 24x24 Canvas inside a Viewbox so exact
/// optical centering and viewBox proportions are always preserved.
/// </summary>
public static class Icons
{
    // Provider brand marks (24x24 viewBox)
    public static readonly Geometry BrandClaude = Freeze("M12 2L14.1 8.4L20.5 6.2L16.3 11.4L22 14.5L15.4 15.2L16.6 21.8L12 17.1L7.4 21.8L8.6 15.2L2 14.5L7.7 11.4L3.5 6.2L9.9 8.4Z");
    public static readonly Geometry BrandCodex = Freeze("M8.7 6.3a1 1 0 0 1 0 1.4L4.4 12l4.3 4.3a1 1 0 1 1-1.4 1.4l-5-5a1 1 0 0 1 0-1.4l5-5a1 1 0 0 1 1.4 0zm6.6 0a1 1 0 0 1 1.4 0l5 5a1 1 0 0 1 0 1.4l-5 5a1 1 0 0 1-1.4-1.4l4.3-4.3-4.3-4.3a1 1 0 0 1 0-1.4zm-2.1-1.8a1 1 0 0 1 .7 1.2l-2.6 13a1 1 0 1 1-2-.4l2.6-13a1 1 0 0 1 1.3-.8z");
    public static readonly Geometry BrandCursor = Freeze("M5.5 3.2L19.8 11.2c.9.5.8 1.8-.2 2.1l-5.7 1.7-2.4 5.5c-.4.9-1.7.9-2-.1L4.2 4.9c-.3-1 .6-2.1 1.3-1.7z");
    public static readonly Geometry BrandGemini = Freeze("M12 2C12.8 7.4 16.6 11.2 22 12C16.6 12.8 12.8 16.6 12 22C11.2 16.6 7.4 12.8 2 12C7.4 11.2 11.2 7.4 12 2Z");

    // UI action icons (24x24 viewBox)
    public static readonly Geometry Refresh = Freeze("M21 12a9 9 0 1 1-2.64-6.36M21 4v5h-5");
    public static readonly Geometry ExternalLink = Freeze("M14 4h6v6M10 14L20 4M18 13v5a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h5");
    public static readonly Geometry User = Freeze("M20 21v-2a4 4 0 0 0-4-4H8a4 4 0 0 0-4 4v2M12 11a4 4 0 1 0 0-8 4 4 0 0 0 0 8z");
    public static readonly Geometry LogOut = Freeze("M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4M16 17l5-5-5-5M21 12H9");
    public static readonly Geometry DollarCircle = Freeze("M12 2a10 10 0 1 0 0 20 10 10 0 0 0 0-20zM12 6v12M15 9.5c0-1.38-1.34-2.5-3-2.5s-3 1.12-3 2.5S10.34 12 12 12s3 1.12 3 2.5-1.34 2.5-3 2.5-3-1.12-3-2.5");
    public static readonly Geometry Sliders = Freeze("M4 7h6M14 7h6M10 4v6M4 17h10M18 17h2M14 14v6");
    public static readonly Geometry MoreDots = Freeze("M5 12a1.4 1.4 0 1 0 0 .01M12 12a1.4 1.4 0 1 0 0 .01M19 12a1.4 1.4 0 1 0 0 .01");
    public static readonly Geometry Power = Freeze("M12 3v9M18.36 6.64a9 9 0 1 1-12.73 0");
    public static readonly Geometry Settings = Freeze("M12 15a3 3 0 1 0 0-6 3 3 0 0 0 0 6zM19.4 15a1.65 1.65 0 0 0 .33 1.82l.06.06a2 2 0 1 1-2.83 2.83l-.06-.06a1.65 1.65 0 0 0-1.82-.33 1.65 1.65 0 0 0-1 1.51V21a2 2 0 1 1-4 0v-.09A1.65 1.65 0 0 0 9 19.4a1.65 1.65 0 0 0-1.82.33l-.06.06a2 2 0 1 1-2.83-2.83l.06-.06a1.65 1.65 0 0 0 .33-1.82 1.65 1.65 0 0 0-1.51-1H3a2 2 0 1 1 0-4h.09A1.65 1.65 0 0 0 4.6 9a1.65 1.65 0 0 0-.33-1.82l-.06-.06a2 2 0 1 1 2.83-2.83l.06.06a1.65 1.65 0 0 0 1.82.33H9a1.65 1.65 0 0 0 1-1.51V3a2 2 0 1 1 4 0v.09a1.65 1.65 0 0 0 1 1.51 1.65 1.65 0 0 0 1.82-.33l.06-.06a2 2 0 1 1 2.83 2.83l-.06.06a1.65 1.65 0 0 0-.33 1.82V9c.26.6.85 1 1.51 1H21a2 2 0 1 1 0 4h-.09c-.66 0-1.25.4-1.51 1z");
    public static readonly Geometry Download = Freeze("M12 3v12M7 10l5 5 5-5M5 20h14");
    public static readonly Geometry Bug = Freeze("M8 6a4 4 0 0 1 8 0v2H8V6zM6 8h12v6a6 6 0 0 1-12 0V8zM3 10h3M18 10h3M3 15h3M18 15h3");
    public static readonly Geometry Copy = Freeze("M9 9h10a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2H9a2 2 0 0 1-2-2V11a2 2 0 0 1 2-2zM5 15H4a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2h9a2 2 0 0 1 2 2v1");
    public static readonly Geometry Trash = Freeze("M3 6h18M8 6V4h8v2M6 6l1 14a2 2 0 0 0 2 2h6a2 2 0 0 0 2-2l1-14");
    public static readonly Geometry Info = Freeze("M12 2a10 10 0 1 0 0 20 10 10 0 0 0 0-20zM12 16v-4M12 8h.01");
    public static readonly Geometry Search = Freeze("M11 19a8 8 0 1 0 0-16 8 8 0 0 0 0 16zM21 21l-4.35-4.35");
    public static readonly Geometry Close = Freeze("M18 6L6 18M6 6l12 12");
    public static readonly Geometry ChevronDown = Freeze("M6 9l6 6 6-6");
    public static readonly Geometry ChevronUp = Freeze("M18 15l-6-6-6 6");
    public static readonly Geometry ChevronLeft = Freeze("M15 18l-6-6 6-6");
    public static readonly Geometry ChevronRight = Freeze("M9 18l6-6-6-6");
    public static readonly Geometry Check = Freeze("M5 13l4 4L19 7");
    public static readonly Geometry Clock = Freeze("M12 2a10 10 0 1 0 0 20 10 10 0 0 0 0-20zM12 6v6l4 2");
    public static readonly Geometry AlertTriangle = Freeze("M10.29 3.86L1.82 18a2 2 0 0 0 1.71 3h16.94a2 2 0 0 0 1.71-3L13.71 3.86a2 2 0 0 0-3.42 0zM12 9v4M12 17h.01");
    public static readonly Geometry Lock = Freeze("M5 11h14a2 2 0 0 1 2 2v7a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-7a2 2 0 0 1 2-2zM7 11V7a5 5 0 0 1 10 0v4");
    public static readonly Geometry ShieldAlert = Freeze("M12 2l8 4v6c0 5.25-3.4 9.74-8 11-4.6-1.26-8-5.75-8-11V6l8-4zM12 8v4M12 16h.01");
    public static readonly Geometry Cpu = Freeze("M6 6h12v12H6zM9 9h6v6H9zM9 2v4M15 2v4M9 18v4M15 18v4M2 9h4M2 15h4M18 9h4M18 15h4");

    // 270-degree rounded gauge arcs for About hero emblem (24x24 viewBox)
    public static readonly Geometry GaugeTrack = Freeze("M6.34 17.66 A8 8 0 1 1 17.66 17.66");
    public static readonly Geometry GaugeFill = Freeze("M6.34 17.66 A8 8 0 1 1 19.6 9.6");

    public static Geometry ProviderGeometry(string providerId) => providerId switch
    {
        "claude" => BrandClaude,
        "codex" => BrandCodex,
        "cursor" => BrandCursor,
        "gemini" => BrandGemini,
        _ => Cpu
    };

    public static bool IsFilledBrand(string providerId) => providerId is "claude" or "codex" or "cursor" or "gemini";

    public static UIElement CreateStrokeIcon(Geometry geometry, Brush brush, double size = 14, double strokeThickness = 1.9)
    {
        var path = new Path
        {
            Data = geometry,
            Stroke = brush,
            StrokeThickness = strokeThickness,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round
        };

        return new Viewbox
        {
            Width = size,
            Height = size,
            Stretch = Stretch.Uniform,
            Child = new Canvas
            {
                Width = 24,
                Height = 24,
                Children = { path }
            }
        };
    }

    public static UIElement CreateFilledIcon(Geometry geometry, Brush brush, double size = 14)
    {
        var path = new Path
        {
            Data = geometry,
            Fill = brush
        };

        return new Viewbox
        {
            Width = size,
            Height = size,
            Stretch = Stretch.Uniform,
            Child = new Canvas
            {
                Width = 24,
                Height = 24,
                Children = { path }
            }
        };
    }

    public static UIElement CreateProviderIcon(string providerId, Brush brush, double size = 14)
    {
        var geom = ProviderGeometry(providerId);
        return IsFilledBrand(providerId)
            ? CreateFilledIcon(geom, brush, size)
            : CreateStrokeIcon(geom, brush, size, 1.9);
    }

    private static Geometry Freeze(string data)
    {
        var g = Geometry.Parse(data);
        g.Freeze();
        return g;
    }
}
