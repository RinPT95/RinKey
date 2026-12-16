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

public partial class TrayPopupWindow : Window
{
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_NOACTIVATE = 0x08000000;

    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    private static readonly Geometry SunIconGeo = ParseFrozenGeometry("M 8,3.2 A 4.8,4.8 0 1,1 7.99,3.2 Z M 8,0.5 L 8,2 M 8,14 L 8,15.5 M 0.5,8 L 2,8 M 14,8 L 15.5,8 M 2.7,2.7 L 3.8,3.8 M 12.2,12.2 L 13.3,13.3 M 13.3,2.7 L 12.2,3.8 M 3.8,12.2 L 2.7,13.3");
    private static readonly Geometry MoonIconGeo = ParseFrozenGeometry("M 12.2,9.8 A 5.5,5.5 0 0,1 6.2,3.8 A 5.5,5.5 0 1,0 12.2,9.8 Z");

    private static Geometry ParseFrozenGeometry(string pathData)
    {
        var g = Geometry.Parse(pathData);
        if (g.CanFreeze) g.Freeze();
        return g;
    }

    private readonly App _app;
    private readonly DispatcherTimer _flyoutCloseTimer;
    private double _activeFlyoutOffsetDipY;

    public TrayPopupWindow(App app)
    {
        _app = app;
        InitializeComponent();

        PopupTools.CustomPopupPlacementCallback = PlaceFlyoutHorizontally;
        PopupDict.CustomPopupPlacementCallback = PlaceFlyoutHorizontally;
        PopupSystem.CustomPopupPlacementCallback = PlaceFlyoutHorizontally;

        PopupTools.Opened += ApplyPopupNoActivate;
        PopupDict.Opened += ApplyPopupNoActivate;
        PopupSystem.Opened += ApplyPopupNoActivate;

        _flyoutCloseTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) };
        _flyoutCloseTimer.Tick += (_, _) =>
        {
            _flyoutCloseTimer.Stop();
            if (!IsPointerInFlyoutZone())
                HideAllFlyouts();
        };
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

    public void ShowNearTray()
    {
        HideAllFlyouts();
        RefreshState();
        PositionAboveTaskbar();
        Show();
        Activate();
        // v2.8.4: zoom out from the tray corner (bottom-right).
        WindowZoomAnimator.ZoomIn(RootPopupBorder, new Point(1.0, 1.0), fromScale: 0.88);
        Dispatcher.BeginInvoke(PositionAboveTaskbar);
    }

    /// <param name="animated">true for passive dismissals (click-away / tray icon toggle) → zoom back into the tray.
    /// Action buttons keep the instant hide so keyboard focus returns to the target app immediately.</param>
    public void HidePopup(bool animated = false)
    {
        _flyoutCloseTimer.Stop();
        HideAllFlyouts();
        if (animated && IsVisible)
        {
            WindowZoomAnimator.ZoomOut(RootPopupBorder, Hide, new Point(1.0, 1.0), toScale: 0.88);
            return;
        }
        WindowZoomAnimator.Reset(RootPopupBorder);
        Hide();
    }

    public void OpenFlyoutForSnapshot(int groupIndex)
    {
        RefreshState();
        UpdateLayout();
        switch (groupIndex)
        {
            case 0: OpenFlyout(PopupTools, BtnFlyoutTools, 0); break;
            case 1: OpenFlyout(PopupDict, BtnFlyoutDict, 1); break;
            default: OpenFlyout(PopupSystem, BtnFlyoutSystem, 2); break;
        }
    }

    public Border? GetActiveFlyoutBorder(int groupIndex) => groupIndex switch
    {
        0 => BdFlyoutTools,
        1 => BdFlyoutDict,
        _ => BdFlyoutSystem
    };

    private CustomPopupPlacement[] PlaceFlyoutHorizontally(Size popupSize, Size targetSize, Point offset)
    {
        var source = PresentationSource.FromVisual(this);
        double scaleX = source?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
        double scaleY = source?.CompositionTarget?.TransformToDevice.M22 ?? 1.0;

        double gapPx = 2.0 * scaleX;
        double leftX = -popupSize.Width - gapPx;
        double rightX = targetSize.Width + gapPx;
        double clampedY = Math.Clamp(_activeFlyoutOffsetDipY * scaleY, 0, Math.Max(0, targetSize.Height - popupSize.Height));

        var placeLeft = new CustomPopupPlacement(new Point(leftX, clampedY), PopupPrimaryAxis.Horizontal);
        var placeRight = new CustomPopupPlacement(new Point(rightX, clampedY), PopupPrimaryAxis.Horizontal);

        bool preferLeft = true;
        try
        {
            preferLeft = Left >= SystemParameters.WorkArea.Left + 320;
        }
        catch { }

        return preferLeft
            ? new[] { placeLeft, placeRight }
            : new[] { placeRight, placeLeft };
    }

    private int _activeFlyoutGroup = -1;

    private void OpenFlyout(Popup targetPopup, Button triggerButton, int groupIndex)
    {
        _flyoutCloseTimer.Stop();
        _activeFlyoutGroup = groupIndex;

        try
        {
            if (RootPopupBorder.ActualHeight > 10)
            {
                Point rel = triggerButton.TranslatePoint(new Point(0, -10), RootPopupBorder);
                _activeFlyoutOffsetDipY = Math.Max(0, rel.Y);
            }
        }
        catch
        {
            _activeFlyoutOffsetDipY = 180;
        }

        if (PopupTools != targetPopup) PopupTools.IsOpen = false;
        if (PopupDict != targetPopup) PopupDict.IsOpen = false;
        if (PopupSystem != targetPopup) PopupSystem.IsOpen = false;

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

        UpdateFlyoutRowHighlights();
    }

    public void HideAllFlyouts()
    {
        _activeFlyoutGroup = -1;
        PopupTools.IsOpen = false;
        PopupDict.IsOpen = false;
        PopupSystem.IsOpen = false;
        UpdateFlyoutRowHighlights();
    }

    private void UpdateFlyoutRowHighlights()
    {
        if (TryFindResource("AccentSubtleBrush") is not Brush activeBrush)
            return;
        BtnFlyoutTools.Background = _activeFlyoutGroup == 0 ? activeBrush : Brushes.Transparent;
        BtnFlyoutDict.Background = _activeFlyoutGroup == 1 ? activeBrush : Brushes.Transparent;
        BtnFlyoutSystem.Background = _activeFlyoutGroup == 2 ? activeBrush : Brushes.Transparent;
    }

    private bool IsPointerInFlyoutZone()
    {
        return BtnFlyoutTools.IsMouseOver || BtnFlyoutDict.IsMouseOver || BtnFlyoutSystem.IsMouseOver ||
               BdFlyoutTools.IsMouseOver || BdFlyoutDict.IsMouseOver || BdFlyoutSystem.IsMouseOver;
    }

    private void BtnFlyoutTools_MouseEnter(object sender, MouseEventArgs e) => OpenFlyout(PopupTools, BtnFlyoutTools, 0);
    private void BtnFlyoutDict_MouseEnter(object sender, MouseEventArgs e) => OpenFlyout(PopupDict, BtnFlyoutDict, 1);
    private void BtnFlyoutSystem_MouseEnter(object sender, MouseEventArgs e) => OpenFlyout(PopupSystem, BtnFlyoutSystem, 2);

    private void BtnFlyoutTools_Click(object sender, RoutedEventArgs e) => OpenFlyout(PopupTools, BtnFlyoutTools, 0);
    private void BtnFlyoutDict_Click(object sender, RoutedEventArgs e) => OpenFlyout(PopupDict, BtnFlyoutDict, 1);
    private void BtnFlyoutSystem_Click(object sender, RoutedEventArgs e) => OpenFlyout(PopupSystem, BtnFlyoutSystem, 2);

    private void FlyoutTrigger_MouseLeave(object sender, MouseEventArgs e)
    {
        _flyoutCloseTimer.Stop();
        _flyoutCloseTimer.Start();
    }

    private void FlyoutPanel_MouseEnter(object sender, MouseEventArgs e) => _flyoutCloseTimer.Stop();

    private void FlyoutPanel_MouseLeave(object sender, MouseEventArgs e)
    {
        _flyoutCloseTimer.Stop();
        _flyoutCloseTimer.Start();
    }

    private void NonFlyoutArea_MouseEnter(object sender, MouseEventArgs e)
    {
        _flyoutCloseTimer.Stop();
        HideAllFlyouts();
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            if (PopupTools.IsOpen || PopupDict.IsOpen || PopupSystem.IsOpen)
                HideAllFlyouts();
            else
                HidePopup();
            e.Handled = true;
        }
    }

    private void PositionAboveTaskbar()
    {
        try
        {
            var (mousePx, wa) = RinKey.Interop.NativeMethods.GetCursorMonitorWorkArea();

            var source = PresentationSource.FromVisual(this);
            double scaleX = source?.CompositionTarget?.TransformFromDevice.M11 ?? 1.0;
            double scaleY = source?.CompositionTarget?.TransformFromDevice.M22 ?? 1.0;

            double waLeft = wa.Left * scaleX;
            double waTop = wa.Top * scaleY;
            double waRight = wa.Right * scaleX;
            double waBottom = wa.Bottom * scaleY;
            double h = ActualHeight > 10 ? ActualHeight : 430;

            double targetLeft = Math.Clamp(mousePx.X * scaleX - Width / 2.0, waLeft + 6, Math.Max(waLeft + 6, waRight - Width - 8));
            double targetTop = Math.Max(waTop + 6, waBottom - h - 8);

            Left = targetLeft;
            Top = targetTop;
        }
        catch
        {
            var workArea = SystemParameters.WorkArea;
            double h = ActualHeight > 10 ? ActualHeight : 430;
            Left = Math.Max(workArea.Left + 6, workArea.Right - Width - 8);
            Top = Math.Max(workArea.Top + 6, workArea.Bottom - h - 6);
        }
    }

    private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (IsVisible) PositionAboveTaskbar();
    }

    public void RefreshState()
    {
        var s = _app.Settings;
        bool en = s.Language == UiLanguage.English;
        TxtPopupVersion.Text = $"v{SystemService.CurrentVersion}";
        bool isV = _app.HookService.IsEffectiveVietnamese;
        bool isDark = SystemService.ResolveShouldUseDarkTheme(s.ThemeMode);

        var greenBrush = (Brush)FindResource("GreenVBrush");
        var greenPill = (Brush)FindResource("GreenVPillBrush");
        var greenSubtle = (Brush)FindResource("GreenVSubtleBrush");
        var redBrush = (Brush)FindResource("RedEBrush");
        var redSubtle = (Brush)FindResource("RedESubtleBrush");
        var slateEBrush = (Brush)FindResource("SlateEBrush");
        var hookPill = (Brush)FindResource("HookPillBrush");
        var accentBrush = (Brush)FindResource("AccentBrush");
        var accentSubtle = (Brush)FindResource("AccentSubtleBrush");
        var accentText = (Brush)FindResource("AccentTextBrush");
        var cardBrush = (Brush)FindResource("CardBrush");
        var textPrimary = (Brush)FindResource("TextPrimaryBrush");
        var textSecondary = (Brush)FindResource("TextSecondaryBrush");

        Brush vPillBrush = s.TrayIconPreset switch
        {
            TrayColorPreset.Blue => hookPill,
            TrayColorPreset.Red => redBrush,
            _ => greenPill
        };
        Brush vTextBrush = s.TrayIconPreset switch
        {
            TrayColorPreset.Blue => accentBrush,
            TrayColorPreset.Red => redBrush,
            _ => greenBrush
        };
        Brush vSubtleBrush = s.TrayIconPreset switch
        {
            TrayColorPreset.Blue => accentSubtle,
            TrayColorPreset.Red => redSubtle,
            _ => greenSubtle
        };

        var activePillRim = TryFindResource("ActivePillRimBrush") as Brush ?? accentBrush;
        var greenRim = TryFindResource("GreenVRimBrush") as Brush ?? greenBrush;
        var cardRim = TryFindResource("CardRimBorderBrush") as Brush ?? Brushes.Transparent;
        Brush vRimBrush = s.TrayIconPreset switch
        {
            TrayColorPreset.Blue => activePillRim,
            TrayColorPreset.Red => redBrush,
            _ => greenRim
        };

        if (PathPopupTheme != null)
            PathPopupTheme.Data = isDark ? SunIconGeo : MoonIconGeo;
        BdPopupLiveState.Background = isV ? vSubtleBrush : (Brush)FindResource("SegmentBgBrush");
        BdPopupLiveState.BorderBrush = isV ? vRimBrush : cardRim;
        TxtPopupLiveState.Text = isV ? "● Vie" : "● Eng";
        TxtPopupLiveState.Foreground = isV ? vTextBrush : textSecondary;

        BtnModeV.Content = "V · Vie";
        BtnModeE.Content = "E · Eng";
        SetSegPill(BtnModeV, isV, vPillBrush, Brushes.White, textPrimary, vRimBrush);
        SetSegPill(BtnModeE, !isV, slateEBrush, Brushes.White, textPrimary, activePillRim);

        bool isHook = s.Mechanism == EngineMechanism.Hook;
        SetSegPill(BtnMechHook, isHook, hookPill, Brushes.White, textPrimary, activePillRim);
        SetSegPill(BtnMechIme, !isHook, hookPill, Brushes.White, textPrimary, activePillRim);

        LblPopupMethod.Text = en ? "INPUT METHOD" : "KIỂU GÕ";
        LblPopupEncoding.Text = en ? "ENCODING" : "BẢNG MÃ";
        BtnOtherMethod.Content = en ? "More ▾" : "Khác ▾";
        BtnEncOther.Content = en ? "More ▾" : "Khác ▾";

        SetPillActive(BtnTelex, s.InputMethod == InputMethodType.Telex, hookPill, Brushes.White, cardBrush, textPrimary, activePillRim, cardRim);
        SetPillActive(BtnVni, s.InputMethod == InputMethodType.Vni, hookPill, Brushes.White, cardBrush, textPrimary, activePillRim, cardRim);
        SetPillActive(BtnOtherMethod, s.InputMethod is not (InputMethodType.Telex or InputMethodType.Vni), hookPill, Brushes.White, cardBrush, textPrimary, activePillRim, cardRim);
        TxtInputMethodHint.Text = en ? $"Method: {s.InputMethod}" : $"Đang dùng: {s.InputMethod}";

        SetPillActive(BtnEncUnicode, s.Encoding == CharacterEncodingType.Unicode, hookPill, Brushes.White, cardBrush, textPrimary, activePillRim, cardRim);
        SetPillActive(BtnEncVni, s.Encoding == CharacterEncodingType.VniWindows, hookPill, Brushes.White, cardBrush, textPrimary, activePillRim, cardRim);
        SetPillActive(BtnEncTcvn3, s.Encoding == CharacterEncodingType.Tcvn3Abc, hookPill, Brushes.White, cardBrush, textPrimary, activePillRim, cardRim);
        SetPillActive(BtnEncOther, s.Encoding is not (CharacterEncodingType.Unicode or CharacterEncodingType.VniWindows or CharacterEncodingType.Tcvn3Abc), hookPill, Brushes.White, cardBrush, textPrimary, activePillRim, cardRim);
        TxtEncodingHint.Text = EncodingConverter.GetEncodingDisplayName(s.Encoding);

        LblCardSpell.Text = en ? "Spell Check" : "Chính tả";
        LblCardMacro.Text = en ? "Macros" : "Gõ tắt";
        LblCardPerApp.Text = en ? "Per-App" : "Nhớ theo App";

        SetPillActive(BtnCardSpell, s.SpellCheck, accentSubtle, textPrimary, cardBrush, textPrimary, activePillRim, cardRim);
        SetPillActive(BtnCardMacro, s.MacroEnabled, accentSubtle, textPrimary, cardBrush, textPrimary, activePillRim, cardRim);
        SetPillActive(BtnCardPerApp, s.AutoRememberPerAppState, accentSubtle, textPrimary, cardBrush, textPrimary, activePillRim, cardRim);

        TxtSpellState.Text = s.SpellCheck ? (en ? "ON ✓" : "Đang bật ✓") : (en ? "OFF" : "Đang tắt");
        TxtSpellState.Foreground = s.SpellCheck ? greenBrush : textSecondary;
        TxtMacroState.Text = s.MacroEnabled ? (en ? "ON ✓" : "Đang bật ✓") : (en ? "OFF" : "Đang tắt");
        TxtMacroState.Foreground = s.MacroEnabled ? greenBrush : textSecondary;
        TxtPerAppState.Text = s.AutoRememberPerAppState ? (en ? "ON ✓" : "Đang bật ✓") : (en ? "OFF" : "Đang tắt");
        TxtPerAppState.Foreground = s.AutoRememberPerAppState ? greenBrush : textSecondary;

        // 3 Categorized Flyout Parent Rows & Submenu Items
        TxtFlyoutToolsLabel.Text = en ? "Text Tools, Fonts & CAD" : "Công cụ văn bản, Font & CAD";
        TxtFlyoutDictLabel.Text = en ? "Macros & 201 Phrases" : "Gõ tắt & Từ điển 201 cụm từ";
        TxtFlyoutSystemLabel.Text = en ? "System, Theme & Clean C:" : "Hệ thống, Giao diện & Dọn ổ C";

        HdrFlyoutTools.Text = en ? "TEXT TOOLS, FONTS & CAD" : "CÔNG CỤ VĂN BẢN, FONT & CAD";
        HdrFlyoutDict.Text = en ? "MACROS & PHRASE DICTIONARY" : "GÕ TẮT & TỪ ĐIỂN CHÍNH TẢ";
        HdrFlyoutSystem.Text = en ? "QUICK OPTIONS & SYSTEM" : "TÙY CHỌN NHANH & HỆ THỐNG";

        TxtConvertClipRow.Text = en ? "Quick Convert Clipboard" : "Chuyển mã nhanh Clipboard";
        TxtOpenConvRow.Text = en ? "Text & RTF Converter..." : "Công cụ chuyển mã văn bản...";
        TxtOpenFontMgr.Text = en ? "Font Manager & Google Fonts..." : "Trình quản lý Font chữ...";

        TxtOpenMacroRow.Text = en ? "Manage Macro Table..." : "Quản lý bảng gõ tắt...";
        TxtOpenRemoteBox.Text = en ? "Remote Shortcut Box..." : "Gõ tắt từ xa (Remote Shortcut)...";
        TxtOpenPhraseDict.Text = en ? "Phrase Dictionary (201+ rules)..." : "Từ điển 201 cụm từ...";

        TxtToggleGuiStyle.Text = s.UseModernGui
            ? (en ? "Switch to Compact View" : "Chuyển sang giao diện gọn")
            : (en ? "Switch to Modern View" : "Chuyển sang giao diện hiện đại");
        TxtToggleStartup.Text = s.StartWithWindows
            ? (en ? "Start with Windows: ON ✓" : "Khởi động cùng Windows: Đang bật ✓")
            : (en ? "Start with Windows: OFF" : "Khởi động cùng Windows: Đang tắt");
        TxtCleanTempCache.Text = en
            ? "Clean C: Drive Cache"
            : "Dọn bộ nhớ đệm ổ C";
        TxtDonateRow.Text = en
            ? "About, Copyright & Donate"
            : "Thông tin bản quyền & Donate";

        string cadLabel = s.Cad.ActivePreset switch
        {
            CadPresetMode.MicroStationV7Tcvn3 => "MicroStation V7/SE (TCVN3)",
            CadPresetMode.MicroStationV8Tcvn3 => "MicroStation V8 (TCVN3)",
            CadPresetMode.MicroStationV8iAuto => "MicroStation V8i (Auto)",
            CadPresetMode.AutoCadTcvn3 => "AutoCAD TCVN3",
            CadPresetMode.AutoCadVni => "AutoCAD VNI",
            CadPresetMode.AutoCadUnicode => "AutoCAD Unicode",
            _ => en ? "Auto Font-Aware" : "Tự động theo Font"
        };
        TxtOpenCadMode.Text = s.Cad.Enabled
            ? $"CAD / MicroStation: {cadLabel}"
            : (en ? "CAD / MicroStation (OFF)" : "CAD / MicroStation (Đang tắt)");

        LblBtnSettings.Text = en ? "Settings" : "Cài đặt";
        LblBtnRestart.Text = en ? "Restart" : "Khởi động lại";
        LblBtnAdmin.Text = en ? "Admin" : "Quyền Admin";
        LblBtnExit.Text = en ? "Exit" : "Thoát";
    }

    private static void SetSegPill(Button btn, bool active, Brush accent, Brush accentText, Brush normalText, Brush activeRim)
    {
        btn.Background = active ? accent : Brushes.Transparent;
        btn.Foreground = active ? accentText : normalText;
        btn.BorderBrush = active ? activeRim : Brushes.Transparent;
        btn.BorderThickness = active ? new Thickness(1) : new Thickness(0);
    }

    private static void SetPillActive(Button btn, bool active, Brush accent, Brush accentText, Brush card, Brush text, Brush activeRim, Brush cardRim)
    {
        btn.Background = active ? accent : card;
        btn.Foreground = active ? accentText : text;
        btn.BorderBrush = active ? activeRim : cardRim;
        btn.BorderThickness = new Thickness(1);
    }

    private void Window_Deactivated(object sender, EventArgs e) => HidePopup(animated: true);

    private void BtnPopupTheme_Click(object sender, RoutedEventArgs e)
    {
        bool curDark = SystemService.ResolveShouldUseDarkTheme(_app.Settings.ThemeMode);
        _app.Settings.ThemeMode = curDark ? AppThemeMode.Light : AppThemeMode.Dark;
        _app.ApplyTheme();
        _app.SaveAndRefreshAll();
        RefreshState();
    }

    private void BtnModeV_Click(object sender, RoutedEventArgs e) { _app.HookService.SetVietnameseEnabled(true); RefreshState(); }
    private void BtnModeE_Click(object sender, RoutedEventArgs e) { _app.HookService.SetVietnameseEnabled(false); RefreshState(); }

    private void BtnMechHook_Click(object sender, RoutedEventArgs e) { _app.Settings.Mechanism = EngineMechanism.Hook; _app.SaveAndRefreshAll(); RefreshState(); }
    private void BtnMechIme_Click(object sender, RoutedEventArgs e) { _app.Settings.Mechanism = EngineMechanism.Ime; _app.SaveAndRefreshAll(); RefreshState(); }

    private void BtnTelex_Click(object sender, RoutedEventArgs e) { _app.Settings.InputMethod = InputMethodType.Telex; _app.SaveAndRefreshAll(); RefreshState(); }
    private void BtnVni_Click(object sender, RoutedEventArgs e) { _app.Settings.InputMethod = InputMethodType.Vni; _app.SaveAndRefreshAll(); RefreshState(); }
    private void BtnOtherMethod_Click(object sender, RoutedEventArgs e) { HidePopup(); _app.ShowMainWindow(tabIndex: 0); }

    private void BtnEncUnicode_Click(object sender, RoutedEventArgs e) { _app.Settings.Encoding = CharacterEncodingType.Unicode; _app.SaveAndRefreshAll(); RefreshState(); }
    private void BtnEncVni_Click(object sender, RoutedEventArgs e) { _app.Settings.Encoding = CharacterEncodingType.VniWindows; _app.SaveAndRefreshAll(); RefreshState(); }
    private void BtnEncTcvn3_Click(object sender, RoutedEventArgs e) { _app.Settings.Encoding = CharacterEncodingType.Tcvn3Abc; _app.SaveAndRefreshAll(); RefreshState(); }
    private void BtnEncOther_Click(object sender, RoutedEventArgs e) { HidePopup(); _app.ShowMainWindow(tabIndex: 0); }

    private void BtnCardSpell_Click(object sender, RoutedEventArgs e) { _app.Settings.SpellCheck = !_app.Settings.SpellCheck; _app.SaveAndRefreshAll(); RefreshState(); }
    private void BtnCardMacro_Click(object sender, RoutedEventArgs e) { _app.Settings.MacroEnabled = !_app.Settings.MacroEnabled; _app.SaveAndRefreshAll(); RefreshState(); }
    private void BtnCardPerApp_Click(object sender, RoutedEventArgs e) { _app.Settings.AutoRememberPerAppState = !_app.Settings.AutoRememberPerAppState; _app.SaveAndRefreshAll(); RefreshState(); }

    private void BtnOpenCad_Click(object sender, RoutedEventArgs e) { HidePopup(); _app.ShowMainWindow(tabIndex: 4); }
    private void BtnOpenPhrases_Click(object sender, RoutedEventArgs e) { HidePopup(); _app.ShowPhraseDictionaryDialog(_app.MainSettingsWindow); }
    private void BtnOpenRemote_Click(object sender, RoutedEventArgs e) { HidePopup(); _app.ShowRemoteShortcutDialog(); }
    private void BtnOpenFonts_Click(object sender, RoutedEventArgs e) { HidePopup(); _app.ShowMainWindow(tabIndex: 8); }
    private void BtnOpenConverter_Click(object sender, RoutedEventArgs e) { HidePopup(); _app.ShowMainWindow(tabIndex: 5); }
    private void BtnConvertClipboard_Click(object sender, RoutedEventArgs e) { HidePopup(); _app.RunClipboardConversion(); }
    private void BtnOpenMacro_Click(object sender, RoutedEventArgs e) { HidePopup(); _app.ShowMainWindow(tabIndex: 2); }

    private async void BtnToggleStartup_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            bool next = !_app.Settings.StartWithWindows;
            _app.Settings.StartWithWindows = next;
            SettingsService.Save(_app.Settings);
            RefreshState();
            var (ok, msg) = await Task.Run(() => SystemService.ConfigureStartup(next, _app.Settings.RunAsAdmin));
            if (!ok)
            {
                _app.Settings.StartWithWindows = await Task.Run(() => SystemService.QueryStartupStatusBlocking().IsEnabled);
                _app.ShowBalloon("RinKey — Khởi động cùng Windows", msg);
            }
            _app.SaveAndRefreshAll();
            RefreshState();
        }
        catch (Exception ex) { App.LogError("TrayPopupWindow.BtnToggleStartup_Click", ex); }
    }

    private void BtnToggleGuiStyle_Click(object sender, RoutedEventArgs e)
    {
        _app.Settings.UseModernGui = !_app.Settings.UseModernGui;
        _app.SaveAndRefreshAll();
        HidePopup();
        _app.ShowMainWindow();
    }

    private async void BtnCleanTempCache_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            HidePopup();
            bool en = _app.Settings.Language == UiLanguage.English;
            var (removedCount, freedBytes) = await Task.Run(() => SystemService.CleanStaleTempCache(silentAutoRun: false));
            double freedMb = freedBytes / (1024.0 * 1024.0);

            string msg = removedCount > 0
                ? (en
                    ? $"Cleaned {removedCount} old build cache folder(s) / temporary installer(s) and freed {freedMb:F1} MB on C: drive!\n\n(Note: RinKey also automatically cleans old %TEMP%\\.net\\RinKey caches silently in the background every time you launch a new version.)"
                    : $"Đã dọn sạch {removedCount} thư mục giải nén bản cũ / tệp cài đặt tạm và giải phóng {freedMb:F1} MB trên ổ đĩa C!\n\n(Ghi chú: Từ bản v2.8.1, mỗi khi bạn mở phiên bản mới, RinKey cũng tự động quét dọn ngầm các thư mục %TEMP%\\.net\\RinKey cũ để ổ C luôn sạch gọn.)")
                : (en
                    ? "Your C: drive is already clean — 0 MB of old RinKey temp cache found!"
                    : "Ổ đĩa C đã sạch gọn — không còn bộ nhớ đệm bản cũ nào tồn đọng (0 MB)!");

            MessageBox.Show(msg,
                en ? $"RinKey v{SystemService.CurrentVersion} — C: Drive Cache Cleaner" : $"RinKey v{SystemService.CurrentVersion} — Dọn bộ nhớ đệm ổ C",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { App.LogError("TrayPopupWindow.BtnCleanTempCache_Click", ex); }
    }

    private void BtnSettings_Click(object sender, RoutedEventArgs e) { HidePopup(); _app.ShowMainWindow(tabIndex: 6); }
    private void BtnAbout_Click(object sender, RoutedEventArgs e) { HidePopup(); _app.ShowMainWindow(tabIndex: 7); }
    private void BtnRestart_Click(object sender, RoutedEventArgs e) => SystemService.RestartApplication(SystemService.IsRunningAsAdministrator());
    private void BtnAdmin_Click(object sender, RoutedEventArgs e) => SystemService.RestartApplication(asAdmin: true);
    private void BtnExit_Click(object sender, RoutedEventArgs e) => _app.ExitApplication();
}
