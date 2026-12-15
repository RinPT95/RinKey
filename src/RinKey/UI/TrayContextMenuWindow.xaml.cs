using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using RinKey.Core;
using RinKey.Models;
using RinKey.Services;

namespace RinKey.UI;

public partial class TrayContextMenuWindow : Window
{
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_NOACTIVATE = 0x08000000;

    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    private readonly App _app;
    private readonly Button[] _navigableButtons;
    private readonly DispatcherTimer _submenuCloseTimer;
    private int _focusedIndex = -1;
    private int _activeSubmenuIndex = -1;
    private double _submenuOffsetDipY;
    private bool _preferSubmenuLeft;

    public TrayContextMenuWindow(App app)
    {
        _app = app;
        InitializeComponent();

        _navigableButtons = new[]
        {
            BtnCtxOpenDashboard,
            BtnCtxVie,
            BtnCtxEng,
            BtnCtxMethod,
            BtnCtxEncoding,
            BtnCtxMechanism,
            BtnCtxQuickOptions,
            BtnCtxRestart,
            BtnCtxExit
        };

        foreach (var popup in new[] { SubPopupMethod, SubPopupEncoding, SubPopupMechanism, SubPopupQuickOptions })
        {
            popup.CustomPopupPlacementCallback = PlaceSubmenuHorizontally;
            popup.Opened += ApplyPopupNoActivate;
        }

        _submenuCloseTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(170) };
        _submenuCloseTimer.Tick += (_, _) =>
        {
            _submenuCloseTimer.Stop();
            if (!IsPointerInSubmenuZone())
                HideAllSubmenus();
        };
    }

    /// <summary>
    /// Pure DPI-aware screen-edge overflow clamping algorithm for System Tray Context Menu &amp; horizontal submenus.
    /// Automatically flips upward near taskbar and flips submenu opening direction near right screen boundary.
    /// </summary>
    public static (double Left, double Top, bool OpenSubmenuLeft) CalculateMenuPlacement(
        double cursorDipX,
        double cursorDipY,
        double menuWidth,
        double menuHeight,
        double submenuWidth,
        Rect workAreaDip)
    {
        const double edgePad = 6.0;
        double safeWidth = Math.Max(180, menuWidth);
        double safeHeight = Math.Max(160, menuHeight);

        // Horizontal clamp: open rightward from cursor unless overflowing right edge, then flip left
        double left = cursorDipX;
        if (left + safeWidth > workAreaDip.Right - edgePad)
        {
            left = cursorDipX - safeWidth;
        }
        left = Math.Clamp(left, workAreaDip.Left + edgePad, Math.Max(workAreaDip.Left + edgePad, workAreaDip.Right - safeWidth - edgePad));

        // Vertical clamp: open upward when near bottom taskbar, else downward, clamped strictly inside workAreaDip
        double top = cursorDipY;
        if (top + safeHeight > workAreaDip.Bottom - edgePad)
        {
            top = cursorDipY - safeHeight;
        }
        top = Math.Clamp(top, workAreaDip.Top + edgePad, Math.Max(workAreaDip.Top + edgePad, workAreaDip.Bottom - safeHeight - edgePad));

        bool openSubmenuLeft = (left + safeWidth + submenuWidth + edgePad) > workAreaDip.Right;
        return (left, top, openSubmenuLeft);
    }

    private static void ApplyPopupNoActivate(object? sender, EventArgs e)
    {
        try
        {
            if (sender is Popup p && p.Child != null &&
                PresentationSource.FromVisual(p.Child) is System.Windows.Interop.HwndSource src &&
                src.Handle != IntPtr.Zero)
            {
                int ex = Interop.NativeMethods.GetWindowLong(src.Handle, GWL_EXSTYLE);
                SetWindowLong(src.Handle, GWL_EXSTYLE, ex | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW);
            }
        }
        catch { }
    }

    public void ShowAtCursor()
    {
        HideAllSubmenus();
        _focusedIndex = -1;
        RefreshMenuState();
        PositionAtCursor();
        Show();
        Activate();
        // v2.8.4: zoom-in open effect from the cursor side of the menu.
        WindowZoomAnimator.ZoomIn(RootMenuBorder, new Point(0.5, 1.0), fromScale: 0.9);
        Dispatcher.BeginInvoke(PositionAtCursor);
    }

    /// <param name="animated">true for passive dismissals (click-away / Esc) → zoom-out; menu commands hide instantly
    /// so focus returns to the target application before the command runs.</param>
    public void HideMenu(bool animated = false)
    {
        _submenuCloseTimer.Stop();
        HideAllSubmenus();
        if (animated && IsVisible)
        {
            WindowZoomAnimator.ZoomOut(RootMenuBorder, Hide, new Point(0.5, 1.0), toScale: 0.9);
            return;
        }
        WindowZoomAnimator.Reset(RootMenuBorder);
        Hide();
    }

    public void OpenSubmenuForSnapshot(int subIndex)
    {
        RefreshMenuState();
        UpdateLayout();
        switch (subIndex)
        {
            case 0: OpenSubmenu(SubPopupMethod, BtnCtxMethod, 0); break;
            case 1: OpenSubmenu(SubPopupEncoding, BtnCtxEncoding, 1); break;
            case 2: OpenSubmenu(SubPopupMechanism, BtnCtxMechanism, 2); break;
            default: OpenSubmenu(SubPopupQuickOptions, BtnCtxQuickOptions, 3); break;
        }
    }

    public Border? GetActiveSubmenuBorder(int subIndex) => subIndex switch
    {
        0 => BdSubMethod,
        1 => BdSubEncoding,
        2 => BdSubMechanism,
        _ => BdSubQuickOptions
    };

    private void PositionAtCursor()
    {
        try
        {
            var (mousePx, wa) = RinKey.Interop.NativeMethods.GetCursorMonitorWorkArea();

            var source = PresentationSource.FromVisual(this);
            double scaleX = source?.CompositionTarget?.TransformFromDevice.M11 ?? 1.0;
            double scaleY = source?.CompositionTarget?.TransformFromDevice.M22 ?? 1.0;

            var workAreaDip = new Rect(wa.Left * scaleX, wa.Top * scaleY, (wa.Right - wa.Left) * scaleX, (wa.Bottom - wa.Top) * scaleY);
            double menuW = ActualWidth > 10 ? ActualWidth : Width;
            double menuH = ActualHeight > 10 ? ActualHeight : 356;

            var (left, top, openLeft) = CalculateMenuPlacement(
                mousePx.X * scaleX,
                mousePx.Y * scaleY,
                menuW,
                menuH,
                submenuWidth: 232,
                workAreaDip);

            _preferSubmenuLeft = openLeft;
            Left = left;
            Top = top;
        }
        catch
        {
            var wa = SystemParameters.WorkArea;
            double menuH = ActualHeight > 10 ? ActualHeight : 356;
            Left = Math.Max(wa.Left + 6, wa.Right - Width - 10);
            Top = Math.Max(wa.Top + 6, wa.Bottom - menuH - 10);
            _preferSubmenuLeft = true;
        }
    }

    private CustomPopupPlacement[] PlaceSubmenuHorizontally(Size popupSize, Size targetSize, Point offset)
    {
        var source = PresentationSource.FromVisual(this);
        double scaleX = source?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
        double scaleY = source?.CompositionTarget?.TransformToDevice.M22 ?? 1.0;

        double gapPx = 2.0 * scaleX;
        double leftX = -popupSize.Width - gapPx;
        double rightX = targetSize.Width + gapPx;
        double clampedY = Math.Clamp(_submenuOffsetDipY * scaleY, 0, Math.Max(0, targetSize.Height - popupSize.Height));

        var placeLeft = new CustomPopupPlacement(new Point(leftX, clampedY), PopupPrimaryAxis.Horizontal);
        var placeRight = new CustomPopupPlacement(new Point(rightX, clampedY), PopupPrimaryAxis.Horizontal);

        return _preferSubmenuLeft
            ? new[] { placeLeft, placeRight }
            : new[] { placeRight, placeLeft };
    }

    public void RefreshMenuState()
    {
        var s = _app.Settings;
        bool en = s.Language == UiLanguage.English;
        bool isV = _app.HookService.IsEffectiveVietnamese;
        bool isAdmin = SystemService.IsRunningAsAdministrator();

        TxtCtxHeader.Text = isAdmin
            ? $"RinKey v{SystemService.CurrentVersion} (Admin)"
            : $"RinKey v{SystemService.CurrentVersion}";

        TxtCtxOpenDashboard.Text = en ? "Open Detailed Dashboard" : "Mở giao diện chi tiết";
        TxtCtxVie.Text = "Vie (V)";
        TxtCtxEng.Text = "Eng (E)";

        string hkText = s.ToggleEvHotkey.ToDisplayString().Replace(" + ", "+");
        TxtCtxVieHotkey.Text = hkText;
        TxtCtxEngHotkey.Text = hkText;

        ChkMarkVie.Text = isV ? "✓" : string.Empty;
        ChkMarkEng.Text = !isV ? "✓" : string.Empty;
        TxtCtxVie.FontWeight = isV ? FontWeights.Bold : FontWeights.Normal;
        TxtCtxEng.FontWeight = !isV ? FontWeights.Bold : FontWeights.Normal;

        string methodName = FormatMethodLabel(s.InputMethod, en);
        TxtCtxMethod.Text = en ? $"Method: {methodName}" : $"Kiểu gõ: {methodName}";
        TxtCtxEncoding.Text = en
            ? $"Charset: {EncodingConverter.GetEncodingDisplayName(s.Encoding)}"
            : $"Bảng mã: {EncodingConverter.GetEncodingDisplayName(s.Encoding)}";
        TxtCtxMechanism.Text = en
            ? $"Engine: {(s.Mechanism == EngineMechanism.Hook ? "Hook" : "IME")}"
            : $"Cơ chế: {(s.Mechanism == EngineMechanism.Hook ? "Hook" : "IME")}";

        TxtCtxQuickOptions.Text = en ? "Quick Options" : "Tùy chọn nhanh";
        TxtCtxRestart.Text = en ? "Restart Engine" : "Khởi động lại engine";
        TxtCtxExit.Text = en ? "Exit RinKey" : "Thoát RinKey";

        RebuildSubmenus(s, en);
    }

    private static string FormatMethodLabel(InputMethodType method, bool en) => method switch
    {
        InputMethodType.Telex => "Telex",
        InputMethodType.Vni => "VNI",
        InputMethodType.Viqr => "VIQR",
        InputMethodType.SimpleTelex1 => en ? "Simple Telex" : "Telex đơn giản",
        InputMethodType.SimpleTelex2 => en ? "Simple Telex 2" : "Telex đơn giản 2",
        InputMethodType.TelexVni => "Telex + VNI",
        InputMethodType.Custom => en ? "Custom" : "Tự định nghĩa",
        _ => method.ToString()
    };

    private void RebuildSubmenus(AppSettings s, bool en)
    {
        var itemStyle = (Style)Resources["CtxMenuItemButton"];
        var greenBrush = (Brush)FindResource("GreenVBrush");
        var dividerBrush = (Brush)FindResource("BorderSubtleBrush");

        // 1. Input Methods
        StackSubMethod.Children.Clear();
        foreach (var m in new[]
                 {
                     InputMethodType.Telex,
                     InputMethodType.Vni,
                     InputMethodType.Viqr,
                     InputMethodType.SimpleTelex1,
                     InputMethodType.TelexVni,
                     InputMethodType.Custom
                 })
        {
            var captured = m;
            StackSubMethod.Children.Add(CreateCheckSubItem(
                FormatMethodLabel(m, en),
                s.InputMethod == m,
                itemStyle,
                greenBrush,
                () =>
                {
                    _app.Settings.InputMethod = captured;
                    _app.SaveAndRefreshAll();
                    HideMenu();
                }));
        }

        // 2. Popular Charsets + More
        StackSubEncoding.Children.Clear();
        foreach (var enc in new[]
                 {
                     CharacterEncodingType.Unicode,
                     CharacterEncodingType.VniWindows,
                     CharacterEncodingType.Tcvn3Abc,
                     CharacterEncodingType.UnicodeCompound,
                     CharacterEncodingType.Viqr,
                     CharacterEncodingType.Cp1258
                 })
        {
            var captured = enc;
            StackSubEncoding.Children.Add(CreateCheckSubItem(
                EncodingConverter.GetEncodingDisplayName(enc),
                s.Encoding == enc,
                itemStyle,
                greenBrush,
                () =>
                {
                    _app.Settings.Encoding = captured;
                    _app.SaveAndRefreshAll();
                    HideMenu();
                }));
        }
        StackSubEncoding.Children.Add(new Border { Height = 1, Background = dividerBrush, Margin = new Thickness(4, 3, 4, 3) });
        StackSubEncoding.Children.Add(CreateCheckSubItem(
            en ? "All 18 Charsets..." : "Tất cả 18 bảng mã...",
            false,
            itemStyle,
            greenBrush,
            () =>
            {
                HideMenu();
                _app.ShowMainWindow(tabIndex: 0);
            }));

        // 3. Engine Mechanism
        StackSubMechanism.Children.Clear();
        StackSubMechanism.Children.Add(CreateCheckSubItem(
            en ? "Hook (Direct Injection)" : "Hook (Gửi phím trực tiếp)",
            s.Mechanism == EngineMechanism.Hook,
            itemStyle,
            greenBrush,
            () =>
            {
                _app.Settings.Mechanism = EngineMechanism.Hook;
                _app.SaveAndRefreshAll();
                HideMenu();
            }));
        StackSubMechanism.Children.Add(CreateCheckSubItem(
            en ? "IME (Composition Overlay)" : "IME (Cửa sổ gạch chân)",
            s.Mechanism == EngineMechanism.Ime,
            itemStyle,
            greenBrush,
            () =>
            {
                _app.Settings.Mechanism = EngineMechanism.Ime;
                _app.SaveAndRefreshAll();
                HideMenu();
            }));

        // 4. Quick Options
        StackSubQuickOptions.Children.Clear();
        StackSubQuickOptions.Children.Add(CreateCheckSubItem(
            en ? "Smart Spell Check" : "Kiểm tra chính tả",
            s.SpellCheck,
            itemStyle,
            greenBrush,
            () =>
            {
                _app.Settings.SpellCheck = !_app.Settings.SpellCheck;
                _app.SaveAndRefreshAll();
                RefreshMenuState();
            }));
        StackSubQuickOptions.Children.Add(CreateCheckSubItem(
            en ? "Enable Macros" : "Cho phép gõ tắt",
            s.MacroEnabled,
            itemStyle,
            greenBrush,
            () =>
            {
                _app.Settings.MacroEnabled = !_app.Settings.MacroEnabled;
                _app.SaveAndRefreshAll();
                RefreshMenuState();
            }));
        StackSubQuickOptions.Children.Add(CreateCheckSubItem(
            en ? "Remember Vie/Eng per App" : "Nhớ Vie / Eng theo App",
            s.AutoRememberPerAppState,
            itemStyle,
            greenBrush,
            () =>
            {
                _app.Settings.AutoRememberPerAppState = !_app.Settings.AutoRememberPerAppState;
                _app.SaveAndRefreshAll();
                RefreshMenuState();
            }));
        StackSubQuickOptions.Children.Add(CreateCheckSubItem(
            en ? "Start with Windows" : "Khởi động cùng Windows",
            s.StartWithWindows,
            itemStyle,
            greenBrush,
            async () =>
            {
                try
                {
                    bool next = !_app.Settings.StartWithWindows;
                    _app.Settings.StartWithWindows = next;
                    SettingsService.Save(_app.Settings);
                    RefreshMenuState();
                    var (ok, msg) = await Task.Run(() => SystemService.ConfigureStartup(next, _app.Settings.RunAsAdmin));
                    if (!ok)
                    {
                        _app.Settings.StartWithWindows = await Task.Run(() => SystemService.QueryStartupStatusBlocking().IsEnabled);
                        _app.ShowBalloon("RinKey — Khởi động cùng Windows", msg);
                    }
                    _app.SaveAndRefreshAll();
                }
                catch (Exception ex) { App.LogError("TrayContextMenuWindow.ToggleStartup", ex); }
            }));
        StackSubQuickOptions.Children.Add(new Border { Height = 1, Background = dividerBrush, Margin = new Thickness(4, 3, 4, 3) });
        StackSubQuickOptions.Children.Add(CreateCheckSubItem(
            en ? "Quick Convert Clipboard" : "Chuyển mã nhanh Clipboard",
            false,
            itemStyle,
            greenBrush,
            () =>
            {
                HideMenu();
                _app.RunClipboardConversion();
            }));
        StackSubQuickOptions.Children.Add(CreateCheckSubItem(
            en ? "Clean C: Drive Cache" : "Dọn bộ nhớ đệm ổ C",
            false,
            itemStyle,
            greenBrush,
            async () =>
            {
                try
                {
                    HideMenu();
                    var (removed, freed) = await Task.Run(() => SystemService.CleanStaleTempCache(silentAutoRun: false));
                    double mb = freed / (1024.0 * 1024.0);
                    _app.ShowBalloon("RinKey — Dọn ổ C",
                        removed > 0
                            ? $"Đã dọn {removed} mục tạm ({mb:F1} MB)!"
                            : "Ổ đĩa C đã sạch gọn!");
                }
                catch (Exception ex) { App.LogError("TrayContextMenuWindow.CleanCache", ex); }
            }));
    }

    private static Button CreateCheckSubItem(string text, bool isChecked, Style style, Brush checkBrush, Action onClick)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var chk = new TextBlock
        {
            Text = isChecked ? "✓" : string.Empty,
            FontWeight = FontWeights.Bold,
            Foreground = checkBrush,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(chk, 0);

        var lbl = new TextBlock
        {
            Text = text,
            FontWeight = isChecked ? FontWeights.SemiBold : FontWeights.Normal,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(lbl, 1);

        grid.Children.Add(chk);
        grid.Children.Add(lbl);

        var btn = new Button { Style = style, Content = grid, Focusable = false };
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private void OpenSubmenu(Popup targetPopup, Button triggerButton, int subIndex)
    {
        _submenuCloseTimer.Stop();
        _activeSubmenuIndex = subIndex;

        try
        {
            if (RootMenuBorder.ActualHeight > 10)
            {
                Point rel = triggerButton.TranslatePoint(new Point(0, -6), RootMenuBorder);
                _submenuOffsetDipY = Math.Max(0, rel.Y);
            }
        }
        catch
        {
            _submenuOffsetDipY = 120;
        }

        foreach (var p in new[] { SubPopupMethod, SubPopupEncoding, SubPopupMechanism, SubPopupQuickOptions })
        {
            if (p != targetPopup) p.IsOpen = false;
        }

        if (!targetPopup.IsOpen)
        {
            targetPopup.IsOpen = true;
        }
        else
        {
            double prev = targetPopup.HorizontalOffset;
            targetPopup.HorizontalOffset = prev + 0.01;
            targetPopup.HorizontalOffset = prev;
        }
    }

    public void HideAllSubmenus()
    {
        _activeSubmenuIndex = -1;
        SubPopupMethod.IsOpen = false;
        SubPopupEncoding.IsOpen = false;
        SubPopupMechanism.IsOpen = false;
        SubPopupQuickOptions.IsOpen = false;
    }

    private bool IsPointerInSubmenuZone()
    {
        return BtnCtxMethod.IsMouseOver || BtnCtxEncoding.IsMouseOver || BtnCtxMechanism.IsMouseOver || BtnCtxQuickOptions.IsMouseOver ||
               BdSubMethod.IsMouseOver || BdSubEncoding.IsMouseOver || BdSubMechanism.IsMouseOver || BdSubQuickOptions.IsMouseOver;
    }

    private void CloseSubmenus_MouseEnter(object sender, MouseEventArgs e)
    {
        _submenuCloseTimer.Stop();
        HideAllSubmenus();
    }

    private void BtnCtxMethod_MouseEnter(object sender, MouseEventArgs e) => OpenSubmenu(SubPopupMethod, BtnCtxMethod, 0);
    private void BtnCtxEncoding_MouseEnter(object sender, MouseEventArgs e) => OpenSubmenu(SubPopupEncoding, BtnCtxEncoding, 1);
    private void BtnCtxMechanism_MouseEnter(object sender, MouseEventArgs e) => OpenSubmenu(SubPopupMechanism, BtnCtxMechanism, 2);
    private void BtnCtxQuickOptions_MouseEnter(object sender, MouseEventArgs e) => OpenSubmenu(SubPopupQuickOptions, BtnCtxQuickOptions, 3);

    private void BtnCtxMethod_Click(object sender, RoutedEventArgs e) => OpenSubmenu(SubPopupMethod, BtnCtxMethod, 0);
    private void BtnCtxEncoding_Click(object sender, RoutedEventArgs e) => OpenSubmenu(SubPopupEncoding, BtnCtxEncoding, 1);
    private void BtnCtxMechanism_Click(object sender, RoutedEventArgs e) => OpenSubmenu(SubPopupMechanism, BtnCtxMechanism, 2);
    private void BtnCtxQuickOptions_Click(object sender, RoutedEventArgs e) => OpenSubmenu(SubPopupQuickOptions, BtnCtxQuickOptions, 3);

    private void SubmenuTrigger_MouseLeave(object sender, MouseEventArgs e)
    {
        _submenuCloseTimer.Stop();
        _submenuCloseTimer.Start();
    }

    private void SubPanel_MouseEnter(object sender, MouseEventArgs e) => _submenuCloseTimer.Stop();

    private void SubPanel_MouseLeave(object sender, MouseEventArgs e)
    {
        _submenuCloseTimer.Stop();
        _submenuCloseTimer.Start();
    }

    private void Window_Deactivated(object sender, EventArgs e) => HideMenu(animated: true);

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Escape:
                if (_activeSubmenuIndex >= 0) HideAllSubmenus();
                else HideMenu(animated: true);
                e.Handled = true;
                break;

            case Key.Down:
                _focusedIndex = (_focusedIndex + 1) % _navigableButtons.Length;
                _navigableButtons[_focusedIndex].Focus();
                e.Handled = true;
                break;

            case Key.Up:
                _focusedIndex = _focusedIndex <= 0 ? _navigableButtons.Length - 1 : _focusedIndex - 1;
                _navigableButtons[_focusedIndex].Focus();
                e.Handled = true;
                break;

            case Key.Right:
                if (_focusedIndex == 3) { OpenSubmenu(SubPopupMethod, BtnCtxMethod, 0); e.Handled = true; }
                else if (_focusedIndex == 4) { OpenSubmenu(SubPopupEncoding, BtnCtxEncoding, 1); e.Handled = true; }
                else if (_focusedIndex == 5) { OpenSubmenu(SubPopupMechanism, BtnCtxMechanism, 2); e.Handled = true; }
                else if (_focusedIndex == 6) { OpenSubmenu(SubPopupQuickOptions, BtnCtxQuickOptions, 3); e.Handled = true; }
                break;

            case Key.Left:
                if (_activeSubmenuIndex >= 0) { HideAllSubmenus(); e.Handled = true; }
                break;
        }
    }

    private void BtnCtxOpenDashboard_Click(object sender, RoutedEventArgs e)
    {
        HideMenu();
        _app.ShowMainWindow();
    }

    private void BtnCtxVie_Click(object sender, RoutedEventArgs e)
    {
        _app.HookService.SetVietnameseEnabled(true);
        HideMenu();
    }

    private void BtnCtxEng_Click(object sender, RoutedEventArgs e)
    {
        _app.HookService.SetVietnameseEnabled(false);
        HideMenu();
    }

    private void BtnCtxRestart_Click(object sender, RoutedEventArgs e)
    {
        HideMenu();
        _app.HookService.ResetEngineAndHook();
    }

    private void BtnCtxExit_Click(object sender, RoutedEventArgs e)
    {
        HideMenu();
        _app.ExitApplication();
    }
}
