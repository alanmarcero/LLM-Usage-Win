using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using LlmUsageWin.Models;

namespace LlmUsageWin.Services;

/// <summary>
/// Renders a crisp 32x32 high-DPI dynamic Windows system tray icon displaying the active
/// provider's usage percentage (or dollar spend) with green/orange/red threshold coloring.
/// Properly frees native HICON handles to avoid GDI handle leaks.
/// </summary>
public static class TrayIconRenderer
{
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    public static Icon CreateBadgeIcon(string displayText, int? numericPercentage, AppConfig config)
    {
        const int size = 32;
        using var bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);

        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.Clear(Color.Transparent);

        var severity = config.SeverityForPercentage(numericPercentage);
        var accentColor = severity switch
        {
            UsageSeverity.High => Color.FromArgb(255, 239, 68, 68),    // Red
            UsageSeverity.Medium => Color.FromArgb(255, 249, 115, 22), // Orange
            UsageSeverity.Low => Color.FromArgb(255, 34, 197, 94),     // Green
            _ => Color.FromArgb(255, 148, 163, 184)                    // Muted slate
        };

        var bgColor = Color.FromArgb(245, 17, 24, 39);
        var textColor = severity == UsageSeverity.None ? Color.FromArgb(255, 203, 213, 225) : accentColor;

        // Rounded square pill background
        using (var path = CreateRoundedRect(1.5f, 1.5f, size - 3f, size - 3f, 7f))
        using (var bgBrush = new SolidBrush(bgColor))
        using (var borderPen = new Pen(accentColor, 2.2f))
        {
            g.FillPath(bgBrush, path);
            g.DrawPath(borderPen, path);
        }

        // Format compact label for 32x32 icon readability
        var badgeText = FormatBadgeText(displayText);
        var fontSize = badgeText.Length switch
        {
            <= 2 => 14.5f,
            3 => 11.2f,
            _ => 9.5f
        };

        using (var font = new Font("Segoe UI", fontSize, FontStyle.Bold, GraphicsUnit.Pixel))
        using (var brush = new SolidBrush(textColor))
        using (var sf = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            FormatFlags = StringFormatFlags.NoWrap
        })
        {
            var textRect = new RectangleF(0, 0.5f, size, size);
            g.DrawString(badgeText, font, brush, textRect, sf);
        }

        // Small warning dot in upper-right when at or above red threshold
        if (severity == UsageSeverity.High)
        {
            using var dotBrush = new SolidBrush(Color.FromArgb(255, 254, 202, 202));
            g.FillEllipse(dotBrush, size - 8.5f, 3.5f, 4.5f, 4.5f);
        }

        var hIcon = bmp.GetHicon();
        try
        {
            using var tempIcon = Icon.FromHandle(hIcon);
            return (Icon)tempIcon.Clone();
        }
        finally
        {
            DestroyIcon(hIcon);
        }
    }

    public static string FormatBadgeText(string displayText)
    {
        if (string.IsNullOrWhiteSpace(displayText) || displayText == "--")
            return "--";

        var trimmed = displayText.Trim();
        if (trimmed.EndsWith('%'))
            return trimmed[..^1];

        if (trimmed.StartsWith('$'))
        {
            var rawNum = trimmed[1..].Replace(",", string.Empty);
            if (double.TryParse(rawNum, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var val))
            {
                var rounded = (int)Math.Round(val, MidpointRounding.AwayFromZero);
                return rounded >= 1000 ? "$1k+" : $"${rounded}";
            }
        }

        return trimmed.Length <= 4 ? trimmed : trimmed[..4];
    }

    private static GraphicsPath CreateRoundedRect(float x, float y, float w, float h, float r)
    {
        var path = new GraphicsPath();
        var d = r * 2f;
        path.AddArc(x, y, d, d, 180, 90);
        path.AddArc(x + w - d, y, d, d, 270, 90);
        path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
        path.AddArc(x, y + h - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
