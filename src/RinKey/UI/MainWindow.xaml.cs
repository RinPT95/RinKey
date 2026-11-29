using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Navigation;
using Microsoft.Win32;
using RinKey.Core;
using RinKey.Interop;
using RinKey.Models;
using RinKey.Services;

namespace RinKey.UI;

public partial class MainWindow : Window
{
    private readonly App _app;
    private bool _isInitializing = true;
    private string? _capturingTarget; // "EV", "RESTORE", "MECH"

    public MainWindow(App app)
    {
        _app = app;
        InitializeComponent();
        PopulateDropdowns();
        LoadSettingsIntoUi();
        _isInitializing = false;

        SourceInitialized += (_, _) =>
        {
            ApplyWindowDarkTitlebar();
            try
            {
                var hwnd = new WindowInteropHelper(this).Handle;
                if (App.WM_SHOW_RINKEY != 0)
                    NativeMethods.ChangeWindowMessageFilterEx(hwnd, App.WM_SHOW_RINKEY, NativeMethods.MSGFLT_ALLOW, IntPtr.Zero);
                if (App.WM_EXIT_RINKEY != 0)
                    NativeMethods.ChangeWindowMessageFilterEx(hwnd, App.WM_EXIT_RINKEY, NativeMethods.MSGFLT_ALLOW, IntPtr.Zero);
                HwndSource.FromHwnd(hwnd)?.AddHook(WndProcHook);
            }
            catch { }
        };
    }

    private IntPtr WndProcHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (App.WM_SHOW_RINKEY != 0 && (uint)msg == App.WM_SHOW_RINKEY)
        {
            _app.ShowMainWindow();
            handled = true;
        }
        else if (App.WM_EXIT_RINKEY != 0 && (uint)msg == App.WM_EXIT_RINKEY)
        {
            handled = true;
            Dispatcher.BeginInvoke(() => _app.ExitApplication());
        }
        return IntPtr.Zero;
    }

    public void ApplyWindowDarkTitlebar()
    {
        bool dark = SystemService.ResolveShouldUseDarkTheme(_app.Settings.ThemeMode);
        var hwnd = new WindowInteropHelper(this).Handle;
        NativeMethods.ApplyDarkTitleBar(hwnd, dark);
    }

    private sealed record DropdownOption<T>(T Key, string Value)
    {
        public override string ToString() => Value;
    }

    private void PopulateDropdowns()
    {
        var encItems = Enum.GetValues<CharacterEncodingType>()
            .Select(e => new DropdownOption<CharacterEncodingType>(e, EncodingConverter.GetEncodingDisplayName(e)))
            .ToList();

        foreach (var cmb in new[] { CmbEncoding, CmbConvertSource, CmbConvertTarget, CmbFnF4Encoding })
        {
            cmb.ItemsSource = encItems;
            cmb.DisplayMemberPath = "Value";
            cmb.SelectedValuePath = "Key";
        }

        var methodItems = new List<DropdownOption<InputMethodType>>
        {
            new(InputMethodType.Telex, "Telex"),
            new(InputMethodType.Vni, "VNI"),
            new(InputMethodType.Viqr, "VIQR"),
            new(InputMethodType.SimpleTelex1, "Telex đơn giản"),
            new(InputMethodType.SimpleTelex2, "Telex đơn giản 2"),
            new(InputMethodType.TelexVni, "Telex + VNI"),
            new(InputMethodType.Custom, "Tự định nghĩa")
        };
        CmbInputMethod.ItemsSource = methodItems;
        CmbInputMethod.DisplayMemberPath = "Value";
        CmbInputMethod.SelectedValuePath = "Key";
    }

    public void LoadSettingsIntoUi()
    {
        _isInitializing = true;
        var s = _app.Settings;

        BadgeAdmin.Visibility = SystemService.IsRunningAsAdministrator() ? Visibility.Visible : Visibility.Collapsed;
        TxtTitleSubtitle.Text = $"  x64 · {SystemService.CurrentVersion} · {SystemService.BuildDate}";
        TxtAboutBadge.Text = $"v{SystemService.CurrentVersion} · Open Source";
        TxtAboutSubtitle.Text = $"x64 · {SystemService.CurrentVersion} · {SystemService.BuildDate} · Phần mềm gõ Tiếng Việt mã nguồn mở trên Windows";
        TxtUpdateStatus.Text = $"Phiên bản hiện tại: RinKey x64 · {SystemService.CurrentVersion} · {SystemService.BuildDate}";

        CmbEncoding.SelectedValue = s.Encoding;
        CmbInputMethod.SelectedValue = s.InputMethod;
        CmbConvertSource.SelectedValue = s.ConvertSourceEncoding;
        CmbConvertTarget.SelectedValue = s.ConvertTargetEncoding;

        // Tab 0: Typing
        ChkSpellCheck.IsChecked = s.SpellCheck;
        ChkRestoreWrong.IsChecked = s.RestoreWrongSpelling;
        ChkModernTone.IsChecked = s.ModernTonePlacement;
        ChkRetroactiveAccent.IsChecked = s.RetroactiveAccenting;
        ChkAutoCap.IsChecked = s.AutoCapitalizeSentence;
        ChkFixBrowsers.IsChecked = s.FixBrowserAutocomplete;
        ChkFixExcelSheets.IsChecked = s.FixExcelAndSheets;
        ChkFixVsCode.IsChecked = s.FixVsCodeAndElectron;
        ChkOtherLayouts.IsChecked = s.AllowTypingWithOtherLayouts;
        ChkClipboardFallback.IsChecked = s.UseClipboardFallbackForComplexApps;

        // Tab 1: Hotkeys (Sources 6 & 7)
        ChkEvCtrl.IsChecked = s.ToggleEvHotkey.Ctrl;
        ChkEvShift.IsChecked = s.ToggleEvHotkey.Shift;
        ChkEvAlt.IsChecked = s.ToggleEvHotkey.Alt;
        ChkEvWin.IsChecked = s.ToggleEvHotkey.Win;
        BtnCaptureEvKey.Content = s.ToggleEvHotkey.KeyOnlyDisplay();

        ChkResCtrl.IsChecked = s.RestoreWordHotkey.Ctrl;
        ChkResShift.IsChecked = s.RestoreWordHotkey.Shift;
        ChkResAlt.IsChecked = s.RestoreWordHotkey.Alt;
        ChkResWin.IsChecked = s.RestoreWordHotkey.Win;
        BtnCaptureRestoreKey.Content = s.RestoreWordHotkey.KeyOnlyDisplay();

        ChkMechCtrl.IsChecked = s.ToggleMechanismHotkey.Ctrl;
        ChkMechShift.IsChecked = s.ToggleMechanismHotkey.Shift;
        ChkMechAlt.IsChecked = s.ToggleMechanismHotkey.Alt;
        ChkMechWin.IsChecked = s.ToggleMechanismHotkey.Win;
        BtnCaptureMechKey.Content = s.ToggleMechanismHotkey.KeyOnlyDisplay();

        var fh = s.FunctionHotkeys;
        ChkFnCtrl.IsChecked = fh.ModCtrl;
        ChkFnShift.IsChecked = fh.ModShift;
        ChkFnAlt.IsChecked = fh.ModAlt;
        ChkFnWin.IsChecked = fh.ModWin;
        ChkFnF1.IsChecked = fh.EnableF1Vietnamese;
        ChkFnF2.IsChecked = fh.EnableF2English;
        ChkFnF3.IsChecked = fh.EnableF3Unicode;
        ChkFnF4.IsChecked = fh.EnableF4QuickEncoding;
        CmbFnF4Encoding.SelectedValue = fh.F4Encoding;
        ChkFnF5.IsChecked = fh.EnableF5Settings;
        ChkFnF6.IsChecked = fh.EnableF6ConverterTool;
        ChkFnF7.IsChecked = fh.EnableF7ConvertClipboard;
        ChkFnF8.IsChecked = fh.EnableF8MacroTable;
        ChkFnF9.IsChecked = fh.EnableF9ToggleMacro;
        ChkFnF11.IsChecked = fh.EnableF11ToggleSpecialApps;
        ChkFnF12.IsChecked = fh.EnableF12SpaceReset;
        UpdateResetHintText();

        // Tab 2: Macros (Source 8)
        ChkMacroEnabled.IsChecked = s.MacroEnabled;
        ChkMacroWhenOff.IsChecked = s.AllowMacroWhenVietnameseOff;
        ChkMacroTab.IsChecked = s.MacroTriggerOnTab;
        ChkMacroEnter.IsChecked = s.MacroTriggerOnEnter;
        GridMacros.ItemsSource = null;
        GridMacros.ItemsSource = s.Macros;
        TxtMacroCount.Text = $"{s.Macros.Count} mục";

        // Tab 3: Apps (Source 9)
        ChkAutoRememberApp.IsChecked = s.AutoRememberPerAppState;
        ChkImeMetro.IsChecked = s.UseImeForMetroApps;
        ChkImeBrowser.IsChecked = s.UseImeForBrowsers;
        ChkGameMode.IsChecked = s.GameModeEnabled;
        ChkSpecialAppRules.IsChecked = s.SpecialAppRulesEnabled;
        GridAppRules.ItemsSource = null;
        GridAppRules.ItemsSource = s.AppRules;

        // Tab 4: CAD / MicroStation
        var cad = s.Cad;
        ChkCadEnabled.IsChecked = cad.Enabled;
        ChkCadAutoFont.IsChecked = cad.AutoDetectFontEncoding;
        ChkCadDisableClipTcvn3.IsChecked = cad.DisableClipboardForTcvn3;
        ChkCadSmartEngine.IsChecked = cad.SmartMicroStationAndAutoCad;
        ChkCadAlwaysClipboard.IsChecked = cad.AlwaysUseClipboardAllApps;
        TxtCadPasteDelay.Text = cad.ClipboardPasteDelayMs.ToString();
        TxtCadProcesses.Text = cad.CadProcessNames;
        foreach (ComboBoxItem item in CmbCadFallbackEncoding.Items)
        {
            if (item.Tag?.ToString() == cad.FallbackEncoding.ToString())
            {
                CmbCadFallbackEncoding.SelectedItem = item;
                break;
            }
        }
        UpdateCadLiveStatus(_app.HookService.CadStatusSummary, _app.HookService.IsActiveWindowCad);

        // Tab 4: Converter
        ChkPreserveWordRtf.IsChecked = s.PreserveWordRtfFormatting;

        // Tab 5: System
        ChkRunAsAdmin.IsChecked = s.RunAsAdmin;
        var (_, startupStatusText) = SystemService.GetCachedStartupStatus(s.StartWithWindows);
        ChkStartWithWindows.IsChecked = s.StartWithWindows;
        TxtStartupStatus.Text = startupStatusText;
        ChkShowOnStartup.IsChecked = s.ShowWindowOnStartup;
        ChkPlaySound.IsChecked = s.PlaySwitchSound;
        TxtColorV.Text = s.VietnameseIconColorHex;
        TxtColorE.Text = s.EnglishIconColorHex;

        // Custom keys
        TxtCkAcute.Text = s.CustomKeys.Acute.ToString();
        TxtCkGrave.Text = s.CustomKeys.Grave.ToString();
        TxtCkHook.Text = s.CustomKeys.HookAbove.ToString();
        TxtCkTilde.Text = s.CustomKeys.Tilde.ToString();
        TxtCkDot.Text = s.CustomKeys.DotBelow.ToString();
        TxtCkRemove.Text = s.CustomKeys.RemoveTone.ToString();
        TxtCkHorn.Text = s.CustomKeys.BreveHorn.ToString();
        TxtCkStrokeD.Text = s.CustomKeys.StrokeD.ToString();

        // Classic view sync
        ChkClassicSpell.IsChecked = s.SpellCheck;
        ChkClassicMacro.IsChecked = s.MacroEnabled;
        ChkClassicModernTone.IsChecked = s.ModernTonePlacement;
        ChkClassicPerApp.IsChecked = s.AutoRememberPerAppState;
        ChkClassicGameMode.IsChecked = s.GameModeEnabled;
        ChkClassicSound.IsChecked = s.PlaySwitchSound;
        ChkClassicStartup.IsChecked = s.StartWithWindows;
        ChkClassicRetroactive.IsChecked = s.RetroactiveAccenting;

        ApplyLanguageLabels();
        ApplyGuiLayoutMode();
        RefreshDynamicVisuals();
        _isInitializing = false;
    }

    private void ApplyLanguageLabels()
    {
        bool en = _app.Settings.Language == UiLanguage.English;
        LblTopToggle.Text = en ? "On / Off" : "Bật / Tắt";
        LblTopEncoding.Text = en ? "Charset" : "Bảng mã";
        LblTopMethod.Text = en ? "Input Method" : "Kiểu gõ";
        LblTopMechanism.Text = en ? "Engine" : "Cơ chế";

        NavTyping.Content = en ? "⌨   Typing" : "⌨   Gõ phím";
        NavHotkeys.Content = en ? "⚡   Hotkeys" : "⚡   Phím tắt";
        NavMacros.Content = en ? "📝   Macros" : "📝   Gõ tắt";
        NavApps.Content = en ? "☰   Apps" : "☰   Ứng dụng";
        NavCad.Content = "📐   CAD / MicroStation";
        NavConvert.Content = en ? "🔄   Convert" : "🔄   Chuyển mã";
        NavSystem.Content = en ? "⚙   System" : "⚙   Hệ thống";
        NavAbout.Content = en ? "ⓘ   About & Info" : "ⓘ   Thông tin";

        HdrTyping.Text = en ? "Typing" : "Gõ phím";
        HdrHotkeys.Text = en ? "Hotkeys" : "Phím tắt";
        HdrMacros.Text = en ? "Macros" : "Gõ tắt";
        HdrApps.Text = en ? "Applications" : "Ứng dụng";
        HdrConvert.Text = en ? "Charset Converter" : "Chuyển mã & Công cụ văn bản";
        HdrSystem.Text = en ? "System" : "Hệ thống";
    }

    private void UpdateResetHintText()
    {
        string prefix = _app.Settings.FunctionHotkeys.FormatModifierPrefix();
        TxtFnResetHint.Text =
            $"Nếu bàn phím vật lý bị thay đổi (Ví dụ như bàn phím Anh đổi sang Pháp, bố cục bàn phím bị thay đổi), " +
            $"hoặc thỉnh thoảng RinKey không thể đặt dấu tiếng Việt được, hãy nhấn tổ hợp phím {prefix} + F12 hoặc {prefix} + Space. " +
            $"Tổ hợp cố định Ctrl + Shift + Alt + Win + F1 (Bật TV) / F2 (Tắt TV) luôn hoạt động song song.";
    }

    public void RefreshDynamicVisuals()
    {
        var s = _app.Settings;
        bool isV = _app.HookService.IsEffectiveVietnamese;

        var greenBrush = (Brush)FindResource("GreenVBrush");
        var redBrush = (Brush)FindResource("RedEBrush");
        var accentBrush = (Brush)FindResource("AccentBrush");
        var accentText = (Brush)FindResource("AccentTextBrush");
        var textPrimary = (Brush)FindResource("TextPrimaryBrush");

        BtnTopV.Background = isV ? greenBrush : Brushes.Transparent;
        BtnTopV.Foreground = isV ? Brushes.White : textPrimary;
        BtnTopE.Background = !isV ? redBrush : Brushes.Transparent;
        BtnTopE.Foreground = !isV ? Brushes.White : textPrimary;

        bool isHook = s.Mechanism == EngineMechanism.Hook;
        BtnTopHook.Background = isHook ? accentBrush : Brushes.Transparent;
        BtnTopHook.Foreground = isHook ? accentText : textPrimary;
        BtnTopIme.Background = !isHook ? accentBrush : Brushes.Transparent;
        BtnTopIme.Foreground = !isHook ? accentText : textPrimary;

        SetSegBtn(BtnThemeSystem, s.ThemeMode == AppThemeMode.System, accentBrush, accentText, textPrimary);
        SetSegBtn(BtnThemeLight, s.ThemeMode == AppThemeMode.Light, accentBrush, accentText, textPrimary);
        SetSegBtn(BtnThemeDark, s.ThemeMode == AppThemeMode.Dark, accentBrush, accentText, textPrimary);

        SetSegBtn(BtnLangVi, s.Language == UiLanguage.Vietnamese, accentBrush, accentText, textPrimary);
        SetSegBtn(BtnLangEn, s.Language == UiLanguage.English, accentBrush, accentText, textPrimary);

        var cadAccent = (Brush)FindResource("CadAccentBrush");
        var cardBrush = (Brush)FindResource("CardBrush");
        SetPresetBtn(BtnCadPresetAuto, s.Cad.ActivePreset == CadPresetMode.FontAwareAuto, cadAccent, Brushes.White, cardBrush, textPrimary);
        SetPresetBtn(BtnCadPresetMsV7, s.Cad.ActivePreset == CadPresetMode.MicroStationV7Tcvn3, cadAccent, Brushes.White, cardBrush, textPrimary);
        SetPresetBtn(BtnCadPresetMsV8, s.Cad.ActivePreset == CadPresetMode.MicroStationV8Tcvn3, cadAccent, Brushes.White, cardBrush, textPrimary);
        SetPresetBtn(BtnCadPresetMsV8i, s.Cad.ActivePreset == CadPresetMode.MicroStationV8iAuto, cadAccent, Brushes.White, cardBrush, textPrimary);
        UpdateIconColorSwatches();
        SetPresetBtn(BtnCadPresetAcadTcvn, s.Cad.ActivePreset == CadPresetMode.AutoCadTcvn3, cadAccent, Brushes.White, cardBrush, textPrimary);
        SetPresetBtn(BtnCadPresetAcadVni, s.Cad.ActivePreset == CadPresetMode.AutoCadVni, cadAccent, Brushes.White, cardBrush, textPrimary);
        SetPresetBtn(BtnCadPresetAcadUni, s.Cad.ActivePreset == CadPresetMode.AutoCadUnicode, cadAccent, Brushes.White, cardBrush, textPrimary);

        TxtCadHeaderBadge.Text = s.Cad.Enabled ? FormatPresetName(s.Cad.ActivePreset) : "CAD đang tắt";

        string mechLabel = _app.HookService.IsActiveWindowCad
            ? $"CAD · {EncodingConverter.GetEncodingDisplayName(_app.HookService.EffectiveEncoding)}"
            : (_app.HookService.EffectiveMechanism == EngineMechanism.Ime ? "IME" : "Hook");
        TxtActiveStatusBadge.Text = isV ? $"● Tiếng Việt (V) · {mechLabel}" : $"● Tiếng Anh (E) · {mechLabel}";
        TxtActiveStatusBadge.Foreground = isV ? greenBrush : redBrush;
        if (!string.IsNullOrEmpty(_app.HookService.ActiveProcessName))
        {
            TxtActiveAppStatus.Text = $"Ứng dụng: {_app.HookService.ActiveProcessName}";
        }
    }

    private static void SetSegBtn(Button b, bool active, Brush accent, Brush accentText, Brush normalText)
    {
        b.Background = active ? accent : Brushes.Transparent;
        b.Foreground = active ? accentText : normalText;
    }

    private void ApplyGuiLayoutMode()
    {
        if (_app.Settings.UseModernGui)
        {
            ModernViewRoot.Visibility = Visibility.Visible;
            ClassicViewRoot.Visibility = Visibility.Collapsed;
            Width = 840;
            Height = 640;
        }
        else
        {
            ModernViewRoot.Visibility = Visibility.Collapsed;
            ClassicViewRoot.Visibility = Visibility.Visible;
            Width = 560;
            Height = 370;
        }
    }

    public void SelectTab(int tabIndex)
    {
        if (!_app.Settings.UseModernGui)
        {
            _app.Settings.UseModernGui = true;
            ApplyGuiLayoutMode();
        }
        var panels = new UIElement[] { PanelTyping, PanelHotkeys, PanelMacros, PanelApps, PanelCad, PanelConvert, PanelSystem, PanelAbout };
        var navs = new RadioButton[] { NavTyping, NavHotkeys, NavMacros, NavApps, NavCad, NavConvert, NavSystem, NavAbout };

        for (int i = 0; i < panels.Length; i++)
        {
            panels[i].Visibility = i == tabIndex ? Visibility.Visible : Visibility.Collapsed;
            if (i == tabIndex) navs[i].IsChecked = true;
        }
    }

    // --- Interactive Hotkey Capture (Source 6!) ---

    private void BtnCaptureKey_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn) return;
        _capturingTarget = btn.Tag?.ToString();
        _app.HookService.IsCapturingHotkey = true;
        btn.Content = "Nhấn phím...";
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (string.IsNullOrEmpty(_capturingTarget)) return;

        Key key = e.Key == Key.System ? e.SystemKey : e.Key;
        // Ignore pure modifier presses while capturing the trigger key
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift
            or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin)
        {
            e.Handled = true;
            return;
        }

        int vk = key is Key.Escape or Key.Back ? 0 : KeyInterop.VirtualKeyFromKey(key);
        var binding = _capturingTarget switch
        {
            "EV" => _app.Settings.ToggleEvHotkey,
            "RESTORE" => _app.Settings.RestoreWordHotkey,
            "MECH" => _app.Settings.ToggleMechanismHotkey,
            _ => null
        };

        if (binding != null)
        {
            binding.VirtualKey = vk;
        }

        _capturingTarget = null;
        _app.HookService.IsCapturingHotkey = false;
        e.Handled = true;
        _app.SaveAndRefreshAll(reloadCollections: true);
    }

    private void HotkeyCheckbox_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        var s = _app.Settings;
        s.ToggleEvHotkey.Ctrl = ChkEvCtrl.IsChecked == true;
        s.ToggleEvHotkey.Shift = ChkEvShift.IsChecked == true;
        s.ToggleEvHotkey.Alt = ChkEvAlt.IsChecked == true;
        s.ToggleEvHotkey.Win = ChkEvWin.IsChecked == true;

        s.RestoreWordHotkey.Ctrl = ChkResCtrl.IsChecked == true;
        s.RestoreWordHotkey.Shift = ChkResShift.IsChecked == true;
        s.RestoreWordHotkey.Alt = ChkResAlt.IsChecked == true;
        s.RestoreWordHotkey.Win = ChkResWin.IsChecked == true;

        s.ToggleMechanismHotkey.Ctrl = ChkMechCtrl.IsChecked == true;
        s.ToggleMechanismHotkey.Shift = ChkMechShift.IsChecked == true;
        s.ToggleMechanismHotkey.Alt = ChkMechAlt.IsChecked == true;
        s.ToggleMechanismHotkey.Win = ChkMechWin.IsChecked == true;

        _app.SaveAndRefreshAll();
    }

    private void FnHotkey_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        var fh = _app.Settings.FunctionHotkeys;
        fh.ModCtrl = ChkFnCtrl.IsChecked == true;
        fh.ModShift = ChkFnShift.IsChecked == true;
        fh.ModAlt = ChkFnAlt.IsChecked == true;
        fh.ModWin = ChkFnWin.IsChecked == true;

        fh.EnableF1Vietnamese = ChkFnF1.IsChecked == true;
        fh.EnableF2English = ChkFnF2.IsChecked == true;
        fh.EnableF3Unicode = ChkFnF3.IsChecked == true;
        fh.EnableF4QuickEncoding = ChkFnF4.IsChecked == true;
        fh.EnableF5Settings = ChkFnF5.IsChecked == true;
        fh.EnableF6ConverterTool = ChkFnF6.IsChecked == true;
        fh.EnableF7ConvertClipboard = ChkFnF7.IsChecked == true;
        fh.EnableF8MacroTable = ChkFnF8.IsChecked == true;
        fh.EnableF9ToggleMacro = ChkFnF9.IsChecked == true;
        fh.EnableF11ToggleSpecialApps = ChkFnF11.IsChecked == true;
        fh.EnableF12SpaceReset = ChkFnF12.IsChecked == true;

        UpdateResetHintText();
        _app.SaveAndRefreshAll();
    }

    private void CmbFnF4Encoding_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing || CmbFnF4Encoding.SelectedValue is not CharacterEncodingType enc) return;
        _app.Settings.FunctionHotkeys.F4Encoding = enc;
        _app.SaveAndRefreshAll();
    }

    // --- General Window Handlers ---

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    private void Window_Closing(object sender, CancelEventArgs e)
    {
        _capturingTarget = null;
        _app.HookService.IsCapturingHotkey = false;
        if (!_app.IsExiting)
        {
            e.Cancel = true;
            Hide();
        }
    }

    private void BtnMinimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void BtnCloseToTray_Click(object sender, RoutedEventArgs e) => Hide();
    private void BtnOpenTrayPopup_Click(object sender, RoutedEventArgs e) => _app.ShowTrayPopup();

    private void BtnSwitchGuiMode_Click(object sender, RoutedEventArgs e)
    {
        _app.Settings.UseModernGui = !_app.Settings.UseModernGui;
        ApplyGuiLayoutMode();
        _app.SaveAndRefreshAll();
    }

    private void NavTab_Click(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton rb && int.TryParse(rb.Tag?.ToString(), out int idx))
            SelectTab(idx);
    }

    private void BtnTopV_Click(object sender, RoutedEventArgs e) => _app.HookService.SetVietnameseEnabled(true);
    private void BtnTopE_Click(object sender, RoutedEventArgs e) => _app.HookService.SetVietnameseEnabled(false);

    private void BtnTopHook_Click(object sender, RoutedEventArgs e) { _app.Settings.Mechanism = EngineMechanism.Hook; _app.SaveAndRefreshAll(); }
    private void BtnTopIme_Click(object sender, RoutedEventArgs e) { _app.Settings.Mechanism = EngineMechanism.Ime; _app.SaveAndRefreshAll(); }

    private void CmbEncoding_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing || CmbEncoding.SelectedValue is not CharacterEncodingType enc) return;
        _app.Settings.Encoding = enc;
        _app.SaveAndRefreshAll();
    }

    private void CmbInputMethod_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing || CmbInputMethod.SelectedValue is not InputMethodType method) return;
        _app.Settings.InputMethod = method;
        _app.SaveAndRefreshAll();
    }

    private void BtnCustomKeyMap_Click(object sender, RoutedEventArgs e)
    {
        SelectTab(0);
        PanelCustomKeyMap.Visibility = PanelCustomKeyMap.Visibility == Visibility.Visible
            ? Visibility.Collapsed : Visibility.Visible;
    }

    private void BtnSaveCustomKeys_Click(object sender, RoutedEventArgs e)
    {
        var ck = _app.Settings.CustomKeys;
        if (!string.IsNullOrEmpty(TxtCkAcute.Text)) ck.Acute = TxtCkAcute.Text[0];
        if (!string.IsNullOrEmpty(TxtCkGrave.Text)) ck.Grave = TxtCkGrave.Text[0];
        if (!string.IsNullOrEmpty(TxtCkHook.Text)) ck.HookAbove = TxtCkHook.Text[0];
        if (!string.IsNullOrEmpty(TxtCkTilde.Text)) ck.Tilde = TxtCkTilde.Text[0];
        if (!string.IsNullOrEmpty(TxtCkDot.Text)) ck.DotBelow = TxtCkDot.Text[0];
        if (!string.IsNullOrEmpty(TxtCkRemove.Text)) ck.RemoveTone = TxtCkRemove.Text[0];
        if (!string.IsNullOrEmpty(TxtCkHorn.Text)) ck.BreveHorn = TxtCkHorn.Text[0];
        if (!string.IsNullOrEmpty(TxtCkStrokeD.Text)) ck.StrokeD = TxtCkStrokeD.Text[0];
        _app.Settings.InputMethod = InputMethodType.Custom;
        _app.SaveAndRefreshAll();
        PanelCustomKeyMap.Visibility = Visibility.Collapsed;
        MessageBox.Show("Đã lưu cấu hình kiểu gõ tự định nghĩa!", "RinKey", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void SettingToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        var s = _app.Settings;
        s.SpellCheck = ChkSpellCheck.IsChecked == true;
        s.RestoreWrongSpelling = ChkRestoreWrong.IsChecked == true;
        s.ModernTonePlacement = ChkModernTone.IsChecked == true;
        s.RetroactiveAccenting = ChkRetroactiveAccent.IsChecked == true;
        s.AutoCapitalizeSentence = ChkAutoCap.IsChecked == true;
        s.FixBrowserAutocomplete = ChkFixBrowsers.IsChecked == true;
        s.FixExcelAndSheets = ChkFixExcelSheets.IsChecked == true;
        s.FixVsCodeAndElectron = ChkFixVsCode.IsChecked == true;
        s.AllowTypingWithOtherLayouts = ChkOtherLayouts.IsChecked == true;
        s.UseClipboardFallbackForComplexApps = ChkClipboardFallback.IsChecked == true;

        s.MacroEnabled = ChkMacroEnabled.IsChecked == true;
        s.AllowMacroWhenVietnameseOff = ChkMacroWhenOff.IsChecked == true;
        s.MacroTriggerOnTab = ChkMacroTab.IsChecked == true;
        s.MacroTriggerOnEnter = ChkMacroEnter.IsChecked == true;

        s.AutoRememberPerAppState = ChkAutoRememberApp.IsChecked == true;
        s.UseImeForMetroApps = ChkImeMetro.IsChecked == true;
        s.UseImeForBrowsers = ChkImeBrowser.IsChecked == true;
        s.GameModeEnabled = ChkGameMode.IsChecked == true;
        s.SpecialAppRulesEnabled = ChkSpecialAppRules.IsChecked == true;

        s.PreserveWordRtfFormatting = ChkPreserveWordRtf.IsChecked == true;
        s.ShowWindowOnStartup = ChkShowOnStartup.IsChecked == true;
        s.PlaySwitchSound = ChkPlaySound.IsChecked == true;

        _app.SaveAndRefreshAll();
    }

    private void ClassicOption_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        var s = _app.Settings;
        s.SpellCheck = ChkClassicSpell.IsChecked == true;
        s.MacroEnabled = ChkClassicMacro.IsChecked == true;
        s.ModernTonePlacement = ChkClassicModernTone.IsChecked == true;
        s.AutoRememberPerAppState = ChkClassicPerApp.IsChecked == true;
        s.GameModeEnabled = ChkClassicGameMode.IsChecked == true;
        s.PlaySwitchSound = ChkClassicSound.IsChecked == true;
        s.RetroactiveAccenting = ChkClassicRetroactive.IsChecked == true;
        _app.SaveAndRefreshAll();
    }

    // --- Macros (Source 8) ---
    private void GridMacros_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (GridMacros.SelectedItem is MacroEntry entry)
        {
            TxtMacroTrigger.Text = entry.Trigger;
            TxtMacroReplacement.Text = entry.Replacement;
        }
    }

    private void BtnAddMacro_Click(object sender, RoutedEventArgs e)
    {
        string trig = TxtMacroTrigger.Text.Trim();
        string rep = TxtMacroReplacement.Text.Replace("\r\n", "\n");
        if (string.IsNullOrEmpty(trig)) return;

        lock (SettingsService.StateSyncRoot)
        {
            _app.Settings.Macros.RemoveAll(m => m.Trigger.Equals(trig, StringComparison.OrdinalIgnoreCase));
            _app.Settings.Macros.Add(new MacroEntry { Trigger = trig, Replacement = rep, Enabled = true });
        }
        TxtMacroTrigger.Clear();
        TxtMacroReplacement.Clear();
        _app.SaveAndRefreshAll(reloadCollections: true);
    }

    private void BtnDeleteMacro_Click(object sender, RoutedEventArgs e)
    {
        if (GridMacros.SelectedItem is MacroEntry selected)
        {
            lock (SettingsService.StateSyncRoot) { _app.Settings.Macros.Remove(selected); }
            TxtMacroTrigger.Clear();
            TxtMacroReplacement.Clear();
            _app.SaveAndRefreshAll(reloadCollections: true);
        }
    }

    private void BtnImportMacro_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "Text files (*.txt)|*.txt|All files (*.*)|*.*" };
        if (dlg.ShowDialog() == true)
        {
            var imported = MacroEngine.ImportFromTextFile(dlg.FileName);
            lock (SettingsService.StateSyncRoot)
            {
                foreach (var m in imported)
                {
                    _app.Settings.Macros.RemoveAll(x => x.Trigger.Equals(m.Trigger, StringComparison.OrdinalIgnoreCase));
                    _app.Settings.Macros.Add(m);
                }
            }
            _app.SaveAndRefreshAll(reloadCollections: true);
            MessageBox.Show($"Đã tải {imported.Count} mục gõ tắt từ file!", "RinKey");
        }
    }

    private void BtnExportMacro_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog { Filter = "Text files (*.txt)|*.txt", FileName = "RinKey_Macros.txt" };
        if (dlg.ShowDialog() == true)
        {
            MacroEngine.ExportToTextFile(dlg.FileName, _app.Settings.Macros);
            MessageBox.Show("Đã xuất bảng gõ tắt thành công!", "RinKey");
        }
    }

    // --- App Rules (Source 9) ---
    private void BtnPickAppWindow_Click(object sender, RoutedEventArgs e)
    {
        var picker = new TargetPickerWindow { Owner = this };
        if (picker.ShowDialog() == true && !string.IsNullOrEmpty(picker.SelectedProcessName))
            TxtAppExe.Text = picker.SelectedProcessName;
    }

    private void BtnAddAppRule_Click(object sender, RoutedEventArgs e)
    {
        string exe = TxtAppExe.Text.Trim();
        if (string.IsNullOrEmpty(exe)) return;
        if (!exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) exe += ".exe";

        string tag = (CmbAppAction.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "ExcludeVietnamese";
        var action = Enum.Parse<AppRuleAction>(tag);

        lock (SettingsService.StateSyncRoot)
        {
            _app.Settings.AppRules.Add(new AppRule
            {
                ProcessName = exe,
                Action = action,
                CustomEncoding = action == AppRuleAction.UseCustomEncoding ? _app.Settings.Encoding : null,
                Enabled = true
            });
        }
        TxtAppExe.Clear();
        _app.SaveAndRefreshAll(reloadCollections: true);
    }

    private void BtnDeleteAppRule_Click(object sender, RoutedEventArgs e)
    {
        if (GridAppRules.SelectedItem is AppRule rule)
        {
            lock (SettingsService.StateSyncRoot) { _app.Settings.AppRules.Remove(rule); }
            _app.SaveAndRefreshAll(reloadCollections: true);
        }
    }

    // --- CAD / MicroStation Font-Aware Handlers ---

    public void UpdateCadLiveStatus(string status, bool isCad)
    {
        TxtCadLiveStatus.Text = $"Trạng thái: {status}";
        TxtCadLiveStatus.Foreground = isCad
            ? (Brush)FindResource("CadAccentBrush")
            : (Brush)FindResource("TextSecondaryBrush");
    }

    private static void SetPresetBtn(Button b, bool active, Brush activeBg, Brush activeFg, Brush normalBg, Brush normalFg)
    {
        b.Background = active ? activeBg : normalBg;
        b.Foreground = active ? activeFg : normalFg;
    }

    private static string FormatPresetName(CadPresetMode mode) => mode switch
    {
        CadPresetMode.MicroStationV7Tcvn3 => "MicroStation V7/SE (TCVN3)",
        CadPresetMode.MicroStationV8Tcvn3 => "MicroStation V8 (TCVN3)",
        CadPresetMode.MicroStationV8iAuto => "MicroStation V8i (Auto)",
        CadPresetMode.AutoCadTcvn3 => "AutoCAD TCVN3",
        CadPresetMode.AutoCadVni => "AutoCAD VNI",
        CadPresetMode.AutoCadUnicode => "AutoCAD Unicode",
        _ => "Font-Aware Auto"
    };

    private void BtnCadPreset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || !Enum.TryParse<CadPresetMode>(btn.Tag?.ToString(), out var preset)) return;
        _app.Settings.Cad.Enabled = true;
        _app.Settings.Cad.ActivePreset = preset;

        // Also align fallback encoding sensibly for the chosen preset
        if (preset is CadPresetMode.MicroStationV7Tcvn3 or CadPresetMode.MicroStationV8Tcvn3 or CadPresetMode.AutoCadTcvn3)
            _app.Settings.Cad.FallbackEncoding = CharacterEncodingType.Tcvn3Abc;
        else if (preset == CadPresetMode.AutoCadVni)
            _app.Settings.Cad.FallbackEncoding = CharacterEncodingType.VniWindows;
        else if (preset == CadPresetMode.AutoCadUnicode)
            _app.Settings.Cad.FallbackEncoding = CharacterEncodingType.Unicode;

        _app.SaveAndRefreshAll();
    }

    private void CadSetting_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        var cad = _app.Settings.Cad;
        cad.Enabled = ChkCadEnabled.IsChecked == true;
        cad.AutoDetectFontEncoding = ChkCadAutoFont.IsChecked == true;
        cad.DisableClipboardForTcvn3 = ChkCadDisableClipTcvn3.IsChecked == true;
        cad.SmartMicroStationAndAutoCad = ChkCadSmartEngine.IsChecked == true;
        cad.AlwaysUseClipboardAllApps = ChkCadAlwaysClipboard.IsChecked == true;
        _app.SaveAndRefreshAll();
    }

    private void CmbCadFallbackEncoding_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing || CmbCadFallbackEncoding.SelectedItem is not ComboBoxItem item) return;
        if (Enum.TryParse<CharacterEncodingType>(item.Tag?.ToString(), out var enc))
        {
            _app.Settings.Cad.FallbackEncoding = enc;
            _app.SaveAndRefreshAll();
        }
    }

    private void BtnCadDelayMinus_Click(object sender, RoutedEventArgs e)
    {
        _app.Settings.Cad.ClipboardPasteDelayMs = Math.Max(0, _app.Settings.Cad.ClipboardPasteDelayMs - 5);
        _app.SaveAndRefreshAll(reloadCollections: true);
    }

    private void BtnCadDelayPlus_Click(object sender, RoutedEventArgs e)
    {
        _app.Settings.Cad.ClipboardPasteDelayMs = Math.Min(120, _app.Settings.Cad.ClipboardPasteDelayMs + 5);
        _app.SaveAndRefreshAll(reloadCollections: true);
    }

    private void TxtCadConfig_LostFocus(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        if (int.TryParse(TxtCadPasteDelay.Text.Trim(), out int ms))
            _app.Settings.Cad.ClipboardPasteDelayMs = Math.Clamp(ms, 0, 120);
        if (!string.IsNullOrWhiteSpace(TxtCadProcesses.Text))
            _app.Settings.Cad.CadProcessNames = TxtCadProcesses.Text.Trim();
        _app.SaveAndRefreshAll();
    }

    private void BtnRunCadDiagnostics_Click(object sender, RoutedEventArgs e)
    {
        var (cadReport, needsAdmin) = CadFontEngine.RunDiagnostics(_app.Settings, _app.HookService.IsHookActive);
        var (_, passed, total, testSummary) = SelfTestRunner.RunAll();
        string report = $"{cadReport}\n\n{testSummary}";
        if (needsAdmin)
        {
            var res = MessageBox.Show(report, "RinKey - Tự Chẩn Đoán Hệ Thống CAD", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (res == MessageBoxResult.Yes)
            {
                _app.Settings.RunAsAdmin = true;
                SettingsService.Save(_app.Settings);
                SystemService.RestartApplication(asAdmin: true);
            }
        }
        else
        {
            MessageBox.Show(report, "RinKey - Tự Chẩn Đoán Hệ Thống CAD", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    // --- Converter ---
    private void BtnSwapEncodings_Click(object sender, RoutedEventArgs e)
    {
        var src = CmbConvertSource.SelectedValue;
        CmbConvertSource.SelectedValue = CmbConvertTarget.SelectedValue;
        CmbConvertTarget.SelectedValue = src;
    }

    private void SyncConverterEncodings()
    {
        if (CmbConvertSource.SelectedValue is CharacterEncodingType s) _app.Settings.ConvertSourceEncoding = s;
        if (CmbConvertTarget.SelectedValue is CharacterEncodingType t) _app.Settings.ConvertTargetEncoding = t;
    }

    private void BtnConvertClipboardNow_Click(object sender, RoutedEventArgs e) { SyncConverterEncodings(); _app.RunClipboardConversion(); }
    private void BtnCaseUpper_Click(object sender, RoutedEventArgs e) => RunCaseAction("UPPER");
    private void BtnCaseLower_Click(object sender, RoutedEventArgs e) => RunCaseAction("LOWER");
    private void BtnCaseSentence_Click(object sender, RoutedEventArgs e) => RunCaseAction("SENTENCE");
    private void BtnCaseTitle_Click(object sender, RoutedEventArgs e) => RunCaseAction("TITLE");

    private void BtnRemoveAccents_Click(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrEmpty(TxtConvertSandbox.Text))
            TxtConvertSandbox.Text = EncodingConverter.RemoveAccents(TxtConvertSandbox.Text);
        else
            EncodingConverter.ConvertClipboard(CharacterEncodingType.Unicode, CharacterEncodingType.Unicode, _app.Settings.PreserveWordRtfFormatting, removeAccents: true);
    }

    private void RunCaseAction(string mode)
    {
        if (!string.IsNullOrEmpty(TxtConvertSandbox.Text))
        {
            TxtConvertSandbox.Text = mode switch
            {
                "UPPER" => TxtConvertSandbox.Text.ToUpper(new System.Globalization.CultureInfo("vi-VN")),
                "LOWER" => TxtConvertSandbox.Text.ToLower(new System.Globalization.CultureInfo("vi-VN")),
                "SENTENCE" => EncodingConverter.ToSentenceCase(TxtConvertSandbox.Text),
                "TITLE" => EncodingConverter.ToTitleCase(TxtConvertSandbox.Text),
                _ => TxtConvertSandbox.Text
            };
        }
        else
        {
            bool ok = EncodingConverter.ConvertClipboard(CharacterEncodingType.Unicode, CharacterEncodingType.Unicode, _app.Settings.PreserveWordRtfFormatting, caseMode: mode);
            if (ok) MessageBox.Show("Đã chuyển đổi văn bản trong Clipboard!", "RinKey");
        }
    }

    private void BtnConvertSandbox_Click(object sender, RoutedEventArgs e)
    {
        SyncConverterEncodings();
        TxtConvertSandbox.Text = EncodingConverter.Convert(
            TxtConvertSandbox.Text,
            _app.Settings.ConvertSourceEncoding,
            _app.Settings.ConvertTargetEncoding);
    }

    // --- System ---
    public void UpdateStartupStatusDisplay(bool actualOn, string statusText)
    {
        _isInitializing = true;
        TxtStartupStatus.Text = statusText;
        ChkStartWithWindows.IsChecked = _app.Settings.StartWithWindows;
        ChkClassicStartup.IsChecked = _app.Settings.StartWithWindows;
        _isInitializing = false;
    }

    private async void ChkRunAsAdmin_Click(object sender, RoutedEventArgs e)
    {
        _app.Settings.RunAsAdmin = ChkRunAsAdmin.IsChecked == true;
        SettingsService.Save(_app.Settings);
        if (_app.Settings.StartWithWindows)
        {
            await System.Threading.Tasks.Task.Run(() => SystemService.ConfigureStartup(true, _app.Settings.RunAsAdmin));
        }
        _app.SaveAndRefreshAll();
        if (_app.Settings.RunAsAdmin && !SystemService.IsRunningAsAdministrator())
        {
            if (MessageBox.Show("Khởi động lại RinKey với quyền Administrator ngay bây giờ?", "RinKey", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                SystemService.RestartApplication(asAdmin: true);
        }
    }

    private void ChkStartWithWindows_Click(object sender, RoutedEventArgs e)
    {
        ApplyStartupToggleAsync(ChkStartWithWindows.IsChecked == true);
    }

    private void ChkClassicStartup_Click(object sender, RoutedEventArgs e)
    {
        ApplyStartupToggleAsync(ChkClassicStartup.IsChecked == true);
    }

    private async void ApplyStartupToggleAsync(bool enable)
    {
        _app.Settings.StartWithWindows = enable;
        TxtStartupStatus.Text = enable ? "Đang thiết lập tự khởi động..." : "Đang tắt tự khởi động...";
        SettingsService.Save(_app.Settings);

        var (ok, msg) = await System.Threading.Tasks.Task.Run(() =>
            SystemService.ConfigureStartup(enable, _app.Settings.RunAsAdmin));

        if (!ok)
        {
            MessageBox.Show(msg, "RinKey - Khởi động cùng Windows", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        var (actualOn, statusText) = SystemService.GetCachedStartupStatus(enable);
        UpdateStartupStatusDisplay(actualOn, statusText);
        _app.SaveAndRefreshAll();
    }

    private async void BtnRepairStartup_Click(object sender, RoutedEventArgs e)
    {
        TxtStartupStatus.Text = "Đang kiểm tra & sửa lỗi khóa khởi động Windows...";
        var (actualOn, statusText) = await SystemService.RefreshAndHealStartupAsync(
            _app.Settings.StartWithWindows, _app.Settings.RunAsAdmin);
        UpdateStartupStatusDisplay(actualOn, statusText);
        MessageBox.Show(
            $"Kết quả kiểm tra Khởi động cùng Windows:\n\n• {statusText}\n• Đường dẫn: {SystemService.GetCurrentExecutablePath()}",
            "RinKey - Kiểm tra khởi động", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void BtnThemeSystem_Click(object sender, RoutedEventArgs e) { _app.Settings.ThemeMode = AppThemeMode.System; _app.ApplyTheme(); _app.SaveAndRefreshAll(); }
    private void BtnThemeLight_Click(object sender, RoutedEventArgs e) { _app.Settings.ThemeMode = AppThemeMode.Light; _app.ApplyTheme(); _app.SaveAndRefreshAll(); }
    private void BtnThemeDark_Click(object sender, RoutedEventArgs e) { _app.Settings.ThemeMode = AppThemeMode.Dark; _app.ApplyTheme(); _app.SaveAndRefreshAll(); }

    private void BtnLangVi_Click(object sender, RoutedEventArgs e) { _app.Settings.Language = UiLanguage.Vietnamese; _app.SaveAndRefreshAll(reloadCollections: true); }
    private void BtnLangEn_Click(object sender, RoutedEventArgs e) { _app.Settings.Language = UiLanguage.English; _app.SaveAndRefreshAll(reloadCollections: true); }

    private void UpdateIconColorSwatches()
    {
        BadgeSwatchV.Background = TryParseWpfBrush(_app.Settings.VietnameseIconColorHex, (Brush)FindResource("GreenVBrush"));
        BadgeSwatchE.Background = TryParseWpfBrush(_app.Settings.EnglishIconColorHex, (Brush)FindResource("RedEBrush"));
    }

    private static Brush TryParseWpfBrush(string? hex, Brush fallback)
    {
        if (string.IsNullOrWhiteSpace(hex)) return fallback;
        try
        {
            if (ColorConverter.ConvertFromString(hex.Trim()) is Color c)
                return new SolidColorBrush(c);
        }
        catch { }
        return fallback;
    }

    private void BtnApplyIconColors_Click(object sender, RoutedEventArgs e)
    {
        _app.Settings.VietnameseIconColorHex = TxtColorV.Text.Trim();
        _app.Settings.EnglishIconColorHex = TxtColorE.Text.Trim();
        UpdateIconColorSwatches();
        _app.RebuildCachedIcons();
        _app.SaveAndRefreshAll();
    }

    private void BtnResetIconColors_Click(object sender, RoutedEventArgs e)
    {
        _app.Settings.VietnameseIconColorHex = "#16A34A";
        _app.Settings.EnglishIconColorHex = "#DC2626";
        TxtColorV.Text = "#16A34A";
        TxtColorE.Text = "#DC2626";
        UpdateIconColorSwatches();
        _app.RebuildCachedIcons();
        _app.SaveAndRefreshAll();
    }

    private async void BtnCheckUpdate_Click(object sender, RoutedEventArgs e)
    {
        BtnCheckUpdate.IsEnabled = false;
        TxtUpdateStatus.Text = "Đang kiểm tra phiên bản mới từ GitHub Releases...";
        var res = await SystemService.CheckForUpdatesAsync(_app.Settings.UpdateManifestUrl);
        TxtUpdateStatus.Text = res.Message;

        if (res.HasUpdate)
        {
            if (!string.IsNullOrWhiteSpace(res.InstallerDownloadUrl))
            {
                var ask = MessageBox.Show(
                    $"Đã có bản cập nhật mới: RinKey v{res.LatestVersion} (hiện tại: v{SystemService.CurrentVersion})!\n\nBấm YES để tự động tải và cài đặt RinKey_Setup_{res.LatestVersion}.exe ngay lập tức.\nBấm NO để mở trang GitHub Releases trên trình duyệt.",
                    "RinKey - Cập nhật tự động",
                    MessageBoxButton.YesNoCancel,
                    MessageBoxImage.Information);

                if (ask == MessageBoxResult.Yes)
                {
                    TxtUpdateStatus.Text = $"Đang tải bộ cài đặt RinKey v{res.LatestVersion}...";
                    var (ok, msg) = await SystemService.DownloadAndLaunchInstallerAsync(res.InstallerDownloadUrl, res.LatestVersion);
                    TxtUpdateStatus.Text = msg;
                    if (ok)
                    {
                        _app.ExitApplication();
                        return;
                    }
                }
                else if (ask == MessageBoxResult.No)
                {
                    SystemService.OpenUrl(res.ReleasePageUrl);
                }
            }
            else if (!string.IsNullOrWhiteSpace(res.ReleasePageUrl))
            {
                var ask = MessageBox.Show(
                    $"Đã có bản cập nhật mới: RinKey v{res.LatestVersion}!\n\nBạn có muốn mở trang GitHub Releases để tải ngay không?",
                    "RinKey - Cập nhật phiên bản mới",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Information);
                if (ask == MessageBoxResult.Yes) SystemService.OpenUrl(res.ReleasePageUrl);
            }
        }

        BtnCheckUpdate.IsEnabled = true;
    }

    private void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        SystemService.OpenUrl(e.Uri.AbsoluteUri);
        e.Handled = true;
    }

    private async void BtnCopyDonate_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(SystemService.DonateAccountNumber);
            BtnCopyDonate.Content = "✓ Đã sao chép!";
            await System.Threading.Tasks.Task.Delay(1800);
            BtnCopyDonate.Content = "📋 Sao chép STK";
        }
        catch
        {
            MessageBox.Show($"Số tài khoản MB Bank: {SystemService.DonateAccountNumber}", "Donate ủng hộ Cafe");
        }
    }
}
