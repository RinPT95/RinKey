using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using RinKey.Interop;

namespace RinKey.Services;

public static class IconGeneratorService
{
    public static Icon CreateStatusTrayIcon(bool isVietnamese, string? hexColorOverride = null)
    {
        string defaultHex = isVietnamese ? "#16A34A" : "#DC2626"; // Green V / Red E
        Color baseColor = ParseHexColor(hexColorOverride, ParseHexColor(defaultHex, Color.Green));
        Color darkShade = Color.FromArgb(
            255,
            Math.Max(0, (int)(baseColor.R * 0.72)),
            Math.Max(0, (int)(baseColor.G * 0.72)),
            Math.Max(0, (int)(baseColor.B * 0.72)));

        const int size = 64;
        using var bmp = new Bitmap(size, size);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.Clear(Color.Transparent);

            var rect = new Rectangle(3, 3, size - 6, size - 6);
            using var path = CreateRoundedRectPath(rect, 14);
            using var brush = new LinearGradientBrush(rect, baseColor, darkShade, LinearGradientMode.Vertical);
            g.FillPath(brush, path);

            using var borderPen = new Pen(Color.FromArgb(95, 255, 255, 255), 2f);
            g.DrawPath(borderPen, path);

            string letter = isVietnamese ? "V" : "E";
            using var font = new Font("Segoe UI", 36f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var sf = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center
            };

            using var shadowBrush = new SolidBrush(Color.FromArgb(90, 0, 0, 0));
            g.DrawString(letter, font, shadowBrush, new RectangleF(2, 3, size, size), sf);

            using var textBrush = new SolidBrush(Color.White);
            g.DrawString(letter, font, textBrush, new RectangleF(0, 1, size, size), sf);
        }

        IntPtr hIcon = bmp.GetHicon();
        try
        {
            using var temp = Icon.FromHandle(hIcon);
            return (Icon)temp.Clone();
        }
        finally
        {
            NativeMethods.DestroyIcon(hIcon);
        }
    }

    private static GraphicsPath CreateRoundedRectPath(Rectangle r, int radius)
    {
        int d = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    private static Color ParseHexColor(string? hex, Color fallback)
    {
        if (string.IsNullOrWhiteSpace(hex)) return fallback;
        try { return ColorTranslator.FromHtml(hex.Trim()); }
        catch { return fallback; }
    }
}
