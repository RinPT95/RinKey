using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using RinKey.Interop;

namespace RinKey.UI;

public partial class SpellOverlayWindow : Window
{
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TRANSPARENT = 0x00000020;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_NOACTIVATE = 0x08000000;

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    private static readonly Brush PhraseAccentBrush = CreateFrozenBrush(245, 158, 11);
    private static readonly Brush WordAccentBrush = CreateFrozenBrush(239, 68, 68);

    private static Brush CreateFrozenBrush(byte r, byte g, byte b)
    {
        var br = new SolidColorBrush(Color.FromRgb(r, g, b));
        br.Freeze();
        return br;
    }

    private readonly DispatcherTimer _autoHideTimer;

    public SpellOverlayWindow()
    {
        InitializeComponent();
        _autoHideTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5.5) };
        _autoHideTimer.Tick += (_, _) => { _autoHideTimer.Stop(); if (IsVisible) Hide(); };
        SourceInitialized += (_, _) =>
        {
            try
            {
                var hwnd = new WindowInteropHelper(this).Handle;
                int ex = NativeMethods.GetWindowLong(hwnd, GWL_EXSTYLE);
                SetWindowLong(hwnd, GWL_EXSTYLE, ex | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
            }
            catch { }
        };
    }

    public void ShowMark(string hintText, bool isPhrase, int screenX, int screenY)
    {
        if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished) return;
        Dispatcher.BeginInvoke(DispatcherPriority.Render, () =>
        {
            try
            {
                if (string.IsNullOrEmpty(hintText)) { if (IsVisible) Hide(); _autoHideTimer.Stop(); return; }
                Brush accent = isPhrase ? PhraseAccentBrush : WordAccentBrush;
                WavyLine.Stroke = accent;
                PillBorder.BorderBrush = accent;
                TxtHint.Text = hintText;
                var source = PresentationSource.FromVisual(this);
                double dpiX = source?.CompositionTarget?.TransformFromDevice.M11 ?? 1.0;
                double dpiY = source?.CompositionTarget?.TransformFromDevice.M22 ?? 1.0;
                Left = Math.Max(4, screenX * dpiX - 18);
                Top = Math.Max(4, screenY * dpiY + 2);
                if (!IsVisible) Show();
                _autoHideTimer.Stop();
                _autoHideTimer.Start();
            }
            catch { }
        });
    }

    public void HideMark()
    {
        if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished) return;
        Dispatcher.BeginInvoke(DispatcherPriority.Render, () => { _autoHideTimer.Stop(); if (IsVisible) Hide(); });
    }
}
