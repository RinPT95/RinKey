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
    private List<InstalledFontItem> _allInstalledFonts = new();
    private List<PhraseRuleEntry> _allPhrases = new();
    private string? _capturingTarget; // "EV", "RESTORE", "MECH"
    private Button? _capturingButton;
    private string _macroSearchFilter = string.Empty;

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
                _maxInfoHooked = true;
            }
            catch { }
        };
        IsVisibleChanged += Window_IsVisibleChanged;
        Deactivated += (_, _) => CancelHotkeyCapture();
    }

    private bool _maxInfoHooked;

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
        else if (msg == NativeMethods.WM_GETMINMAXINFO)
        {
            // v2.8.4: borderless (WindowStyle=None) windows maximize to the full monitor rect by default, hiding
            // content behind the taskbar / outside the screen. Clamp to the work area of the monitor the window is on.
            try
            {
                var dpi = VisualTreeHelper.GetDpi(this);
                int minW = (int)Math.Ceiling(MinWidth * dpi.DpiScaleX);
                int minH = (int)Math.Ceiling(MinHeight * dpi.DpiScaleY);
                if (NativeMethods.ApplyMonitorWorkAreaMaxInfo(hwnd, lParam, minW, minH))
                    handled = true;
            }
            catch { }
        }
        return IntPtr.Zero;
    }

    /// <summary>Cancels a running close/minimize zoom-out (e.g. tray double-click while closing) and zooms back in.</summary>
    public void CancelPendingCloseAnimation()
    {
        if (RootWindowBorder != null && WindowZoomAnimator.IsClosing(RootWindowBorder))
            WindowZoomAnimator.ZoomIn(RootWindowBorder);
    }

    private static readonly Geometry SunIconGeo = ParseFrozenGeometry("M 8,3.2 A 4.8,4.8 0 1,1 7.99,3.2 Z M 8,0.5 L 8,2 M 8,14 L 8,15.5 M 0.5,8 L 2,8 M 14,8 L 15.5,8 M 2.7,2.7 L 3.8,3.8 M 12.2,12.2 L 13.3,13.3 M 13.3,2.7 L 12.2,3.8 M 3.8,12.2 L 2.7,13.3");
    private static readonly Geometry MoonIconGeo = ParseFrozenGeometry("M 12.2,9.8 A 5.5,5.5 0 0,1 6.2,3.8 A 5.5,5.5 0 1,0 12.2,9.8 Z");
    private static readonly Geometry MaximizeIconGeo = ParseFrozenGeometry("M 1,1 L 10,1 L 10,10 L 1,10 Z");
    private static readonly Geometry RestoreIconGeo = ParseFrozenGeometry("M 1,3.2 L 8,3.2 L 8,10.2 L 1,10.2 Z M 3.2,3.2 L 3.2,1 L 10.2,1 L 10.2,8 L 8,8");

    private static Geometry ParseFrozenGeometry(string pathData)
    {
        var g = Geometry.Parse(pathData);
        if (g.CanFreeze) g.Freeze();
        return g;
    }

    public void ApplyWindowDarkTitlebar()
    {
        bool dark = SystemService.ResolveShouldUseDarkTheme(_app.Settings.ThemeMode);
        var hwnd = new WindowInteropHelper(this).Handle;
        NativeMethods.ApplyDarkTitleBar(hwnd, dark);
        if (PathQuickTheme != null)
            PathQuickTheme.Data = dark ? SunIconGeo : MoonIconGeo;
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

        CmbGoogleFonts.ItemsSource = FontManagerService.GoogleFontsCatalog;
        CmbGoogleFonts.DisplayMemberPath = "DisplayLabel";
        if (CmbGoogleFonts.Items.Count > 0) CmbGoogleFonts.SelectedIndex = 0;
    }

    public void LoadSettingsIntoUi()
    {
        _isInitializing = true;
        var s = _app.Settings;
        string arch = Environment.Is64BitProcess ? "x64" : "x86";

        BadgeAdmin.Visibility = SystemService.IsRunningAsAdministrator() ? Visibility.Visible : Visibility.Collapsed;
        TxtTitleSubtitle.Text = $"   {arch} · {SystemService.CurrentVersion} · {SystemService.BuildDate}";
        TxtAboutBadge.Text = $"v{SystemService.CurrentVersion}";
        TxtLatestStageVersion.Text = $"v{SystemService.CurrentVersion}";
        TxtAboutSubtitle.Text = $"{arch} · {SystemService.CurrentVersion} · {SystemService.BuildDate} · Phần mềm gõ Tiếng Việt cho Windows (64-bit / 32-bit) & macOS";
        TxtUpdateStatus.Text = $"Phiên bản hiện tại: RinKey {arch} · {SystemService.CurrentVersion} · {SystemService.BuildDate}";

        CmbEncoding.SelectedValue = s.Encoding;
        CmbInputMethod.SelectedValue = s.InputMethod;
        CmbConvertSource.SelectedValue = s.ConvertSourceEncoding;
        CmbConvertTarget.SelectedValue = s.ConvertTargetEncoding;

        // Tab 0: Typing
        ChkSpellCheck.IsChecked = s.SpellCheck;
        ChkRestoreWrong.IsChecked = s.RestoreWrongSpelling;
        ChkFreeTone.IsChecked = s.FreeTonePlacement;
        ChkModernTone.IsChecked = s.ModernTonePlacement;
        ChkBracketShortcut.IsChecked = s.EnableBracketShortcut;
        ChkRetroactiveAccent.IsChecked = s.RetroactiveAccenting;
        ChkAutoCap.IsChecked = s.AutoCapitalizeSentence;
        ChkFixBrowsers.IsChecked = s.FixBrowserAutocomplete;
        ChkFixExcelSheets.IsChecked = s.FixExcelAndSheets;
        ChkFixVsCode.IsChecked = s.FixVsCodeAndElectron;
        ChkOtherLayouts.IsChecked = s.AllowTypingWithOtherLayouts;
        ChkClipboardFallback.IsChecked = s.UseClipboardFallbackForComplexApps;

        // Tab 1: Hotkeys
        ChkEvCtrl.IsChecked = s.ToggleEvHotkey.Ctrl;
        ChkEvShift.IsChecked = s.ToggleEvHotkey.Shift;
        ChkEvAlt.IsChecked = s.ToggleEvHotkey.Alt;
        ChkEvWin.IsChecked = s.ToggleEvHotkey.Win;
        BtnCaptureEvKey.Content = s.ToggleEvHotkey.KeyOnlyDisplay();

        ChkEvResCtrl.IsChecked = s.EvRestoreHotkey.Ctrl;
        ChkEvResShift.IsChecked = s.EvRestoreHotkey.Shift;
        ChkEvResAlt.IsChecked = s.EvRestoreHotkey.Alt;
        ChkEvResWin.IsChecked = s.EvRestoreHotkey.Win;
        BtnCaptureEvRestoreKey.Content = s.EvRestoreHotkey.KeyOnlyDisplay();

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

        ChkPhrCtrl.IsChecked = s.PhraseFixHotkey.Ctrl;
        ChkPhrShift.IsChecked = s.PhraseFixHotkey.Shift;
        ChkPhrAlt.IsChecked = s.PhraseFixHotkey.Alt;
        ChkPhrWin.IsChecked = s.PhraseFixHotkey.Win;
        BtnCapturePhrKey.Content = s.PhraseFixHotkey.KeyOnlyDisplay();

        ChkSelCtrl.IsChecked = s.ConvertSelectionHotkey.Ctrl;
        ChkSelShift.IsChecked = s.ConvertSelectionHotkey.Shift;
        ChkSelAlt.IsChecked = s.ConvertSelectionHotkey.Alt;
        ChkSelWin.IsChecked = s.ConvertSelectionHotkey.Win;
        BtnCaptureSelKey.Content = s.ConvertSelectionHotkey.KeyOnlyDisplay();

        ChkRemCtrl.IsChecked = s.RemoteShortcutHotkey.Ctrl;
        ChkRemShift.IsChecked = s.RemoteShortcutHotkey.Shift;
        ChkRemAlt.IsChecked = s.RemoteShortcutHotkey.Alt;
        ChkRemWin.IsChecked = s.RemoteShortcutHotkey.Win;
        BtnCaptureRemKey.Content = s.RemoteShortcutHotkey.KeyOnlyDisplay();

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

        // Tab 2: Macros
        ChkMacroEnabled.IsChecked = s.MacroEnabled;
        ChkMacroWhenOff.IsChecked = s.AllowMacroWhenVietnameseOff;
        ChkMacroTab.IsChecked = s.MacroTriggerOnTab;
        ChkMacroEnter.IsChecked = s.MacroTriggerOnEnter;
        RefreshMacroGrid();

        // Tab 3: Apps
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
        ChkCadAutoPromptMissing.IsChecked = cad.AutoPromptMissingFonts;
        ChkCadAutoSyncDrawing.IsChecked = cad.AutoSyncDrawingEncoding;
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
        ApplyCadDrawingScanResult(CadDrawingFontScanner.LatestScanResult);

        // Tab 5: Converter
        ChkPreserveWordRtf.IsChecked = s.PreserveWordRtfFormatting;
        ChkConvertRenameFonts.IsChecked = s.ConvertRenameFonts;
        ChkConvertAutoDetect.IsChecked = s.ConvertAutoDetectSource;
        ChkConvertRemoveDiacritics.IsChecked = s.ConvertRemoveDiacritics;
        ChkDisableInPassword.IsChecked = s.DisableInPasswordFields;
        ChkRestoreOnEvSwitch.IsChecked = s.RestoreOnEvSwitch;
        ChkPhraseCheck.IsChecked = s.PhraseCheckEnabled;
        ChkSpellUnderline.IsChecked = s.SpellUnderlineEnabled;
        ChkSpellUnderlineOffice.IsChecked = s.SpellUnderlineInOffice;
        TxtRestoreExceptions.Text = s.RestoreExceptions;
        ChkRemoteShortcut.IsChecked = s.RemoteShortcutEnabled;
        ChkRemoteUseClip.IsChecked = s.RemoteShortcutUseClipboard;
        ChkAutoDetectOfficeFont.IsChecked = s.AutoDetectOfficeFont;
        UpdateConverterCharCount();

        // Tab 6: System
        ChkRunAsAdmin.IsChecked = s.RunAsAdmin;
        var (_, startupStatusText) = SystemService.GetCachedStartupStatus(s.StartWithWindows);
        ChkStartWithWindows.IsChecked = s.StartWithWindows;
        TxtStartupStatus.Text = startupStatusText;
        ChkShowOnStartup.IsChecked = s.ShowWindowOnStartup;
        ChkLeftClickFlyout.IsChecked = s.LeftClickTrayOpensFlyout;
        ChkPlaySound.IsChecked = s.PlaySwitchSound;

        // Custom keys (all 12 keys: 6 tones + Horn + Breve + StrokeD + 3 Circumflex)
        TxtCkAcute.Text = s.CustomKeys.Acute.ToString();
        TxtCkGrave.Text = s.CustomKeys.Grave.ToString();
        TxtCkHook.Text = s.CustomKeys.HookAbove.ToString();
        TxtCkTilde.Text = s.CustomKeys.Tilde.ToString();
        TxtCkDot.Text = s.CustomKeys.DotBelow.ToString();
        TxtCkRemove.Text = s.CustomKeys.RemoveTone.ToString();
        TxtCkHorn.Text = s.CustomKeys.Horn.ToString();
        TxtCkBreve.Text = s.CustomKeys.Breve.ToString();
        TxtCkStrokeD.Text = s.CustomKeys.StrokeD.ToString();
        TxtCkCircA.Text = s.CustomKeys.CircumflexA.ToString();
        TxtCkCircE.Text = s.CustomKeys.CircumflexE.ToString();
        TxtCkCircO.Text = s.CustomKeys.CircumflexO.ToString();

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

    private void RefreshMacroGrid()
    {
        List<MacroEntry> items;
        int totalCount;
        lock (SettingsService.StateSyncRoot)
        {
            totalCount = _app.Settings.Macros.Count;
            if (string.IsNullOrWhiteSpace(_macroSearchFilter))
            {
                items = _app.Settings.Macros.ToList();
            }
            else
            {
                string q = _macroSearchFilter.Trim();
                items = _app.Settings.Macros
                    .Where(m => m.Trigger.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                                m.Replacement.Contains(q, StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }
        }

        GridMacros.ItemsSource = items;
        bool en = _app.Settings.Language == UiLanguage.English;
        TxtMacroCount.Text = items.Count == totalCount
            ? (en ? $"{totalCount} items" : $"{totalCount} mục")
            : (en ? $"{items.Count}/{totalCount} items" : $"{items.Count}/{totalCount} mục");
    }

    private void ApplyLanguageLabels()
    {
        bool en = _app.Settings.Language == UiLanguage.English;
        LblTopToggle.Text = en ? "Typing Mode" : "Chế độ gõ";
        LblTopEncoding.Text = en ? "Charset" : "Bảng mã";
        LblTopMethod.Text = en ? "Input Method" : "Kiểu gõ";
        LblTopMechanism.Text = en ? "Engine" : "Cơ chế";

        BtnTopV.Content = "V · Vie";
        BtnTopE.Content = "E · Eng";

        LblNavGroup1.Text = en ? "TYPING & RULES" : "BỘ GÕ & QUY TẮC";
        LblNavGroup2.Text = en ? "PRO TOOLS & SYSTEM" : "CHUYÊN DỤNG & HỆ THỐNG";

        TxtNavTyping.Text = en ? "Typing" : "Gõ phím";
        TxtNavHotkeys.Text = en ? "Hotkeys" : "Phím tắt";
        TxtNavMacros.Text = en ? "Macros" : "Gõ tắt";
        TxtNavApps.Text = en ? "Apps & Games" : "Ứng dụng";
        TxtNavCad.Text = "CAD / MicroStation";
        TxtNavConvert.Text = en ? "Converter" : "Chuyển mã";
        TxtNavSystem.Text = en ? "System" : "Hệ thống";
        TxtNavAbout.Text = en ? "About & Info" : "Thông tin";
        TxtNavFonts.Text = en ? "Font Manager" : "Quản lý Font";
        TxtNavPhrases.Text = en ? "201 Phrases" : "Từ điển 201 cụm";

        HdrTyping.Text = en ? "Quick Typing Sandbox & Free Tone" : "Khung thử gõ nhanh & Bỏ dấu tự do";
        SubTyping.Text = en
            ? "Try typing: suawr → sửa · nuwocs → nước · giwx → giữ · arr[0] → arr[0]"
            : "Thử gõ: suawr → sửa · nuwocs → nước · giwx → giữ · arr[0] → arr[0]";

        HdrHotkeys.Text = en ? "Keyboard Shortcuts" : "Phím tắt";
        SubHotkeys.Text = en
            ? "Instant Vie / Eng switching, accent restoration, and F1–F12 quick function hotkeys"
            : "Tổ hợp phím chuyển nhanh chế độ Vie / Eng, khôi phục dấu và bộ phím chức năng F1–F12";

        HdrMacros.Text = en ? "Text Expansion (Macros)" : "Gõ tắt";
        SubMacros.Text = en
            ? "Expand abbreviations with smart casing and multi-line support (O(1) instant lookup)"
            : "Tăng tốc soạn thảo văn bản hành chính, địa danh & thuật ngữ lặp lại (tra cứu O(1) không độ trễ)";

        HdrApps.Text = en ? "Per-App Rules & Game Mode" : "Ứng dụng";
        SubApps.Text = en
            ? "Synchronize Vie / Eng globally or remember per application, Game Mode ScanCode, and custom exclusions"
            : "Đồng bộ Vie / Eng toàn hệ thống hoặc tự nhớ riêng cho từng phần mềm, chế độ Game và quy tắc loại trừ";

        HdrConvert.Text = en ? "Charset Converter & Text Tools" : "Chuyển mã & Công cụ văn bản";
        SubConvert.Text = en
            ? "High-speed conversion across 18 Vietnamese charsets with Word RTF formatting preservation"
            : "Chuyển đổi siêu tốc giữa 18 bảng mã Tiếng Việt (bảo toàn định dạng bảng/font RTF trong Microsoft Word)";

        HdrSystem.Text = en ? "System & Appearance" : "Hệ thống";
        SubSystem.Text = en
            ? "Configure Windows startup, Administrator elevation, Light/Dark theme, C-drive cache cleanup, and updates"
            : "Quản lý tự khởi động cùng Windows, quyền Administrator, chế độ Sáng/Tối, dọn bộ nhớ đệm và cập nhật phần mềm";

        if (SubShowOnStartup != null)
            SubShowOnStartup.Text = en
                ? "Always start silently in system tray when launched automatically with Windows"
                : "Luôn tự ẩn âm thầm khi khởi động tự động cùng Windows";

        if (LblSoftwareUpdate != null)
            LblSoftwareUpdate.Text = en ? "Software Update" : "Cập nhật phần mềm";

        HdrFonts.Text = en ? "Font Manager" : "Trình quản lý Font chữ";
        SubFonts.Text = en
            ? "Search installed Windows fonts, classify charsets, safely uninstall, and install Vietnamese Google Fonts"
            : "Tìm kiếm font đã cài trên Windows, phân loại bảng mã, gỡ bỏ an toàn và tải Google Fonts tiếng Việt";

        if (LblGoogleFontsHeader != null)
            LblGoogleFontsHeader.Text = en ? "Install Vietnamese Fonts from Google Fonts" : "Tải Font Tiếng Việt từ Google Fonts";

        HdrPhrases.Text = en ? "Phrase Dictionary (201+ Built-in Rules)" : "Từ điển cụm từ 2–4 từ (201 mẫu có sẵn)";
        SubPhrases.Text = en
            ? "Automatically suggest corrections for commonly misspelled 2–4 word Vietnamese phrases (Ctrl+Space quick fix)"
            : "Tự động gợi ý sửa các cụm từ Tiếng Việt hay viết sai (nhấn Ctrl+Space để thay nhanh, lưu tại RinKey_ChinhTa2Tu.txt)";

        if (HdrVersionHistory != null)
            HdrVersionHistory.Text = en
                ? $"Version History (25 releases: v1.0.0 → v{SystemService.CurrentVersion})"
                : $"Lịch sử cập nhật (25 phiên bản: v1.0.0 → v{SystemService.CurrentVersion})";
    }

    private static string FormatCleanProcessLabel(string? rawProc)
    {
        if (string.IsNullOrWhiteSpace(rawProc)) return "RinKey";
        string name = rawProc.Trim();
        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && name.Length > 4)
            name = name[..^4];
        if (name.Length > 1 && char.IsLower(name[0]))
            name = char.ToUpperInvariant(name[0]) + name[1..];
        return name;
    }

    private void UpdateResetHintText()
    {
        string prefix = _app.Settings.FunctionHotkeys.FormatModifierPrefix();
        TxtFnResetHint.Text =
            $"Mẹo: Khi cắm bàn phím rời, đổi layout ngôn ngữ hoặc cần làm mới bộ lọc phím, hãy nhấn {prefix} + F12 hoặc {prefix} + Space. " +
            $"Tổ hợp cố định Ctrl + Shift + Alt + Win + F1 (Bật Vie) / F2 (Chuyển Eng) luôn hoạt động song song.";
    }

    public void RefreshDynamicVisuals()
    {
        var s = _app.Settings;
        bool isV = _app.HookService.IsEffectiveVietnamese;
        bool isDark = SystemService.ResolveShouldUseDarkTheme(s.ThemeMode);
        bool en = s.Language == UiLanguage.English;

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
        var textPrimary = (Brush)FindResource("TextPrimaryBrush");

        Brush activeVBrush = s.TrayIconPreset switch
        {
            TrayColorPreset.Blue => hookPill,
            TrayColorPreset.Red => redBrush,
            _ => greenPill
        };
        Brush activeVTextBrush = s.TrayIconPreset switch
        {
            TrayColorPreset.Blue => accentBrush,
            TrayColorPreset.Red => redBrush,
            _ => greenBrush
        };
        Brush activeVSubtle = s.TrayIconPreset switch
        {
            TrayColorPreset.Blue => accentSubtle,
            TrayColorPreset.Red => redSubtle,
            _ => greenSubtle
        };

        var accentPill = TryFindResource("AccentPillBrush") as Brush ?? accentBrush;
        var activePillRim = TryFindResource("ActivePillRimBrush") as Brush ?? accentBrush;
        var greenRim = TryFindResource("GreenVRimBrush") as Brush ?? greenBrush;

        if (PathQuickTheme != null)
            PathQuickTheme.Data = isDark ? SunIconGeo : MoonIconGeo;

        Brush activeVRim = s.TrayIconPreset switch
        {
            TrayColorPreset.Blue => activePillRim,
            TrayColorPreset.Red => redBrush,
            _ => greenRim
        };

        SetSegBtn(BtnTopV, isV, activeVBrush, Brushes.White, textPrimary, activeVRim);
        SetSegBtn(BtnTopE, !isV, slateEBrush, Brushes.White, textPrimary, activePillRim);

        bool isHook = s.Mechanism == EngineMechanism.Hook;
        SetSegBtn(BtnTopHook, isHook, hookPill, Brushes.White, textPrimary, activePillRim);
        SetSegBtn(BtnTopIme, !isHook, hookPill, Brushes.White, textPrimary, activePillRim);

        SetSegBtn(BtnThemeSystem, s.ThemeMode == AppThemeMode.System, accentPill, accentText, textPrimary, activePillRim);
        SetSegBtn(BtnThemeLight, s.ThemeMode == AppThemeMode.Light, accentPill, accentText, textPrimary, activePillRim);
        SetSegBtn(BtnThemeDark, s.ThemeMode == AppThemeMode.Dark, accentPill, accentText, textPrimary, activePillRim);
        SetSegBtn(BtnEvModeWord, s.EvRestoreMode == EvRestoreMode.Word, accentPill, accentText, textPrimary, activePillRim);
        SetSegBtn(BtnEvModeSentence, s.EvRestoreMode == EvRestoreMode.Sentence, accentPill, accentText, textPrimary, activePillRim);
        SetSegBtn(BtnTrayGreen, s.TrayIconPreset == TrayColorPreset.Green, greenPill, Brushes.White, textPrimary, greenRim);
        SetSegBtn(BtnTrayBlue, s.TrayIconPreset == TrayColorPreset.Blue, accentPill, accentText, textPrimary, activePillRim);
        SetSegBtn(BtnTrayRed, s.TrayIconPreset == TrayColorPreset.Red, redBrush, Brushes.White, textPrimary, redBrush);

        SetSegBtn(BtnLangVi, s.Language == UiLanguage.Vietnamese, accentPill, accentText, textPrimary, activePillRim);
        SetSegBtn(BtnLangEn, s.Language == UiLanguage.English, accentPill, accentText, textPrimary, activePillRim);

        var cadAccent = (Brush)FindResource("CadAccentBrush");
        var cardBrush = (Brush)FindResource("CardBrush");
        SetPresetBtn(BtnCadPresetAuto, s.Cad.ActivePreset == CadPresetMode.FontAwareAuto, cadAccent, Brushes.White, cardBrush, textPrimary);
        SetPresetBtn(BtnCadPresetMsV7, s.Cad.ActivePreset == CadPresetMode.MicroStationV7Tcvn3, cadAccent, Brushes.White, cardBrush, textPrimary);
        SetPresetBtn(BtnCadPresetMsV8, s.Cad.ActivePreset == CadPresetMode.MicroStationV8Tcvn3, cadAccent, Brushes.White, cardBrush, textPrimary);
        SetPresetBtn(BtnCadPresetMsV8i, s.Cad.ActivePreset == CadPresetMode.MicroStationV8iAuto, cadAccent, Brushes.White, cardBrush, textPrimary);
        SetPresetBtn(BtnCadPresetAcadTcvn, s.Cad.ActivePreset == CadPresetMode.AutoCadTcvn3, cadAccent, Brushes.White, cardBrush, textPrimary);
        SetPresetBtn(BtnCadPresetAcadVni, s.Cad.ActivePreset == CadPresetMode.AutoCadVni, cadAccent, Brushes.White, cardBrush, textPrimary);
        SetPresetBtn(BtnCadPresetAcadUni, s.Cad.ActivePreset == CadPresetMode.AutoCadUnicode, cadAccent, Brushes.White, cardBrush, textPrimary);

        TxtCadHeaderBadge.Text = s.Cad.Enabled ? FormatPresetName(s.Cad.ActivePreset) : (en ? "CAD Disabled" : "CAD đang tắt");

        string mechLabel = _app.HookService.IsActiveWindowCad
            ? $"CAD · {EncodingConverter.GetEncodingDisplayName(_app.HookService.EffectiveEncoding)}"
            : (_app.HookService.EffectiveMechanism == EngineMechanism.Ime ? "IME" : "Hook");

        BdSidebarStatePill.Background = isV ? activeVSubtle : (Brush)FindResource("SegmentBgBrush");
        BdSidebarStatePill.BorderBrush = isV ? activeVRim : (Brush)FindResource("CardRimBorderBrush");
        TxtActiveStatusBadge.Text = isV
            ? $"● Vie (V) · {mechLabel}"
            : $"● Eng (E) · {mechLabel}";
        TxtActiveStatusBadge.Foreground = isV ? activeVTextBrush : (Brush)FindResource("TextSecondaryBrush");

        string rawApp = string.IsNullOrWhiteSpace(_app.HookService.ActiveProcessName) ? "RinKey.exe" : _app.HookService.ActiveProcessName;
        string cleanApp = FormatCleanProcessLabel(rawApp);
        RunActiveAppStatus.Text = en ? $"App: {cleanApp}" : $"Ứng dụng: {cleanApp}";
        TxtActiveAppStatus.ToolTip = rawApp;

        // v2.8.4: low-level telemetry (hook / raw-input latency) keeps running but is no longer shown on the UI.
        if (!_app.HookService.IsHookActive)
        {
            TxtActiveStatusBadge.Text = en ? "● Paused" : "● Tạm dừng";
        }
    }

    private static void SetSegBtn(Button b, bool active, Brush accent, Brush accentText, Brush normalText, Brush? activeRim = null)
    {
        b.Background = active ? accent : Brushes.Transparent;
        b.Foreground = active ? accentText : normalText;
        if (active && activeRim != null)
        {
            b.BorderBrush = activeRim;
            b.BorderThickness = new Thickness(1);
        }
        else
        {
            b.BorderBrush = Brushes.Transparent;
            b.BorderThickness = new Thickness(0);
        }
    }

    private void ApplyGuiLayoutMode()
    {
        if (_app.Settings.UseModernGui)
        {
            ModernViewRoot.Visibility = Visibility.Visible;
            ClassicViewRoot.Visibility = Visibility.Collapsed;
            ResizeMode = ResizeMode.CanResize;
            MinWidth = 780;
            MinHeight = 550;
            if (WindowState == WindowState.Normal)
            {
                if (Width < 780) Width = 940;
                if (Height < 550) Height = 695;
            }
            BtnMaximize.Visibility = Visibility.Visible;
        }
        else
        {
            if (WindowState == WindowState.Maximized) WindowState = WindowState.Normal;
            ModernViewRoot.Visibility = Visibility.Collapsed;
            ClassicViewRoot.Visibility = Visibility.Visible;
            ResizeMode = ResizeMode.CanMinimize;
            MinWidth = 695;
            MinHeight = 370;
            Width = 715;
            Height = 400;
            BtnMaximize.Visibility = Visibility.Collapsed;
        }
    }

    public void SelectTab(int tabIndex)
    {
        CancelHotkeyCapture();
        if (!_app.Settings.UseModernGui)
        {
            _app.Settings.UseModernGui = true;
            ApplyGuiLayoutMode();
        }
        var panels = new UIElement[] { PanelTyping, PanelHotkeys, PanelMacros, PanelApps, PanelCad, PanelConvert, PanelSystem, PanelAbout, PanelFonts, PanelPhrases };
        var navs = new RadioButton[] { NavTyping, NavHotkeys, NavMacros, NavApps, NavCad, NavConvert, NavSystem, NavAbout, NavFonts, NavPhrases };

        bool changed = tabIndex >= 0 && tabIndex < panels.Length && panels[tabIndex].Visibility != Visibility.Visible;
        for (int i = 0; i < panels.Length; i++)
        {
            panels[i].Visibility = i == tabIndex ? Visibility.Visible : Visibility.Collapsed;
            if (i == tabIndex) navs[i].IsChecked = true;
        }
        if (tabIndex == 8 && _allInstalledFonts.Count == 0) RefreshInstalledFontsAsync();
        if (tabIndex == 9 && _allPhrases.Count == 0) RefreshPhrasesList();
        MainContentScroller?.ScrollToTop();
        if (changed && !_isInitializing && IsVisible && tabIndex >= 0 && tabIndex < panels.Length)
        {
            WindowZoomAnimator.AnimatePanelEntrance(panels[tabIndex]);
        }
    }

    public void SetSnapshotState(int tabIndex, bool scrollBottom = false, bool showCustomKeys = false)
    {
        SelectTab(tabIndex);
        if (PanelCustomKeyMap != null)
            PanelCustomKeyMap.Visibility = showCustomKeys ? Visibility.Visible : Visibility.Collapsed;
        UpdateLayout();
        if (scrollBottom) MainContentScroller?.ScrollToBottom();
        else MainContentScroller?.ScrollToTop();
        UpdateLayout();
    }

    // --- Interactive Hotkey Capture ---

    private void CancelHotkeyCapture(bool refreshUi = true)
    {
        bool wasCapturing = !string.IsNullOrEmpty(_capturingTarget) || _app.HookService.IsCapturingHotkey;
        _capturingTarget = null;
        _app.HookService.IsCapturingHotkey = false;
        if (_capturingButton != null)
        {
            _capturingButton.ClearValue(BorderBrushProperty);
            _capturingButton = null;
        }
        if (wasCapturing && refreshUi && !_isInitializing)
        {
            LoadSettingsIntoUi();
        }
    }

    private void BtnCaptureKey_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn) return;
        CancelHotkeyCapture(refreshUi: false);
        _capturingTarget = btn.Tag?.ToString();
        _capturingButton = btn;
        _app.HookService.IsCapturingHotkey = true;
        btn.Content = "⌨ Nhấn phím...";
        btn.BorderBrush = (Brush)FindResource("AccentBrush");
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (string.IsNullOrEmpty(_capturingTarget)) return;

        Key key = e.Key == Key.System ? e.SystemKey : e.Key;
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
            "EVRESTORE" => _app.Settings.EvRestoreHotkey,
            "RESTORE" => _app.Settings.RestoreWordHotkey,
            "MECH" => _app.Settings.ToggleMechanismHotkey,
            "PHRASE" => _app.Settings.PhraseFixHotkey,
            "SELCONV" => _app.Settings.ConvertSelectionHotkey,
            "REMOTE" => _app.Settings.RemoteShortcutHotkey,
            _ => null
        };

        if (binding != null)
        {
            binding.VirtualKey = vk;
        }

        CancelHotkeyCapture(refreshUi: false);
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

        s.EvRestoreHotkey.Ctrl = ChkEvResCtrl.IsChecked == true;
        s.EvRestoreHotkey.Shift = ChkEvResShift.IsChecked == true;
        s.EvRestoreHotkey.Alt = ChkEvResAlt.IsChecked == true;
        s.EvRestoreHotkey.Win = ChkEvResWin.IsChecked == true;

        s.RestoreWordHotkey.Ctrl = ChkResCtrl.IsChecked == true;
        s.RestoreWordHotkey.Shift = ChkResShift.IsChecked == true;
        s.RestoreWordHotkey.Alt = ChkResAlt.IsChecked == true;
        s.RestoreWordHotkey.Win = ChkResWin.IsChecked == true;

        s.ToggleMechanismHotkey.Ctrl = ChkMechCtrl.IsChecked == true;
        s.ToggleMechanismHotkey.Shift = ChkMechShift.IsChecked == true;
        s.ToggleMechanismHotkey.Alt = ChkMechAlt.IsChecked == true;
        s.ToggleMechanismHotkey.Win = ChkMechWin.IsChecked == true;

        s.PhraseFixHotkey.Ctrl = ChkPhrCtrl.IsChecked == true;
        s.PhraseFixHotkey.Shift = ChkPhrShift.IsChecked == true;
        s.PhraseFixHotkey.Alt = ChkPhrAlt.IsChecked == true;
        s.PhraseFixHotkey.Win = ChkPhrWin.IsChecked == true;

        s.ConvertSelectionHotkey.Ctrl = ChkSelCtrl.IsChecked == true;
        s.ConvertSelectionHotkey.Shift = ChkSelShift.IsChecked == true;
        s.ConvertSelectionHotkey.Alt = ChkSelAlt.IsChecked == true;
        s.ConvertSelectionHotkey.Win = ChkSelWin.IsChecked == true;

        s.RemoteShortcutHotkey.Ctrl = ChkRemCtrl.IsChecked == true;
        s.RemoteShortcutHotkey.Shift = ChkRemShift.IsChecked == true;
        s.RemoteShortcutHotkey.Alt = ChkRemAlt.IsChecked == true;
        s.RemoteShortcutHotkey.Win = ChkRemWin.IsChecked == true;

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

    // --- Window Chrome & Title Bar Handlers ---

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2 && _app.Settings.UseModernGui)
        {
            ToggleMaximizeRestore();
            return;
        }
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    private void ToggleMaximizeRestore()
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private WindowState _lastWindowState = WindowState.Normal;

    private void Window_StateChanged(object sender, EventArgs e)
    {
        if (PathMaximizeIcon != null)
            PathMaximizeIcon.Data = WindowState == WindowState.Maximized ? RestoreIconGeo : MaximizeIconGeo;
        if (RootWindowBorder != null)
        {
            bool isMax = WindowState == WindowState.Maximized;
            RootWindowBorder.CornerRadius = isMax ? new CornerRadius(0) : new CornerRadius(28);
            // WM_GETMINMAXINFO already clamps the maximized window to the monitor work area, so zero padding is needed.
            RootWindowBorder.Padding = isMax ? new Thickness(_maxInfoHooked ? 0 : 6) : new Thickness(0);
            RootWindowBorder.BorderThickness = isMax && _maxInfoHooked ? new Thickness(0) : new Thickness(1.35);
        }

        // v2.8.4: zoom back out from the taskbar when restored from minimized.
        if (_lastWindowState == WindowState.Minimized && WindowState != WindowState.Minimized)
            WindowZoomAnimator.ZoomIn(RootWindowBorder);
        _lastWindowState = WindowState;
    }

    private void Window_Closing(object sender, CancelEventArgs e)
    {
        CancelHotkeyCapture(refreshUi: false);
        if (!_app.IsExiting)
        {
            e.Cancel = true;
            HideToTrayAnimated();
        }
    }

    /// <summary>v2.8.4: zoom-out + fade, then hide to the system tray.</summary>
    public void HideToTrayAnimated()
    {
        CancelHotkeyCapture();
        if (!IsVisible) return;
        WindowZoomAnimator.ZoomOut(RootWindowBorder, () =>
        {
            if (!_app.IsExiting) Hide();
        });
    }

    private void MinimizeAnimated()
    {
        CancelHotkeyCapture();
        WindowZoomAnimator.ZoomOut(RootWindowBorder, () => WindowState = WindowState.Minimized);
    }

    private void Window_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is true && WindowState != WindowState.Minimized)
            WindowZoomAnimator.ZoomIn(RootWindowBorder);
    }

    private void BtnMinimize_Click(object sender, RoutedEventArgs e) => MinimizeAnimated();
    private void BtnMaximize_Click(object sender, RoutedEventArgs e) => ToggleMaximizeRestore();
    private void BtnCloseToTray_Click(object sender, RoutedEventArgs e) => HideToTrayAnimated();
    private void BtnOpenTrayPopup_Click(object sender, RoutedEventArgs e) => _app.ShowTrayPopup();

    private void BtnQuickTheme_Click(object sender, RoutedEventArgs e)
    {
        bool curDark = SystemService.ResolveShouldUseDarkTheme(_app.Settings.ThemeMode);
        _app.Settings.ThemeMode = curDark ? AppThemeMode.Light : AppThemeMode.Dark;
        _app.ApplyTheme();
        _app.SaveAndRefreshAll();
    }

    private void BtnSwitchGuiMode_Click(object sender, RoutedEventArgs e)
    {
        CancelHotkeyCapture(refreshUi: false);
        _app.Settings.UseModernGui = !_app.Settings.UseModernGui;
        LoadSettingsIntoUi();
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
        if (!string.IsNullOrEmpty(TxtCkHorn.Text)) ck.Horn = TxtCkHorn.Text[0];
        if (!string.IsNullOrEmpty(TxtCkBreve.Text)) ck.Breve = TxtCkBreve.Text[0];
        if (!string.IsNullOrEmpty(TxtCkStrokeD.Text)) ck.StrokeD = TxtCkStrokeD.Text[0];
        if (!string.IsNullOrEmpty(TxtCkCircA.Text)) ck.CircumflexA = TxtCkCircA.Text[0];
        if (!string.IsNullOrEmpty(TxtCkCircE.Text)) ck.CircumflexE = TxtCkCircE.Text[0];
        if (!string.IsNullOrEmpty(TxtCkCircO.Text)) ck.CircumflexO = TxtCkCircO.Text[0];
        _app.Settings.InputMethod = InputMethodType.Custom;
        CmbInputMethod.SelectedValue = InputMethodType.Custom;
        _app.SaveAndRefreshAll();
        PanelCustomKeyMap.Visibility = Visibility.Collapsed;
        MessageBox.Show("Đã lưu và kích hoạt kiểu gõ Tự định nghĩa!", "RinKey", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void BtnClearQuickTest_Click(object sender, RoutedEventArgs e)
    {
        TxtQuickTypingTest.Clear();
        TxtQuickTypingTest.Focus();
    }

    private void SettingToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        var s = _app.Settings;
        s.SpellCheck = ChkSpellCheck.IsChecked == true;
        s.RestoreWrongSpelling = ChkRestoreWrong.IsChecked == true;
        s.FreeTonePlacement = ChkFreeTone.IsChecked == true;
        s.ModernTonePlacement = ChkModernTone.IsChecked == true;
        s.EnableBracketShortcut = ChkBracketShortcut.IsChecked == true;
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
        s.ConvertRenameFonts = ChkConvertRenameFonts.IsChecked == true;
        s.ConvertAutoDetectSource = ChkConvertAutoDetect.IsChecked == true;
        s.ConvertRemoveDiacritics = ChkConvertRemoveDiacritics.IsChecked == true;
        s.DisableInPasswordFields = ChkDisableInPassword.IsChecked == true;
        s.RestoreOnEvSwitch = ChkRestoreOnEvSwitch.IsChecked == true;
        s.PhraseCheckEnabled = ChkPhraseCheck.IsChecked == true;
        s.SpellUnderlineEnabled = ChkSpellUnderline.IsChecked == true;
        s.SpellUnderlineInOffice = ChkSpellUnderlineOffice.IsChecked == true;
        s.RemoteShortcutEnabled = ChkRemoteShortcut.IsChecked == true;
        s.RemoteShortcutUseClipboard = ChkRemoteUseClip.IsChecked == true;
        s.AutoDetectOfficeFont = ChkAutoDetectOfficeFont.IsChecked == true;
        s.ShowWindowOnStartup = ChkShowOnStartup.IsChecked == true;
        s.LeftClickTrayOpensFlyout = ChkLeftClickFlyout.IsChecked == true;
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
        _app.SaveAndRefreshAll(reloadCollections: true);
    }

    private void RowItemEnabled_Click(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        MacroEngine.InvalidateCache(_app.Settings);
        MacroEngine.SaveToExternalFile(_app.Settings);
        _app.SaveAndRefreshAll();
    }

    // --- Macros ---

    private void TxtMacroSearch_TextChanged(object sender, TextChangedEventArgs e)
    {
        _macroSearchFilter = TxtMacroSearch.Text ?? string.Empty;
        if (HintMacroSearch != null)
            HintMacroSearch.Visibility = string.IsNullOrEmpty(_macroSearchFilter) ? Visibility.Visible : Visibility.Collapsed;
        if (!_isInitializing) RefreshMacroGrid();
    }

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
        MacroEngine.InvalidateCache(_app.Settings);
        MacroEngine.SaveToExternalFile(_app.Settings);
        TxtMacroTrigger.Clear();
        TxtMacroReplacement.Clear();
        _app.SaveAndRefreshAll(reloadCollections: true);
    }

    private void BtnDeleteMacro_Click(object sender, RoutedEventArgs e)
    {
        if (GridMacros.SelectedItem is MacroEntry selected)
        {
            lock (SettingsService.StateSyncRoot) { _app.Settings.Macros.Remove(selected); }
            MacroEngine.InvalidateCache(_app.Settings);
            MacroEngine.SaveToExternalFile(_app.Settings);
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
            MacroEngine.InvalidateCache(_app.Settings);
            MacroEngine.SaveToExternalFile(_app.Settings);
            _app.SaveAndRefreshAll(reloadCollections: true);
            MessageBox.Show($"Đã nạp thành công {imported.Count} mục gõ tắt từ file!", "RinKey", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void BtnExportMacro_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog { Filter = "Text files (*.txt)|*.txt", FileName = "RinKey_Macros.txt" };
        if (dlg.ShowDialog() == true)
        {
            MacroEngine.ExportToTextFile(dlg.FileName, _app.Settings.Macros);
            MessageBox.Show("Đã xuất bảng gõ tắt thành công!", "RinKey", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    // --- App Rules ---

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
            _app.Settings.AppRules.RemoveAll(r => r.ProcessName.Equals(exe, StringComparison.OrdinalIgnoreCase));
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

        if (preset is CadPresetMode.MicroStationV7Tcvn3 or CadPresetMode.MicroStationV8Tcvn3 or CadPresetMode.AutoCadTcvn3)
            _app.Settings.Cad.FallbackEncoding = CharacterEncodingType.Tcvn3Abc;
        else if (preset == CadPresetMode.AutoCadVni)
            _app.Settings.Cad.FallbackEncoding = CharacterEncodingType.VniWindows;
        else if (preset == CadPresetMode.AutoCadUnicode)
            _app.Settings.Cad.FallbackEncoding = CharacterEncodingType.Unicode;

        _app.SaveAndRefreshAll(reloadCollections: true);
    }

    private void CadSetting_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        var cad = _app.Settings.Cad;
        cad.Enabled = ChkCadEnabled.IsChecked == true;
        cad.AutoDetectFontEncoding = ChkCadAutoFont.IsChecked == true;
        cad.AutoPromptMissingFonts = ChkCadAutoPromptMissing.IsChecked == true;
        cad.AutoSyncDrawingEncoding = ChkCadAutoSyncDrawing.IsChecked == true;
        cad.DisableClipboardForTcvn3 = ChkCadDisableClipTcvn3.IsChecked == true;
        cad.SmartMicroStationAndAutoCad = ChkCadSmartEngine.IsChecked == true;
        cad.AlwaysUseClipboardAllApps = ChkCadAlwaysClipboard.IsChecked == true;
        _app.SaveAndRefreshAll();
    }

    public void ApplyCadDrawingScanResult(CadDrawingScanResult? scan)
    {
        if (TxtCadDrawingScanSummary == null || ListDetectedCadDrawingFonts == null) return;
        if (scan == null || scan.Fonts.Count == 0)
        {
            ListDetectedCadDrawingFonts.ItemsSource = null;
            ListDetectedCadDrawingFonts.Visibility = Visibility.Collapsed;
            if (scan != null)
            {
                TxtCadDrawingScanSummary.Text = $"Bản vẽ [{scan.DrawingDisplayName}] ({scan.CadVersionTag}): Không phát hiện kiểu chữ đặc biệt nào ngoài font tiêu chuẩn.";
            }
            return;
        }

        int missingCount = scan.MissingFonts.Count;
        string syncEnc = scan.DominantEncoding.HasValue
            ? EncodingConverter.GetEncodingDisplayName(scan.DominantEncoding.Value)
            : "Tự động";

        if (missingCount > 0)
        {
            TxtCadDrawingScanSummary.Text =
                $"⚠ Bản vẽ [{scan.DrawingDisplayName}] ({scan.CadVersionTag}) · Đã nhận diện {scan.Fonts.Count} font · " +
                $"ĐANG THIẾU {missingCount} FONT trên máy! (Bảng mã đồng bộ: {syncEnc})";
            TxtCadDrawingScanSummary.Foreground = (Brush)FindResource("CadAccentBrush");
        }
        else
        {
            TxtCadDrawingScanSummary.Text =
                $"✓ Bản vẽ [{scan.DrawingDisplayName}] ({scan.CadVersionTag}) · Đã có đủ {scan.Fonts.Count}/{scan.Fonts.Count} font trên máy · " +
                $"Bảng mã đồng bộ: {syncEnc}";
            TxtCadDrawingScanSummary.Foreground = (Brush)FindResource("AccentBrush");
        }

        ListDetectedCadDrawingFonts.ItemsSource = scan.Fonts.Take(18).ToList();
        ListDetectedCadDrawingFonts.Visibility = Visibility.Visible;
    }

    private async void BtnScanActiveCadDrawing_Click(object sender, RoutedEventArgs e)
    {
        BtnScanActiveCadDrawing.IsEnabled = false;
        TxtCadDrawingScanSummary.Text = "⏳ Đang quét tiến trình AutoCAD / ZWCAD / GstarCAD / BricsCAD / MicroStation đang mở...";
        try
        {
            var scan = await Task.Run(() => _app.ScanCurrentlyRunningCadDrawing());
            if (scan == null)
            {
                TxtCadDrawingScanSummary.Text = "ℹ Chưa phát hiện cửa sổ bản vẽ CAD nào đang mở. Hãy mở file bản vẽ trong AutoCAD/MicroStation hoặc bấm 'Chọn file CAD (.dwg/.dxf/.dgn)'.";
                TxtCadDrawingScanSummary.Foreground = (Brush)FindResource("TextSecondaryBrush");
                ListDetectedCadDrawingFonts.Visibility = Visibility.Collapsed;
                return;
            }

            if (scan.DominantEncoding.HasValue && _app.Settings.Cad.AutoSyncDrawingEncoding)
            {
                _app.HookService.RefreshActiveCadEncoding();
            }

            ApplyCadDrawingScanResult(scan);
            if (scan.HasMissingFonts)
            {
                _app.ShowCadMissingFontProposal(scan, forcePrompt: true);
            }
        }
        catch (Exception ex)
        {
            TxtCadDrawingScanSummary.Text = "⚠ Lỗi quét bản vẽ CAD đang mở: " + ex.Message;
            TxtCadDrawingScanSummary.Foreground = (Brush)FindResource("TextSecondaryBrush");
        }
        finally
        {
            BtnScanActiveCadDrawing.IsEnabled = true;
        }
    }

    private async void BtnScanCadDrawingFile_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Chọn file bản vẽ CAD (.dwg, .dxf, .dgn) để kiểm tra & tự động cài Font Tiếng Việt",
            Filter = "Bản vẽ CAD (*.dwg;*.dxf;*.dgn)|*.dwg;*.dxf;*.dgn|AutoCAD DWG (*.dwg)|*.dwg|AutoCAD DXF (*.dxf)|*.dxf|MicroStation DGN (*.dgn)|*.dgn",
            CheckFileExists = true
        };
        if (dlg.ShowDialog(this) != true) return;

        string path = dlg.FileName;
        BtnScanCadDrawingFile.IsEnabled = false;
        TxtCadDrawingScanSummary.Text = $"⏳ Đang phân tích font trong bản vẽ [{System.IO.Path.GetFileName(path)}]...";
        try
        {
            var scan = await Task.Run(() => CadDrawingFontScanner.ScanDrawingFile(path, _app.Settings.Cad));

            if (scan.DominantEncoding.HasValue && _app.Settings.Cad.AutoSyncDrawingEncoding)
            {
                _app.HookService.RefreshActiveCadEncoding();
            }

            ApplyCadDrawingScanResult(scan);
            if (scan.HasMissingFonts)
            {
                _app.ShowCadMissingFontProposal(scan, forcePrompt: true);
            }
        }
        catch (Exception ex)
        {
            TxtCadDrawingScanSummary.Text = "⚠ Không thể phân tích file bản vẽ CAD: " + ex.Message;
            TxtCadDrawingScanSummary.Foreground = (Brush)FindResource("TextSecondaryBrush");
        }
        finally
        {
            BtnScanCadDrawingFile.IsEnabled = true;
        }
    }

    private void BtnAutoInstallMissingCadFonts_Click(object sender, RoutedEventArgs e)
    {
        var scan = CadDrawingFontScanner.LatestScanResult;
        if (scan != null && scan.HasMissingFonts)
        {
            _app.ShowCadMissingFontProposal(scan, forcePrompt: true);
            return;
        }

        // No scanned missing fonts yet -> offer installing the full 350 Vietnamese CAD Font Pack or choosing a drawing file
        BtnInstallFullCadFontPack_Click(sender, e);
    }

    private async void BtnInstallFullCadFontPack_Click(object sender, RoutedEventArgs e)
    {
        var ask = MessageBox.Show(
            this,
            "Tải và cài đặt tự động trọn bộ 350 Font CAD Tiếng Việt tiêu chuẩn (246 font .SHX + 104 font .Vn TCVN3 & VNI TrueType) vào Windows Fonts và tất cả thư mục Support của AutoCAD / ZWCAD / GstarCAD / BricsCAD trên máy?",
            "RinKey — Cài tự động trọn bộ Font CAD Tiếng Việt",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (ask != MessageBoxResult.Yes) return;

        BtnInstallFullCadFontPack.IsEnabled = false;
        BtnAutoInstallMissingCadFonts.IsEnabled = false;
        try
        {
            var progress = new Progress<string>(msg =>
            {
                TxtCadDrawingScanSummary.Text = "⏳ " + msg;
                TxtCadDrawingScanSummary.Foreground = (Brush)FindResource("CadAccentBrush");
            });

            var report = await CadFontPackService.DownloadAndInstallCadFontsAsync(
                missingFonts: null, installFullPack: true, progress: progress);

            RefreshInstalledFontsListIfLoaded();
            if (CadDrawingFontScanner.LatestScanResult != null && !string.IsNullOrEmpty(CadDrawingFontScanner.LatestScanResult.DrawingPath))
            {
                var rescan = await Task.Run(() => CadDrawingFontScanner.ScanDrawingFile(CadDrawingFontScanner.LatestScanResult.DrawingPath, _app.Settings.Cad));
                ApplyCadDrawingScanResult(rescan);
            }
            else
            {
                TxtCadDrawingScanSummary.Text = report.Success
                    ? $"✓ Đã cài đặt trọn bộ {report.InstalledTtfCount} font Windows (.TTF) và {report.InstalledShxCount} font CAD (.SHX)!"
                    : report.SummaryMessage;
            }

            MessageBox.Show(
                this,
                report.SummaryMessage,
                report.Success ? "RinKey — Hoàn tất cài đặt Font CAD" : "RinKey — Thông báo",
                MessageBoxButton.OK,
                report.Success ? MessageBoxImage.Information : MessageBoxImage.Warning);
        }
        catch (Exception ex)
        {
            TxtCadDrawingScanSummary.Text = "⚠ Lỗi cài đặt bộ Font CAD: " + ex.Message;
            MessageBox.Show(
                this,
                "Không thể cài đặt bộ Font CAD: " + ex.Message,
                "RinKey — Lỗi cài đặt Font CAD",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
        finally
        {
            BtnInstallFullCadFontPack.IsEnabled = true;
            BtnAutoInstallMissingCadFonts.IsEnabled = true;
        }
    }

    public void RefreshInstalledFontsListIfLoaded()
    {
        try
        {
            if (PanelFonts?.Visibility == Visibility.Visible)
                RefreshInstalledFontsAsync();
        }
        catch { }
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
        var (_, _, _, testSummary) = SelfTestRunner.RunAll();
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

    // --- Converter & Text Tools ---

    private void BtnSwapEncodings_Click(object sender, RoutedEventArgs e)
    {
        var src = CmbConvertSource.SelectedValue;
        CmbConvertSource.SelectedValue = CmbConvertTarget.SelectedValue;
        CmbConvertTarget.SelectedValue = src;
        SyncConverterEncodings();
        _app.SaveAndRefreshAll();
    }

    private void CmbConvertEncoding_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
        SyncConverterEncodings();
        _app.SaveAndRefreshAll();
    }

    private void SyncConverterEncodings()
    {
        if (CmbConvertSource.SelectedValue is CharacterEncodingType s) _app.Settings.ConvertSourceEncoding = s;
        if (CmbConvertTarget.SelectedValue is CharacterEncodingType t) _app.Settings.ConvertTargetEncoding = t;
    }

    private void TxtConvertSandbox_TextChanged(object sender, TextChangedEventArgs e) => UpdateConverterCharCount();

    private void UpdateConverterCharCount()
    {
        if (TxtConvertCharCount == null || TxtConvertSandbox == null) return;
        int len = TxtConvertSandbox.Text?.Length ?? 0;
        TxtConvertCharCount.Text = _app.Settings.Language == UiLanguage.English ? $"{len:N0} chars" : $"{len:N0} ký tự";
    }

    private void BtnPasteToSandbox_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (Clipboard.ContainsText())
                TxtConvertSandbox.Text = Clipboard.GetText();
        }
        catch { }
    }

    private void BtnCopyFromSandbox_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!string.IsNullOrEmpty(TxtConvertSandbox.Text))
            {
                Clipboard.SetText(TxtConvertSandbox.Text);
                _app.ShowBalloon("RinKey", "Đã sao chép văn bản kết quả vào Clipboard!");
            }
        }
        catch { }
    }

    private void BtnClearSandbox_Click(object sender, RoutedEventArgs e) => TxtConvertSandbox.Clear();

    private void BtnConvertClipboardNow_Click(object sender, RoutedEventArgs e)
    {
        SyncConverterEncodings();
        _app.SaveAndRefreshAll();
        _app.RunClipboardConversion();
    }

    private void BtnCaseUpper_Click(object sender, RoutedEventArgs e) => RunCaseAction("UPPER");
    private void BtnCaseLower_Click(object sender, RoutedEventArgs e) => RunCaseAction("LOWER");
    private void BtnCaseSentence_Click(object sender, RoutedEventArgs e) => RunCaseAction("SENTENCE");
    private void BtnCaseTitle_Click(object sender, RoutedEventArgs e) => RunCaseAction("TITLE");

    private void BtnRemoveAccents_Click(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrEmpty(TxtConvertSandbox.Text))
        {
            TxtConvertSandbox.Text = EncodingConverter.RemoveAccents(TxtConvertSandbox.Text);
        }
        else
        {
            bool ok = EncodingConverter.ConvertClipboard(CharacterEncodingType.Unicode, CharacterEncodingType.Unicode, _app.Settings.PreserveWordRtfFormatting, removeAccents: true);
            if (ok) _app.ShowBalloon("RinKey", "Đã bỏ dấu Tiếng Việt trong Clipboard!");
        }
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
            if (ok) _app.ShowBalloon("RinKey", "Đã chuyển đổi chữ HOA/thường trong Clipboard!");
        }
    }

    private void BtnConvertSandbox_Click(object sender, RoutedEventArgs e)
    {
        SyncConverterEncodings();
        _app.SaveAndRefreshAll();
        string input = TxtConvertSandbox.Text ?? string.Empty;
        string converted = _app.Settings.ConvertAutoDetectSource
            ? EncodingConverter.ConvertMixedAuto(input, _app.Settings.ConvertTargetEncoding)
            : EncodingConverter.Convert(input, _app.Settings.ConvertSourceEncoding, _app.Settings.ConvertTargetEncoding);
        if (_app.Settings.ConvertRemoveDiacritics)
        {
            string uni = EncodingConverter.ToUnicode(converted, _app.Settings.ConvertTargetEncoding);
            converted = EncodingConverter.FromUnicode(EncodingConverter.RemoveAccents(uni), _app.Settings.ConvertTargetEncoding);
        }
        TxtConvertSandbox.Text = converted;
    }

    // --- System & Self-Test ---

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
        try
        {
            bool previous = _app.Settings.RunAsAdmin;
            bool desired = ChkRunAsAdmin.IsChecked == true;
            _app.Settings.RunAsAdmin = desired;
            if (_app.Settings.StartWithWindows)
            {
                var (ok, msg) = await System.Threading.Tasks.Task.Run(() => SystemService.ConfigureStartup(true, desired));
                if (!ok)
                {
                    _app.Settings.RunAsAdmin = previous;
                    _isInitializing = true;
                    ChkRunAsAdmin.IsChecked = previous;
                    _isInitializing = false;
                    MessageBox.Show(msg, "RinKey - Khởi động cùng Windows", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            SettingsService.Save(_app.Settings);
            _app.SaveAndRefreshAll();
            if (_app.Settings.RunAsAdmin && !SystemService.IsRunningAsAdministrator())
            {
                if (MessageBox.Show("Khởi động lại RinKey với quyền Administrator ngay bây giờ?", "RinKey", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                    SystemService.RestartApplication(asAdmin: true);
            }
        }
        catch (Exception ex) { App.LogError("MainWindow.ChkRunAsAdmin_Click", ex); }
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
        try
        {
            _app.Settings.StartWithWindows = enable;
            TxtStartupStatus.Text = enable ? "Đang thiết lập tự khởi động..." : "Đang tắt tự khởi động...";
            SettingsService.Save(_app.Settings);

            var (ok, msg) = await System.Threading.Tasks.Task.Run(() =>
                SystemService.ConfigureStartup(enable, _app.Settings.RunAsAdmin));

            if (!ok)
            {
                _app.Settings.StartWithWindows = await Task.Run(() => SystemService.QueryStartupStatusBlocking().IsEnabled);
                MessageBox.Show(msg, "RinKey - Khởi động cùng Windows", MessageBoxButton.OK, MessageBoxImage.Warning);
            }

            var (actualOn, statusText) = SystemService.GetCachedStartupStatus(_app.Settings.StartWithWindows);
            UpdateStartupStatusDisplay(actualOn, statusText);
            _app.SaveAndRefreshAll();
        }
        catch (Exception ex) { App.LogError("MainWindow.ApplyStartupToggleAsync", ex); }
    }

    private async void BtnRepairStartup_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            TxtStartupStatus.Text = "Đang kiểm tra & sửa lỗi khóa khởi động Windows...";
            var (actualOn, statusText) = await SystemService.RefreshAndHealStartupAsync(
                _app.Settings.StartWithWindows, _app.Settings.RunAsAdmin);
            UpdateStartupStatusDisplay(actualOn, statusText);
            MessageBox.Show(
                $"Kết quả kiểm tra Khởi động cùng Windows:\n\n• {statusText}\n• Đường dẫn: {SystemService.GetCurrentExecutablePath()}",
                "RinKey - Kiểm tra khởi động", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { App.LogError("MainWindow.BtnRepairStartup_Click", ex); }
    }

    private void BtnPreviewSound_Click(object sender, RoutedEventArgs e)
    {
        SystemService.PlaySwitchTone(_app.HookService.IsEffectiveVietnamese);
    }

    private void BtnRunSelfTestOnly_Click(object sender, RoutedEventArgs e)
    {
        var (ok, _, _, report) = SelfTestRunner.RunAll();
        MessageBox.Show(report, ok ? "RinKey Self-Test: 100% ĐẠT" : "RinKey Self-Test: Có lỗi",
            MessageBoxButton.OK, ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
    }

    private void BtnThemeSystem_Click(object sender, RoutedEventArgs e) { _app.Settings.ThemeMode = AppThemeMode.System; _app.ApplyTheme(); _app.SaveAndRefreshAll(); }
    private void BtnThemeLight_Click(object sender, RoutedEventArgs e) { _app.Settings.ThemeMode = AppThemeMode.Light; _app.ApplyTheme(); _app.SaveAndRefreshAll(); }
    private void BtnThemeDark_Click(object sender, RoutedEventArgs e) { _app.Settings.ThemeMode = AppThemeMode.Dark; _app.ApplyTheme(); _app.SaveAndRefreshAll(); }

    private void BtnLangVi_Click(object sender, RoutedEventArgs e) { _app.Settings.Language = UiLanguage.Vietnamese; _app.SaveAndRefreshAll(reloadCollections: true); }
    private void BtnLangEn_Click(object sender, RoutedEventArgs e) { _app.Settings.Language = UiLanguage.English; _app.SaveAndRefreshAll(reloadCollections: true); }

    private async void BtnCheckUpdate_Click(object sender, RoutedEventArgs e)
    {
        BtnCheckUpdate.IsEnabled = false;
        TxtUpdateStatus.Text = "Đang kiểm tra phiên bản mới từ GitHub Releases...";
        try
        {
            var res = await SystemService.CheckForUpdatesAsync(_app.Settings.UpdateManifestUrl);
            TxtUpdateStatus.Text = res.Message;

            if (res.HasUpdate)
            {
                if (!string.IsNullOrWhiteSpace(res.InstallerDownloadUrl))
                {
                    string setupDisplay = string.IsNullOrWhiteSpace(res.InstallerAssetName)
                        ? (Environment.Is64BitProcess ? $"RinKey_Setup_{res.LatestVersion}.exe" : $"RinKey_Setup_{res.LatestVersion}_x86.exe")
                        : res.InstallerAssetName;
                    var ask = MessageBox.Show(
                        $"Đã có bản cập nhật mới: RinKey v{res.LatestVersion} (hiện tại: v{SystemService.CurrentVersion})!\n\nBấm YES để tự động tải và cài đặt {setupDisplay} ngay lập tức.\nBấm NO để mở trang GitHub Releases trên trình duyệt.",
                        "RinKey - Cập nhật tự động",
                        MessageBoxButton.YesNoCancel,
                        MessageBoxImage.Information);

                    if (ask == MessageBoxResult.Yes)
                    {
                        TxtUpdateStatus.Text = $"Đang tải bộ cài đặt RinKey v{res.LatestVersion}...";
                        var (ok, msg) = await SystemService.DownloadAndLaunchInstallerAsync(res.InstallerDownloadUrl, res.LatestVersion, res.SumsDownloadUrl, res.InstallerAssetName);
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
        }
        catch (Exception ex)
        {
            App.LogError("MainWindow.BtnCheckUpdate_Click", ex);
            TxtUpdateStatus.Text = $"Không thể kiểm tra cập nhật lúc này ({ex.Message}).";
        }
        finally
        {
            BtnCheckUpdate.IsEnabled = true;
        }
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
            BtnCopyDonate.Content = "Sao chép STK";
        }
        catch
        {
            MessageBox.Show($"Số tài khoản MB Bank: {SystemService.DonateAccountNumber}", "Donate ủng hộ Cafe");
        }
    }

    // === v2.7.0 Event Handlers ===

    private void BtnEvModeWord_Click(object sender, RoutedEventArgs e) { _app.Settings.EvRestoreMode = EvRestoreMode.Word; _app.SaveAndRefreshAll(); }
    private void BtnEvModeSentence_Click(object sender, RoutedEventArgs e) { _app.Settings.EvRestoreMode = EvRestoreMode.Sentence; _app.SaveAndRefreshAll(); }

    private void TxtRestoreExceptions_LostFocus(object sender, RoutedEventArgs e)
    {
        _app.Settings.RestoreExceptions = TxtRestoreExceptions.Text.Trim();
        _app.SaveAndRefreshAll();
    }

    private void BtnOpenRemoteShortcut_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new RemoteShortcutWindow(_app.Settings) { Owner = this };
        if (dlg.ShowDialog() == true && !string.IsNullOrEmpty(dlg.TextToSend))
        {
            try { Clipboard.SetText(dlg.TextToSend); } catch { }
            MessageBox.Show($"Đã sao chép nội dung gõ tắt từ xa vào Clipboard:\n\n{dlg.TextToSend}\n\nHãy chuyển sang cửa sổ RDP / AnyDesk / UltraViewer và bấm Ctrl+V (hoặc nhấn Ctrl+Shift+M ngay trong cửa sổ từ xa).",
                "RinKey — Gõ tắt từ xa", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void BtnOpenMacroFile_Click(object sender, RoutedEventArgs e)
    {
        MacroEngine.SaveToExternalFile(_app.Settings);
        SystemService.OpenUrl(MacroEngine.GetMacroFilePath());
    }

    private void BtnTrayColor_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string tag && Enum.TryParse<TrayColorPreset>(tag, out var preset))
        {
            _app.Settings.TrayIconPreset = preset;
            _app.Settings.VietnameseIconColorHex = _app.GetPresetVietnameseHex();
            _app.Settings.EnglishIconColorHex = _app.GetPresetEnglishHex();
            _app.RebuildCachedIcons();
            _app.SaveAndRefreshAll();
        }
    }

    private async void RefreshInstalledFontsAsync()
    {
        try
        {
            TxtFontCount.Text = "Đang quét danh sách font trên Windows...";
            var fonts = await System.Threading.Tasks.Task.Run(FontManagerService.EnumerateInstalledFonts);
            _allInstalledFonts = fonts;
            ApplyFontFilter();
        }
        catch (Exception ex)
        {
            TxtFontCount.Text = "⚠ Không thể quét danh sách font: " + ex.Message;
        }
    }

    private void ApplyFontFilter()
    {
        string q = TxtFontSearch?.Text?.Trim() ?? string.Empty;
        var filtered = string.IsNullOrEmpty(q)
            ? _allInstalledFonts
            : _allInstalledFonts.Where(f =>
                f.Family.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                f.EncodingDisplay.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        GridInstalledFonts.ItemsSource = filtered;
        TxtFontCount.Text = $"Hiển thị {filtered.Count}/{_allInstalledFonts.Count} font đã cài trên Windows";
    }

    private void TxtFontSearch_TextChanged(object sender, TextChangedEventArgs e) => ApplyFontFilter();
    private void BtnRefreshFonts_Click(object sender, RoutedEventArgs e) => RefreshInstalledFontsAsync();

    private async void BtnCleanTempCache_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (TxtCleanCacheStatus != null)
                TxtCleanCacheStatus.Text = "Đang quét và dọn bộ nhớ đệm bản cũ trên ổ C...";
            var (removed, freedBytes) = await System.Threading.Tasks.Task.Run(() => SystemService.CleanStaleTempCache(silentAutoRun: false));
            double mb = freedBytes / (1024.0 * 1024.0);
            string summary = removed > 0
                ? $"✓ Đã dọn sạch {removed} mục tạm, giải phóng {mb:F1} MB dung lượng ổ C!"
                : "✓ Ổ đĩa C đã sạch — không có tệp tạm phiên bản cũ nào tồn đọng.";
            if (TxtCleanCacheStatus != null)
                TxtCleanCacheStatus.Text = summary;
            _app.ShowBalloon("RinKey — Dọn ổ C", summary);
        }
        catch (Exception ex)
        {
            if (TxtCleanCacheStatus != null)
                TxtCleanCacheStatus.Text = "⚠ Không thể dọn tệp tạm: " + ex.Message;
        }
    }

    private void BtnInstallLocalFonts_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Chọn các tệp Font (.ttf, .otf, .ttc) cần cài đặt",
            Filter = "Font files (*.ttf;*.otf;*.ttc)|*.ttf;*.otf;*.ttc",
            Multiselect = true
        };
        if (dlg.ShowDialog() != true) return;
        int okCount = 0;
        var errs = new List<string>();
        foreach (string file in dlg.FileNames)
        {
            var (ok, msg) = FontManagerService.InstallFontFile(file);
            if (ok) okCount++; else errs.Add(msg);
        }
        RefreshInstalledFontsAsync();
        string summary = $"Đã cài đặt thành công {okCount}/{dlg.FileNames.Length} font.";
        if (errs.Count > 0) summary += "\n\nLỗi:\n• " + string.Join("\n• ", errs.Take(5));
        MessageBox.Show(summary, "RinKey — Cài đặt Font", MessageBoxButton.OK, errs.Count == 0 ? MessageBoxImage.Information : MessageBoxImage.Warning);
    }

    private void BtnUninstallFont_Click(object sender, RoutedEventArgs e)
    {
        if (GridInstalledFonts.SelectedItem is not InstalledFontItem item)
        {
            MessageBox.Show("Hãy chọn 1 font trong danh sách để gỡ bỏ.", "RinKey — Quản lý Font", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (item.IsProtected)
        {
            MessageBox.Show($"Font '{item.Family}' là font hệ thống quan trọng của Windows nên được bảo vệ không cho gỡ bỏ!", "RinKey — Bảo vệ Font hệ thống", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (MessageBox.Show($"Bạn có chắc muốn gỡ bỏ font '{item.Family}' khỏi máy?", "Xác nhận gỡ Font", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;
        var (ok, msg) = FontManagerService.UninstallFont(item);
        MessageBox.Show(msg, "RinKey — Quản lý Font", MessageBoxButton.OK, ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
        if (ok) RefreshInstalledFontsAsync();
    }

    private async void BtnDownloadGoogleFont_Click(object sender, RoutedEventArgs e)
    {
        if (CmbGoogleFonts.SelectedItem is not GoogleFontItem font) return;
        BtnDownloadGoogleFont.IsEnabled = false;
        TxtGoogleFontStatus.Text = $"Đang tải và cài đặt font '{font.Family}'...";
        try
        {
            var (ok, msg) = await FontManagerService.DownloadAndInstallGoogleFontAsync(font);
            TxtGoogleFontStatus.Text = msg;
            if (ok) RefreshInstalledFontsAsync();
        }
        catch (Exception ex)
        {
            App.LogError("MainWindow.BtnDownloadGoogleFont_Click", ex);
            TxtGoogleFontStatus.Text = $"Lỗi tải font '{font.Family}': {ex.Message}";
        }
        finally
        {
            BtnDownloadGoogleFont.IsEnabled = true;
        }
    }

    private void RefreshPhrasesList()
    {
        _allPhrases = PhraseDictionaryEngine.GetRulesSnapshot();
        ApplyPhraseFilter();
    }

    private void ApplyPhraseFilter()
    {
        string q = TxtPhraseSearch?.Text?.Trim() ?? string.Empty;
        var filtered = string.IsNullOrEmpty(q)
            ? _allPhrases
            : _allPhrases.Where(p =>
                p.Wrong.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                p.Right.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        GridPhrases.ItemsSource = filtered;
        TxtPhraseCount.Text = $"Hiển thị {filtered.Count}/{_allPhrases.Count} quy tắc cụm từ (tệp: {PhraseDictionaryEngine.GetDictionaryFilePath()})";
    }

    private void TxtPhraseSearch_TextChanged(object sender, TextChangedEventArgs e) => ApplyPhraseFilter();

    private void GridPhrases_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (GridPhrases.SelectedItem is PhraseRuleEntry entry) { TxtPhraseWrong.Text = entry.Wrong; TxtPhraseRight.Text = entry.Right; }
    }

    private void BtnAddPhrase_Click(object sender, RoutedEventArgs e)
    {
        string w = TxtPhraseWrong.Text.Trim(), r = TxtPhraseRight.Text.Trim();
        if (string.IsNullOrEmpty(w) || string.IsNullOrEmpty(r)) return;
        PhraseDictionaryEngine.AddOrUpdateRule(w, r);
        TxtPhraseWrong.Clear(); TxtPhraseRight.Clear();
        RefreshPhrasesList();
    }

    private void BtnDeletePhrase_Click(object sender, RoutedEventArgs e)
    {
        string w = TxtPhraseWrong.Text.Trim();
        if (string.IsNullOrEmpty(w) && GridPhrases.SelectedItem is PhraseRuleEntry sel) w = sel.Wrong;
        if (string.IsNullOrEmpty(w)) return;
        PhraseDictionaryEngine.RemoveRule(w);
        TxtPhraseWrong.Clear(); TxtPhraseRight.Clear();
        RefreshPhrasesList();
    }

    private void BtnOpenPhraseDialog_Click(object sender, RoutedEventArgs e)
    {
        _app.ShowPhraseDictionaryDialog(this);
        RefreshPhrasesList();
    }

    private void BtnOpenPhraseFile_Click(object sender, RoutedEventArgs e) { PhraseDictionaryEngine.EnsureLoaded(); SystemService.OpenUrl(PhraseDictionaryEngine.GetDictionaryFilePath()); }
    private void BtnReloadPhraseFile_Click(object sender, RoutedEventArgs e) { PhraseDictionaryEngine.ReloadFromFile(); RefreshPhrasesList(); }

    private void BtnResetPhrases_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show("Khôi phục lại 201 mẫu cụm từ mặc định ban đầu?", "RinKey — Từ điển cụm từ", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        PhraseDictionaryEngine.ResetToDefaults();
        RefreshPhrasesList();
    }
}
