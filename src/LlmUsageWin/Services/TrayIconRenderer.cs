using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using LlmUsageWin.Models;

namespace LlmUsageWin.Services;

/// <summary>
/// Renders a crisp multi-resolution (16/24/32/48px) dynamic Windows system tray icon
/// displaying the active provider's usage percentage (or dollar spend) with a subtle
/// bottom progress gauge and green/orange/red threshold coloring.
/// </summary>
public static class TrayIconRenderer
{
    private static readonly int[] MultiDpiSizes = [16, 24, 32, 48];

    public static Icon CreateBadgeIcon(string displayText, int? numericPercentage, AppConfig config)
    {
        var frames = new List<(int Size, byte[] PngBytes)>(MultiDpiSizes.Length);
        foreach (var size in MultiDpiSizes)
        {
            using var bmp = RenderBadgeBitmap(displayText, numericPercentage, config, size);
            using var pngStream = new MemoryStream();
            bmp.Save(pngStream, ImageFormat.Png);
            frames.Add((size, pngStream.ToArray()));
        }

        using var icoStream = BuildMultiFrameIco(frames);
        return new Icon(icoStream);
    }

    public static Bitmap RenderBadgeBitmap(string displayText, int? numericPercentage, AppConfig config, int size)
    {
        var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);

        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = size <= 16 ? TextRenderingHint.AntiAlias : TextRenderingHint.AntiAliasGridFit;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.Clear(Color.Transparent);

        var severity = config.SeverityForPercentage(numericPercentage);
        var (accentColor, accentEnd, textColor) = severity switch
        {
            UsageSeverity.High => (
                Color.FromArgb(255, 239, 68, 68),
                Color.FromArgb(255, 251, 113, 133),
                Color.FromArgb(255, 255, 241, 242)),
            UsageSeverity.Medium => (
                Color.FromArgb(255, 249, 115, 22),
                Color.FromArgb(255, 251, 191, 36),
                Color.FromArgb(255, 255, 247, 237)),
            UsageSeverity.Low => (
                Color.FromArgb(255, 16, 185, 129),
                Color.FromArgb(255, 45, 212, 191),
                Color.FromArgb(255, 236, 253, 245)),
            _ => (
                Color.FromArgb(255, 100, 116, 139),
                Color.FromArgb(255, 148, 163, 184),
                Color.FromArgb(255, 203, 213, 225))
        };

        float pad = size <= 16 ? 0.5f : size * 0.04f;
        float w = size - pad * 2f;
        float radius = size <= 16 ? 3.5f : size * 0.22f;
        float borderWidth = size <= 16 ? 1.25f : Math.Max(1.6f, size * 0.062f);

        using var bgPath = CreateRoundedRect(pad, pad, w, w, radius);
        using (var bgBrush = new LinearGradientBrush(
            new PointF(0, 0),
            new PointF(0, size),
            Color.FromArgb(250, 26, 32, 46),
            Color.FromArgb(250, 14, 17, 24)))
        {
            g.FillPath(bgBrush, bgPath);
        }

        // Subtle tinted fill strip along the bottom edge proportional to usage percentage
        bool showBar = size >= 24 && numericPercentage is int;
        if (showBar && numericPercentage is int pct)
        {
            var clamped = Math.Clamp(pct, 0, 100);
            float barMargin = size * 0.16f;
            float barW = size - barMargin * 2f;
            float barH = Math.Max(2.2f, size * 0.095f);
            float barY = size - pad - borderWidth - barH - size * 0.08f;

            using var trackPath = CreateRoundedRect(barMargin, barY, barW, barH, barH / 2f);
            using var trackBrush = new SolidBrush(Color.FromArgb(65, 148, 163, 184));
            g.FillPath(trackBrush, trackPath);

            float fillW = Math.Max(barH, barW * clamped / 100f);
            using var fillPath = CreateRoundedRect(barMargin, barY, fillW, barH, barH / 2f);
            using var fillBrush = new LinearGradientBrush(
                new PointF(barMargin, barY),
                new PointF(barMargin + barW, barY),
                accentColor,
                accentEnd);
            g.FillPath(fillBrush, fillPath);
        }

        // Outer crisp colored border ring
        using (var borderPen = new Pen(accentColor, borderWidth))
        {
            g.DrawPath(borderPen, bgPath);
        }

        // Crisp centered label
        var badgeText = FormatBadgeText(displayText);
        float fontScale = badgeText.Length switch
        {
            <= 2 => showBar ? 0.45f : 0.56f,
            3 => showBar ? 0.32f : 0.41f,
            _ => showBar ? 0.27f : 0.33f
        };
        float fontSize = Math.Max(6.5f, size * fontScale);

        using (var font = new Font("Segoe UI", fontSize, FontStyle.Bold, GraphicsUnit.Pixel))
        using (var brush = new SolidBrush(textColor))
        using (var sf = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip
        })
        {
            float yOffset = showBar ? -size * 0.085f : 0.4f;
            var textRect = new RectangleF(-2f, yOffset, size + 4f, size);
            g.DrawString(badgeText, font, brush, textRect, sf);
        }

        return bmp;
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

    private static MemoryStream BuildMultiFrameIco(List<(int Size, byte[] PngBytes)> frames)
    {
        var ms = new MemoryStream();
        using (var bw = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            bw.Write((ushort)0); // reserved
            bw.Write((ushort)1); // icon type
            bw.Write((ushort)frames.Count);

            int offset = 6 + 16 * frames.Count;
            foreach (var (sz, bytes) in frames)
            {
                bw.Write((byte)(sz >= 256 ? 0 : sz));
                bw.Write((byte)(sz >= 256 ? 0 : sz));
                bw.Write((byte)0);
                bw.Write((byte)0);
                bw.Write((ushort)1);
                bw.Write((ushort)32);
                bw.Write((uint)bytes.Length);
                bw.Write((uint)offset);
                offset += bytes.Length;
            }
            foreach (var (_, bytes) in frames)
                bw.Write(bytes);
        }
        ms.Position = 0;
        return ms;
    }

    private static GraphicsPath CreateRoundedRect(float x, float y, float w, float h, float r)
    {
        var path = new GraphicsPath();
        var d = Math.Min(r * 2f, Math.Min(w, h));
        path.AddArc(x, y, d, d, 180, 90);
        path.AddArc(x + w - d, y, d, d, 270, 90);
        path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
        path.AddArc(x, y + h - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
