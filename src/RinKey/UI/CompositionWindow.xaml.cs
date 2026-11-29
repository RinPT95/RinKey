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
                Left = screenX * dpiX + 6;
                Top = screenY * dpiY + 6;
                if (!IsVisible) Show();
            }
            catch { }
        });
    }
}
