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
        Dispatcher.BeginInvoke(PositionAboveTaskbar);
    }

    public void HidePopup()
    {
        _flyoutCloseTimer.Stop();
        HideAllFlyouts();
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
            var mousePx = System.Windows.Forms.Control.MousePosition;
            var screen = System.Windows.Forms.Screen.FromPoint(mousePx);
            var wa = screen.WorkingArea;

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
        var greenSubtle = (Brush)FindResource("GreenVSubtleBrush");
        var redBrush = (Brush)FindResource("RedEBrush");
        var redSubtle = (Brush)FindResource("RedESubtleBrush");
        var accentBrush = (Brush)FindResource("AccentBrush");
        var accentSubtle = (Brush)FindResource("AccentSubtleBrush");
        var accentText = (Brush)FindResource("AccentTextBrush");
        var cardBrush = (Brush)FindResource("CardBrush");
        var textPrimary = (Brush)FindResource("TextPrimaryBrush");

        Brush vPrimaryBrush = s.TrayIconPreset switch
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
        Brush ePrimaryBrush = s.TrayIconPreset == TrayColorPreset.Red
            ? new SolidColorBrush(Color.FromRgb(0x47, 0x55, 0x69))
            : redBrush;

        BtnPopupTheme.Content = isDark ? "☀" : "🌙";
        BdPopupLiveState.Background = isV ? vSubtleBrush : redSubtle;
        TxtPopupLiveState.Text = isV ? "● V" : "● E";
        TxtPopupLiveState.Foreground = isV ? vPrimaryBrush : ePrimaryBrush;

        BtnModeV.Content = en ? "V · Vietnamese" : "V · Tiếng Việt";
        BtnModeE.Content = en ? "E · English" : "E · Tiếng Anh";
        BtnModeV.Background = isV ? vPrimaryBrush : Brushes.Transparent;
        BtnModeV.Foreground = isV ? Brushes.White : textPrimary;
        BtnModeE.Background = !isV ? ePrimaryBrush : Brushes.Transparent;
        BtnModeE.Foreground = !isV ? Brushes.White : textPrimary;

        bool isHook = s.Mechanism == EngineMechanism.Hook;
        BtnMechHook.Background = isHook ? accentBrush : Brushes.Transparent;
        BtnMechHook.Foreground = isHook ? accentText : textPrimary;
        BtnMechIme.Background = !isHook ? accentBrush : Brushes.Transparent;
        BtnMechIme.Foreground = !isHook ? accentText : textPrimary;

        LblPopupMethod.Text = en ? "INPUT METHOD" : "KIỂU GÕ";
        LblPopupEncoding.Text = en ? "ENCODING" : "BẢNG MÃ";
        BtnOtherMethod.Content = en ? "More ▾" : "Khác ▾";
        BtnEncOther.Content = en ? "More ▾" : "Khác ▾";

        SetPillActive(BtnTelex, s.InputMethod == InputMethodType.Telex, accentBrush, accentText, cardBrush, textPrimary);
        SetPillActive(BtnVni, s.InputMethod == InputMethodType.Vni, accentBrush, accentText, cardBrush, textPrimary);
        SetPillActive(BtnOtherMethod, s.InputMethod is not (InputMethodType.Telex or InputMethodType.Vni), accentBrush, accentText, cardBrush, textPrimary);
        TxtInputMethodHint.Text = en ? $"Method: {s.InputMethod}" : $"Đang dùng: {s.InputMethod}";

        SetPillActive(BtnEncUnicode, s.Encoding == CharacterEncodingType.Unicode, accentBrush, accentText, cardBrush, textPrimary);
        SetPillActive(BtnEncVni, s.Encoding == CharacterEncodingType.VniWindows, accentBrush, accentText, cardBrush, textPrimary);
        SetPillActive(BtnEncTcvn3, s.Encoding == CharacterEncodingType.Tcvn3Abc, accentBrush, accentText, cardBrush, textPrimary);
        SetPillActive(BtnEncOther, s.Encoding is not (CharacterEncodingType.Unicode or CharacterEncodingType.VniWindows or CharacterEncodingType.Tcvn3Abc), accentBrush, accentText, cardBrush, textPrimary);
        TxtEncodingHint.Text = EncodingConverter.GetEncodingDisplayName(s.Encoding);

        LblCardSpell.Text = en ? "Spell Check" : "Chính tả";
        LblCardMacro.Text = en ? "Macros" : "Gõ tắt";
        LblCardPerApp.Text = en ? "Per-App" : "Nhớ theo App";

        SetPillActive(BtnCardSpell, s.SpellCheck, accentBrush, accentText, cardBrush, textPrimary);
        SetPillActive(BtnCardMacro, s.MacroEnabled, accentBrush, accentText, cardBrush, textPrimary);
        SetPillActive(BtnCardPerApp, s.AutoRememberPerAppState, accentBrush, accentText, cardBrush, textPrimary);

        TxtSpellState.Text = s.SpellCheck ? (en ? "ON ✓" : "Đang bật ✓") : (en ? "OFF" : "Đang tắt");
        TxtMacroState.Text = s.MacroEnabled ? (en ? "ON ✓" : "Đang bật ✓") : (en ? "OFF" : "Đang tắt");
        TxtPerAppState.Text = s.AutoRememberPerAppState ? (en ? "ON ✓" : "Đang bật ✓") : (en ? "OFF" : "Đang tắt");

        // 3 Categorized Flyout Parent Rows & Submenu Items
        TxtFlyoutToolsLabel.Text = en ? "🛠   Text Tools, Fonts & CAD" : "🛠   Công cụ văn bản, Font & CAD";
        TxtFlyoutDictLabel.Text = en ? "✍   Macros & Phrase Dictionary" : "✍   Gõ tắt & Từ điển 201 cụm từ";
        TxtFlyoutSystemLabel.Text = en ? "🚀   System, View & Clean C: Cache" : "🚀   Hệ thống, Giao diện & Dọn ổ C";

        HdrFlyoutTools.Text = en ? "TEXT TOOLS, FONTS & CAD" : "CÔNG CỤ VĂN BẢN, FONT & CAD";
        HdrFlyoutDict.Text = en ? "MACROS & PHRASE DICTIONARY" : "GÕ TẮT & TỪ ĐIỂN CHÍNH TẢ";
        HdrFlyoutSystem.Text = en ? "QUICK OPTIONS & SYSTEM" : "TÙY CHỌN NHANH & HỆ THỐNG";

        BtnConvertClipRow.Content = en ? "📋   Quick Convert Clipboard" : "📋   Chuyển mã nhanh Clipboard";
        BtnOpenConvRow.Content = en ? "🔄   Text & RTF Converter..." : "🔄   Công cụ chuyển mã văn bản...";
        BtnOpenFontMgr.Content = en ? "🔤   Font Manager & Google Fonts..." : "🔤   Trình quản lý Font chữ...";

        BtnOpenMacroRow.Content = en ? "📝   Manage Macro Table..." : "📝   Quản lý bảng gõ tắt...";
        BtnOpenRemoteBox.Content = en ? "🌐   Remote Shortcut Box..." : "🌐   Gõ tắt từ xa (Remote Shortcut)...";
        BtnOpenPhraseDict.Content = en ? "📖   Phrase Dictionary (201+ rules)..." : "📖   Từ điển 201 cụm từ Tiếng Việt...";

        BtnToggleGuiStyle.Content = s.UseModernGui
            ? (en ? "⇄   Switch to Compact View" : "⇄   Chuyển sang giao diện gọn")
            : (en ? "⇄   Switch to Modern View" : "⇄   Chuyển sang giao diện hiện đại");
        BtnToggleStartup.Content = s.StartWithWindows
            ? (en ? "🚀   Start with Windows: ON ✓" : "🚀   Khởi động cùng Windows: Đang bật ✓")
            : (en ? "🚀   Start with Windows: OFF" : "🚀   Khởi động cùng Windows: Đang tắt");
        BtnCleanTempCache.Content = en
            ? "🧹   Clean Old Build Cache on C: Drive"
            : "🧹   Dọn rác bản cũ trên ổ C (.NET Temp)";
        BtnDonateRow.Content = en
            ? "☕   About, Copyright & Donate"
            : "☕   Thông tin bản quyền & Donate";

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
        BtnOpenCadMode.Content = s.Cad.Enabled
            ? $"📐   CAD / MicroStation: {cadLabel}"
            : (en ? "📐   CAD / MicroStation (OFF)" : "📐   CAD / MicroStation (Đang tắt)");

        LblBtnSettings.Text = en ? "Settings" : "Cài đặt";
        LblBtnRestart.Text = en ? "Restart" : "Khởi động lại";
        LblBtnAdmin.Text = en ? "Admin" : "Quyền Admin";
        LblBtnExit.Text = en ? "Exit" : "Thoát";
    }

    private static void SetPillActive(Button btn, bool active, Brush accent, Brush accentText, Brush card, Brush text)
    {
        btn.Background = active ? accent : card;
        btn.Foreground = active ? accentText : text;
    }

    private void Window_Deactivated(object sender, EventArgs e) => HidePopup();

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
        bool next = !_app.Settings.StartWithWindows;
        _app.Settings.StartWithWindows = next;
        SettingsService.Save(_app.Settings);
        RefreshState();
        await Task.Run(() => SystemService.ConfigureStartup(next, _app.Settings.RunAsAdmin));
        _app.SaveAndRefreshAll();
        RefreshState();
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

    private void BtnSettings_Click(object sender, RoutedEventArgs e) { HidePopup(); _app.ShowMainWindow(tabIndex: 6); }
    private void BtnAbout_Click(object sender, RoutedEventArgs e) { HidePopup(); _app.ShowMainWindow(tabIndex: 7); }
    private void BtnRestart_Click(object sender, RoutedEventArgs e) => SystemService.RestartApplication(SystemService.IsRunningAsAdministrator());
    private void BtnAdmin_Click(object sender, RoutedEventArgs e) => SystemService.RestartApplication(asAdmin: true);
    private void BtnExit_Click(object sender, RoutedEventArgs e) => _app.ExitApplication();
}
