using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using RinKey.Core;
using RinKey.Models;
using RinKey.Services;

namespace RinKey.UI;

public partial class TrayPopupWindow : Window
{
    private readonly App _app;

    public TrayPopupWindow(App app)
    {
        _app = app;
        InitializeComponent();
    }

    public void ShowNearTray()
    {
        RefreshState();
        PositionAboveTaskbar();
        Show();
        Activate();
        Dispatcher.BeginInvoke(PositionAboveTaskbar);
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
            double h = ActualHeight > 10 ? ActualHeight : 560;

            double targetLeft = Math.Clamp(mousePx.X * scaleX - Width / 2.0, waLeft + 6, Math.Max(waLeft + 6, waRight - Width - 8));
            double targetTop = Math.Max(waTop + 6, waBottom - h - 8);

            Left = targetLeft;
            Top = targetTop;
        }
        catch
        {
            var workArea = SystemParameters.WorkArea;
            double h = ActualHeight > 10 ? ActualHeight : 560;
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

        SetPillActive(BtnTelex, s.InputMethod == InputMethodType.Telex, accentBrush, accentText, cardBrush, textPrimary);
        SetPillActive(BtnVni, s.InputMethod == InputMethodType.Vni, accentBrush, accentText, cardBrush, textPrimary);
        SetPillActive(BtnOtherMethod, s.InputMethod is not (InputMethodType.Telex or InputMethodType.Vni), accentBrush, accentText, cardBrush, textPrimary);
        TxtInputMethodHint.Text = en ? $"Method: {s.InputMethod}" : $"Đang dùng: {s.InputMethod}";

        SetPillActive(BtnEncUnicode, s.Encoding == CharacterEncodingType.Unicode, accentBrush, accentText, cardBrush, textPrimary);
        SetPillActive(BtnEncVni, s.Encoding == CharacterEncodingType.VniWindows, accentBrush, accentText, cardBrush, textPrimary);
        SetPillActive(BtnEncTcvn3, s.Encoding == CharacterEncodingType.Tcvn3Abc, accentBrush, accentText, cardBrush, textPrimary);
        SetPillActive(BtnEncOther, s.Encoding is not (CharacterEncodingType.Unicode or CharacterEncodingType.VniWindows or CharacterEncodingType.Tcvn3Abc), accentBrush, accentText, cardBrush, textPrimary);
        TxtEncodingHint.Text = EncodingConverter.GetEncodingDisplayName(s.Encoding);

        SetPillActive(BtnCardSpell, s.SpellCheck, accentBrush, accentText, cardBrush, textPrimary);
        SetPillActive(BtnCardMacro, s.MacroEnabled, accentBrush, accentText, cardBrush, textPrimary);
        SetPillActive(BtnCardPerApp, s.AutoRememberPerAppState, accentBrush, accentText, cardBrush, textPrimary);

        TxtSpellState.Text = s.SpellCheck ? (en ? "ON ✓" : "Đang bật ✓") : (en ? "OFF" : "Đang tắt");
        TxtMacroState.Text = s.MacroEnabled ? (en ? "ON ✓" : "Đang bật ✓") : (en ? "OFF" : "Đang tắt");
        TxtPerAppState.Text = s.AutoRememberPerAppState ? (en ? "ON ✓" : "Đang bật ✓") : (en ? "OFF" : "Đang tắt");

        BtnOpenPhraseDict.Content = en ? "📖   Phrase Dictionary (201+ rules)..." : "📖   Từ điển 201 cụm từ Tiếng Việt...";
        BtnOpenRemoteBox.Content = en ? "🌐   Remote Shortcut Box..." : "🌐   Gõ tắt từ xa (Remote Shortcut)...";
        BtnOpenFontMgr.Content = en ? "🔤   Font Manager & Google Fonts..." : "🔤   Trình quản lý Font chữ...";

        BtnToggleGuiStyle.Content = s.UseModernGui
            ? (en ? "⇄   Switch to Compact View" : "⇄   Chuyển sang giao diện gọn")
            : (en ? "⇄   Switch to Modern View" : "⇄   Chuyển sang giao diện hiện đại");
        BtnToggleStartup.Content = s.StartWithWindows
            ? (en ? "🚀   Start with Windows: ON ✓" : "🚀   Khởi động cùng Windows: Đang bật ✓")
            : (en ? "🚀   Start with Windows: OFF" : "🚀   Khởi động cùng Windows: Đang tắt");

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
    }

    private static void SetPillActive(Button btn, bool active, Brush accent, Brush accentText, Brush card, Brush text)
    {
        btn.Background = active ? accent : card;
        btn.Foreground = active ? accentText : text;
    }

    private void Window_Deactivated(object sender, EventArgs e) => Hide();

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
    private void BtnOtherMethod_Click(object sender, RoutedEventArgs e) { Hide(); _app.ShowMainWindow(tabIndex: 0); }

    private void BtnEncUnicode_Click(object sender, RoutedEventArgs e) { _app.Settings.Encoding = CharacterEncodingType.Unicode; _app.SaveAndRefreshAll(); RefreshState(); }
    private void BtnEncVni_Click(object sender, RoutedEventArgs e) { _app.Settings.Encoding = CharacterEncodingType.VniWindows; _app.SaveAndRefreshAll(); RefreshState(); }
    private void BtnEncTcvn3_Click(object sender, RoutedEventArgs e) { _app.Settings.Encoding = CharacterEncodingType.Tcvn3Abc; _app.SaveAndRefreshAll(); RefreshState(); }
    private void BtnEncOther_Click(object sender, RoutedEventArgs e) { Hide(); _app.ShowMainWindow(tabIndex: 0); }

    private void BtnCardSpell_Click(object sender, RoutedEventArgs e) { _app.Settings.SpellCheck = !_app.Settings.SpellCheck; _app.SaveAndRefreshAll(); RefreshState(); }
    private void BtnCardMacro_Click(object sender, RoutedEventArgs e) { _app.Settings.MacroEnabled = !_app.Settings.MacroEnabled; _app.SaveAndRefreshAll(); RefreshState(); }
    private void BtnCardPerApp_Click(object sender, RoutedEventArgs e) { _app.Settings.AutoRememberPerAppState = !_app.Settings.AutoRememberPerAppState; _app.SaveAndRefreshAll(); RefreshState(); }

    private void BtnOpenCad_Click(object sender, RoutedEventArgs e) { Hide(); _app.ShowMainWindow(tabIndex: 4); }
    private void BtnOpenPhrases_Click(object sender, RoutedEventArgs e) { Hide(); _app.ShowPhraseDictionaryDialog(_app.MainSettingsWindow); }
    private void BtnOpenRemote_Click(object sender, RoutedEventArgs e) { Hide(); _app.ShowRemoteShortcutDialog(); }
    private void BtnOpenFonts_Click(object sender, RoutedEventArgs e) { Hide(); _app.ShowMainWindow(tabIndex: 8); }
    private void BtnOpenConverter_Click(object sender, RoutedEventArgs e) { Hide(); _app.ShowMainWindow(tabIndex: 5); }
    private void BtnConvertClipboard_Click(object sender, RoutedEventArgs e) { Hide(); _app.RunClipboardConversion(); }
    private void BtnOpenMacro_Click(object sender, RoutedEventArgs e) { Hide(); _app.ShowMainWindow(tabIndex: 2); }

    private async void BtnToggleStartup_Click(object sender, RoutedEventArgs e)
    {
        bool next = !_app.Settings.StartWithWindows;
        _app.Settings.StartWithWindows = next;
        SettingsService.Save(_app.Settings);
        RefreshState();
        await System.Threading.Tasks.Task.Run(() => SystemService.ConfigureStartup(next, _app.Settings.RunAsAdmin));
        _app.SaveAndRefreshAll();
        RefreshState();
    }

    private void BtnToggleGuiStyle_Click(object sender, RoutedEventArgs e)
    {
        _app.Settings.UseModernGui = !_app.Settings.UseModernGui;
        _app.SaveAndRefreshAll();
        Hide();
        _app.ShowMainWindow();
    }

    private void BtnSettings_Click(object sender, RoutedEventArgs e) { Hide(); _app.ShowMainWindow(tabIndex: 6); }
    private void BtnAbout_Click(object sender, RoutedEventArgs e) { Hide(); _app.ShowMainWindow(tabIndex: 7); }
    private void BtnRestart_Click(object sender, RoutedEventArgs e) => SystemService.RestartApplication(SystemService.IsRunningAsAdministrator());
    private void BtnAdmin_Click(object sender, RoutedEventArgs e) => SystemService.RestartApplication(asAdmin: true);
    private void BtnExit_Click(object sender, RoutedEventArgs e) => _app.ExitApplication();
}
