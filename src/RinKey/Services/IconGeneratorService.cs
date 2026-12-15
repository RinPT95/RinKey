using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using RinKey.Interop;

namespace RinKey.Services;

/// <summary>
/// Pure WPF + Win32 GDI 32-bpp ARGB Tray Icon Generator (zero System.Drawing.Common / WinForms dependency).
/// </summary>
public static class IconGeneratorService
{
    public static IntPtr CreateStatusTrayIconHandle(bool isVietnamese, string? hexColorOverride = null)
    {
        const int size = 64;
        string defaultHex = isVietnamese ? "#16A34A" : "#DC2626";
        Color baseColor = ParseHexColor(hexColorOverride, ParseHexColor(defaultHex, Color.FromRgb(0x16, 0xA3, 0x4A)));
        Color darkShade = Color.FromRgb(
            (byte)Math.Clamp((int)(baseColor.R * 0.72), 0, 255),
            (byte)Math.Clamp((int)(baseColor.G * 0.72), 0, 255),
            (byte)Math.Clamp((int)(baseColor.B * 0.72), 0, 255));

        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            var rect = new Rect(3, 3, size - 6, size - 6);
            var grad = new LinearGradientBrush(baseColor, darkShade, 90.0);
            var borderPen = new Pen(new SolidColorBrush(Color.FromArgb(95, 255, 255, 255)), 2.0);
            dc.DrawRoundedRectangle(grad, borderPen, rect, 14, 14);

            Geometry letterGeo = Geometry.Parse(isVietnamese
                ? "M 18.0,16.5 L 25.5,16.5 L 32.0,38.2 L 38.5,16.5 L 46.0,16.5 L 35.8,47.5 L 28.2,47.5 Z"
                : "M 20.5,16.5 L 43.5,16.5 L 43.5,22.7 L 27.7,22.7 L 27.7,28.9 L 41.5,28.9 L 41.5,35.1 L 27.7,35.1 L 27.7,41.3 L 44.0,41.3 L 44.0,47.5 L 20.5,47.5 Z");

            dc.PushTransform(new TranslateTransform(1.6, 2.0));
            dc.DrawGeometry(new SolidColorBrush(Color.FromArgb(90, 0, 0, 0)), null, letterGeo);
            dc.Pop();
            dc.DrawGeometry(Brushes.White, null, letterGeo);
        }

        var rtb = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(dv);

        byte[] pixels = new byte[size * size * 4];
        rtb.CopyPixels(pixels, size * 4, 0);

        var bmi = new NativeMethods.BITMAPINFOHEADER
        {
            biSize = (uint)Marshal.SizeOf<NativeMethods.BITMAPINFOHEADER>(),
            biWidth = size,
            biHeight = -size, // Top-down 32-bpp ARGB DIB
            biPlanes = 1,
            biBitCount = 32,
            biCompression = 0
        };

        IntPtr hbmColor = NativeMethods.CreateDIBSection(IntPtr.Zero, ref bmi, 0, out IntPtr ppvBits, IntPtr.Zero, 0);
        if (hbmColor == IntPtr.Zero || ppvBits == IntPtr.Zero)
        {
            if (hbmColor != IntPtr.Zero) NativeMethods.DeleteObject(hbmColor);
            return NativeMethods.LoadIcon(IntPtr.Zero, new IntPtr(32512));
        }

        Marshal.Copy(pixels, 0, ppvBits, pixels.Length);

        byte[] emptyMask = new byte[(size * size) / 8];
        IntPtr hbmMask = NativeMethods.CreateBitmap(size, size, 1, 1, emptyMask);

        var iconInfo = new NativeMethods.ICONINFO
        {
            fIcon = true,
            xHotspot = 0,
            yHotspot = 0,
            hbmMask = hbmMask,
            hbmColor = hbmColor
        };

        IntPtr hIcon = NativeMethods.CreateIconIndirect(ref iconInfo);
        if (hbmMask != IntPtr.Zero) NativeMethods.DeleteObject(hbmMask);
        if (hbmColor != IntPtr.Zero) NativeMethods.DeleteObject(hbmColor);

        return hIcon != IntPtr.Zero ? hIcon : NativeMethods.LoadIcon(IntPtr.Zero, new IntPtr(32512));
    }

    private static Color ParseHexColor(string? hex, Color fallback)
    {
        if (string.IsNullOrWhiteSpace(hex)) return fallback;
        try
        {
            if (ColorConverter.ConvertFromString(hex.Trim()) is Color c)
                return c;
        }
        catch { }
        return fallback;
    }
}
