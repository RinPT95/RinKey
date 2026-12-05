using System.Windows;
using System.Windows.Interop;
using RinKey.Interop;
using RinKey.Services;

namespace RinKey.UI;

public partial class RestoreConfirmWindow : Window
{
    public RestoreConfirmWindow(string rawText, string restoredText)
    {
        InitializeComponent();
        TxtRawPreview.Text = rawText;
        TxtRestoredPreview.Text = restoredText;
        SourceInitialized += (_, _) =>
        {
            try { NativeMethods.ApplyDarkTitleBar(new WindowInteropHelper(this).Handle, SystemService.IsWindowsAppDarkMode()); }
            catch { }
        };
    }

    private void BtnConfirm_Click(object sender, RoutedEventArgs e) { DialogResult = true; Close(); }
    private void BtnCancel_Click(object sender, RoutedEventArgs e) { DialogResult = false; Close(); }
}
