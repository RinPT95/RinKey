using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using RinKey.Interop;
using RinKey.Services;

namespace RinKey.UI;

public partial class RestoreConfirmWindow : Window
{
    public string EditedText { get; private set; }

    public RestoreConfirmWindow(string rawText, string restoredText)
    {
        InitializeComponent();
        EditedText = restoredText;
        TxtRawPreview.Text = rawText;
        TxtRestoredPreview.Text = restoredText;
        SourceInitialized += (_, _) =>
        {
            try
            {
                bool dark = Application.Current is App a
                    ? SystemService.ResolveShouldUseDarkTheme(a.Settings.ThemeMode)
                    : SystemService.IsWindowsAppDarkMode();
                NativeMethods.ApplyDarkTitleBar(new WindowInteropHelper(this).Handle, dark);
            }
            catch { }
        };
        Loaded += (_, _) =>
        {
            WindowZoomAnimator.ZoomIn(RootRestoreBorder);
            TxtRestoredPreview.Focus();
            TxtRestoredPreview.CaretIndex = TxtRestoredPreview.Text.Length;
        };
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
            DragMove();
    }

    private void TxtRestoredPreview_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Shift) == 0)
        {
            e.Handled = true;
            ConfirmAndClose();
        }
        else if (e.Key == Key.Escape)
        {
            e.Handled = true;
            DialogResult = false;
            Close();
        }
    }

    private void ConfirmAndClose()
    {
        EditedText = TxtRestoredPreview.Text;
        DialogResult = true;
        Close();
    }

    private void BtnConfirm_Click(object sender, RoutedEventArgs e) => ConfirmAndClose();
    private void BtnCancel_Click(object sender, RoutedEventArgs e) { DialogResult = false; Close(); }
}
