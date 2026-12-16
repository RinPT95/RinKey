using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using RinKey.Interop;
using RinKey.Services;

namespace RinKey.UI;

public partial class TargetPickerWindow : Window
{
    private bool _isCapturing;
    public string SelectedProcessName { get; private set; } = string.Empty;

    public TargetPickerWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) =>
        {
            try
            {
                bool dark = Application.Current is App a
                    ? SystemService.ResolveShouldUseDarkTheme(a.Settings.ThemeMode)
                    : SystemService.IsWindowsAppDarkMode();
                var hwnd = new WindowInteropHelper(this).Handle;
                NativeMethods.ApplyDarkTitleBar(hwnd, dark);
            }
            catch { }
        };
        Loaded += (_, _) => WindowZoomAnimator.ZoomIn(RootPickerBorder);
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    private void BtnCrosshair_MouseDown(object sender, MouseButtonEventArgs e)
    {
        _isCapturing = true;
        BtnCrosshair.CaptureMouse();
        Cursor = Cursors.Cross;
    }

    private void BtnCrosshair_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_isCapturing) return;
        try
        {
            if (NativeMethods.GetCursorPos(out var pt))
            {
                IntPtr hwnd = NativeMethods.WindowFromPoint(pt);
                IntPtr root = NativeMethods.GetAncestor(hwnd, NativeMethods.GA_ROOT);
                if (root != IntPtr.Zero) hwnd = root;

                string proc = NativeMethods.GetProcessNameFromWindow(hwnd);
                if (!string.IsNullOrEmpty(proc) && !proc.Equals("RinKey.exe", StringComparison.OrdinalIgnoreCase))
                {
                    SelectedProcessName = proc;
                    TxtDetectedExe.Text = proc;
                }
            }
        }
        catch { }
    }

    private void BtnCrosshair_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isCapturing) return;
        _isCapturing = false;
        BtnCrosshair.ReleaseMouseCapture();
        Cursor = Cursors.Arrow;
    }

    private void BtnOk_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = !string.IsNullOrEmpty(SelectedProcessName);
        Close();
    }

    private void BtnCancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
