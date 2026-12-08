using System;
using System.Windows;
using System.Windows.Threading;

namespace RinKey.UI;

public partial class CompositionWindow : Window
{
    public CompositionWindow() => InitializeComponent();

    public void UpdateComposition(string text, int screenX, int screenY, bool visible)
    {
        if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished) return;
        Dispatcher.BeginInvoke(DispatcherPriority.Render, () =>
        {
            try
            {
                if (!visible || string.IsNullOrEmpty(text))
                {
                    if (IsVisible) Hide();
                    return;
                }

                TxtComposition.Text = text;
                var source = PresentationSource.FromVisual(this);
                double dpiX = source?.CompositionTarget?.TransformFromDevice.M11 ?? 1.0;
                double dpiY = source?.CompositionTarget?.TransformFromDevice.M22 ?? 1.0;

                var screen = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(screenX, screenY));
                var wa = screen.WorkingArea;
                double waLeft = wa.Left * dpiX;
                double waTop = wa.Top * dpiY;
                double waRight = wa.Right * dpiX;
                double waBottom = wa.Bottom * dpiY;

                double w = ActualWidth > 10 ? ActualWidth : 120;
                double h = ActualHeight > 10 ? ActualHeight : 38;

                Left = Math.Clamp(screenX * dpiX + 6, waLeft + 4, Math.Max(waLeft + 4, waRight - w - 6));
                Top = Math.Clamp(screenY * dpiY + 6, waTop + 4, Math.Max(waTop + 4, waBottom - h - 6));

                if (!IsVisible) Show();
            }
            catch { }
        });
    }
}
