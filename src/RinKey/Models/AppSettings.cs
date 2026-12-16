using System;
using System.Collections.Generic;

namespace RinKey.Models;

public enum InputMethodType
{
    Telex = 0,
    Vni = 1,
    Viqr = 2,
    SimpleTelex1 = 3,
    SimpleTelex2 = 4,
    TelexVni = 5,
    Custom = 6
}

public enum CharacterEncodingType
{
    Unicode = 0,
    VniWindows = 1,
    Tcvn3Abc = 2,
    Viqr = 3,
    Utf8Literal = 4,
    UnicodeCompound = 5,
    Cp1258 = 6,
    NcrDecimal = 7,
    NcrHex = 8,
    Viscii = 9,
    Vps = 10,
    BkHcm2 = 11,
    BkHcm1 = 12,
    VietwareX = 13,
    VietwareF = 14,
    XUtf8 = 15,
    UnicodeCString = 16,
    Vnu = 17
}

public enum EngineMechanism
{
    Hook = 0,
    Ime = 1
}

public enum AppThemeMode
{
    System = 0,
    Light = 1,
    Dark = 2
}

public enum UiLanguage
{
    Vietnamese = 0,
    English = 1
}

public enum AppRuleAction
{
    ExcludeVietnamese = 0,
    ForceVietnamese = 1,
    ForceEnglish = 2,
    UseCustomEncoding = 3,
    UseImeMode = 4,
    UseHookMode = 5,
    UseClipboardMode = 6
}

public enum CadPresetMode
{
    FontAwareAuto = 0,       // Tự động nhận diện Font đang gõ trong CAD / MicroStation V7 / V8 / V8i / CE
    MicroStationV7Tcvn3 = 1, // MicroStation V7 / SE (TCVN3 trực tiếp siêu mượt)
    MicroStationV8Tcvn3 = 6, // MicroStation V8 / V8 2004 / XM (Bản vẽ DGN V8 — TCVN3 / Smart V8 Word Processor)
    MicroStationV8iAuto = 2, // MicroStation V8i / CE (Auto TCVN3 / Unicode)
    AutoCadTcvn3 = 3,        // AutoCAD font .Vn / SHX TCVN3
    AutoCadVni = 4,          // AutoCAD font VNI- / SHX VNI
    AutoCadUnicode = 5       // AutoCAD font Unicode (Arial / Times / ISOCP)
}

public enum EvRestoreMode
{
    Word = 0,
    Sentence = 1
}

public enum TrayColorPreset
{
    Green = 0,
    Blue = 1,
    Red = 2
}

public class PhraseRuleEntry
{
    public string Wrong { get; set; } = string.Empty;
    public string Right { get; set; } = string.Empty;
    public bool Enabled { get; set; } = true;
}

public class CadSettings
{
    public bool Enabled { get; set; } = true;
    public bool AutoDetectFontEncoding { get; set; } = true;
    public bool AutoSyncDrawingEncoding { get; set; } = true;
    public bool AutoPromptMissingFonts { get; set; } = true;
    public bool DisableClipboardForTcvn3 { get; set; } = true;
    public bool SmartMicroStationAndAutoCad { get; set; } = true;
    public bool AlwaysUseClipboardAllApps { get; set; } = false;
    public int ClipboardPasteDelayMs { get; set; } = 15;
    public CharacterEncodingType FallbackEncoding { get; set; } = CharacterEncodingType.Tcvn3Abc;
    public CadPresetMode ActivePreset { get; set; } = CadPresetMode.FontAwareAuto;
    public string CadProcessNames { get; set; } = "ustation, microstation, bentley, acad, autocad, cadas, gcadas, famis, vlis, kland, mapedit, vietas, bricscad, zwcad, gstarcad, civil3d, revit, qgis";
    public string CustomTcvn3FontPatterns { get; set; } = ".vn, tcvn, abc, vnsimli, vntxt, vnromans, vnsimple, vnstyle, vn-time, vntime, vnarial, vnheli, vnavant, vncad, pecc3vn, font 10, font 11, font 12";
    public string CustomVniFontPatterns { get; set; } = "vni-, vni_, vni , vniromans, vnitxt, vnitime, vniheli, 1vni, 2vni, vn_vni";
}

public class MacroEntry
{
    public string Trigger { get; set; } = string.Empty;
    public string Replacement { get; set; } = string.Empty;
    public bool Enabled { get; set; } = true;
}

public class AppRule
{
    public string ProcessName { get; set; } = string.Empty;
    public string WindowTitleFilter { get; set; } = string.Empty;
    public AppRuleAction Action { get; set; } = AppRuleAction.ExcludeVietnamese;
    public CharacterEncodingType? CustomEncoding { get; set; }
    public bool Enabled { get; set; } = true;

    [System.Text.Json.Serialization.JsonIgnore]
    public string ActionDisplay => Action switch
    {
        AppRuleAction.ExcludeVietnamese => "🚫 Loại trừ (Tắt Vie)",
        AppRuleAction.ForceVietnamese => "✅ Luôn bật Vie",
        AppRuleAction.ForceEnglish => "🔤 Luôn dùng Eng",
        AppRuleAction.UseCustomEncoding => "🔣 Dùng bảng mã riêng",
        AppRuleAction.UseImeMode => "⌨ Chế độ IME",
        AppRuleAction.UseHookMode => "⚡ Chế độ Hook",
        AppRuleAction.UseClipboardMode => "📋 Nhập qua Clipboard",
        _ => Action.ToString()
    };

    [System.Text.Json.Serialization.JsonIgnore]
    public string CustomEncodingDisplay => CustomEncoding.HasValue
        ? Core.EncodingConverter.GetEncodingDisplayName(CustomEncoding.Value)
        : "Theo mặc định";
}

public class CustomKeyMap
{
    private char _horn = 'w';
    private char _breve = 'w';
    private bool _hornSet;
    private bool _breveSet;

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public char BreveHorn
    {
        get => '\0';
        set
        {
            if (value != '\0')
            {
                if (!_hornSet) _horn = value;
                if (!_breveSet) _breve = value;
            }
        }
    }

    public char Acute { get; set; } = 's';      // Sắc
    public char Grave { get; set; } = 'f';      // Huyền
    public char HookAbove { get; set; } = 'r';  // Hỏi
    public char Tilde { get; set; } = 'x';      // Ngã
    public char DotBelow { get; set; } = 'j';   // Nặng
    public char RemoveTone { get; set; } = 'z'; // Xóa dấu
    public char CircumflexA { get; set; } = 'a';
    public char CircumflexE { get; set; } = 'e';
    public char CircumflexO { get; set; } = 'o';
    public char Horn
    {
        get => _horn;
        set { _horn = value == '\0' ? 'w' : value; _hornSet = true; }
    }
    public char Breve
    {
        get => _breve;
        set { _breve = value == '\0' ? 'w' : value; _breveSet = true; }
    }
    public char StrokeD { get; set; } = 'd';
}

public class HotkeyBinding
{
    public bool Ctrl { get; set; }
    public bool Shift { get; set; }
    public bool Alt { get; set; }
    public bool Win { get; set; }
    public int VirtualKey { get; set; }

    public bool HasAnyModifier => Ctrl || Shift || Alt || Win;
    public string KeyOnlyDisplay() => VirtualKey == 0 ? "Không" : VkToName(VirtualKey);

    public string ToDisplayString()
    {
        var parts = new List<string>();
        if (Ctrl) parts.Add("Ctrl");
        if (Shift) parts.Add("Shift");
        if (Alt) parts.Add("Alt");
        if (Win) parts.Add("Win");
        if (VirtualKey > 0) parts.Add(VkToName(VirtualKey));
        return parts.Count > 0 ? string.Join(" + ", parts) : "Không";
    }

    public static string VkToName(int vk)
    {
        if (vk == 0) return "Không";
        if (vk >= 0x30 && vk <= 0x39) return ((char)vk).ToString();
        if (vk >= 0x41 && vk <= 0x5A) return ((char)vk).ToString();
        if (vk >= 0x70 && vk <= 0x7B) return $"F{vk - 0x6F}";
        return vk switch
        {
            0x20 => "SPACE",
            0xC0 => "`",
            0xBD => "-",
            0xBB => "=",
            0xDB => "[",
            0xDD => "]",
            0xDC => "\\",
            0xBA => ";",
            0xDE => "'",
            0xBC => ",",
            0xBE => ".",
            0xBF => "/",
            0x09 => "TAB",
            0x1B => "ESC",
            _ => $"VK_{vk:X2}"
        };
    }
}

public class FunctionHotkeysConfig
{
    public bool ModCtrl { get; set; } = true;
    public bool ModShift { get; set; } = true;
    public bool ModAlt { get; set; } = true;
    public bool ModWin { get; set; } = false;

    public bool EnableF1Vietnamese { get; set; } = true;
    public bool EnableF2English { get; set; } = true;
    public bool EnableF3Unicode { get; set; } = true;
    public bool EnableF4QuickEncoding { get; set; } = true;
    public CharacterEncodingType F4Encoding { get; set; } = CharacterEncodingType.Tcvn3Abc;
    public bool EnableF5Settings { get; set; } = true;
    public bool EnableF6ConverterTool { get; set; } = true;
    public bool EnableF7ConvertClipboard { get; set; } = true;
    public bool EnableF8MacroTable { get; set; } = true;
    public bool EnableF9ToggleMacro { get; set; } = true;
    public bool EnableF11ToggleSpecialApps { get; set; } = true;
    public bool EnableF12SpaceReset { get; set; } = true;

    public string FormatModifierPrefix()
    {
        var parts = new List<string>();
        if (ModCtrl) parts.Add("Ctrl");
        if (ModShift) parts.Add("Shift");
        if (ModAlt) parts.Add("Alt");
        if (ModWin) parts.Add("Win");
        return parts.Count > 0 ? string.Join(" + ", parts) : "Ctrl + Shift + Alt";
    }
}

public class AppSettings
{
    public bool VietnameseEnabled { get; set; } = true;
    public InputMethodType InputMethod { get; set; } = InputMethodType.Telex;
    public CharacterEncodingType Encoding { get; set; } = CharacterEncodingType.Unicode;
    public EngineMechanism Mechanism { get; set; } = EngineMechanism.Hook;

    public bool SpellCheck { get; set; } = true;
    public bool ModernTonePlacement { get; set; } = true;
    public bool FreeTonePlacement { get; set; } = true;
    public bool RetroactiveAccenting { get; set; } = true;
    public bool RestoreWrongSpelling { get; set; } = true;
    public bool RestoreOnEnter { get; set; } = true;
    public bool AutoCapitalizeSentence { get; set; } = false;
    public bool AllowTypingWithOtherLayouts { get; set; } = true;
    public bool FixBrowserAutocomplete { get; set; } = true;
    public bool FixExcelAndSheets { get; set; } = true;
    public bool FixVsCodeAndElectron { get; set; } = true;
    public bool UseClipboardFallbackForComplexApps { get; set; } = false;
    public bool PreserveWordRtfFormatting { get; set; } = true;

    public bool MacroEnabled { get; set; } = false;
    public bool AllowMacroWhenVietnameseOff { get; set; } = false;
    public bool MacroTriggerOnTab { get; set; } = true;
    public bool MacroTriggerOnEnter { get; set; } = false;
    public List<MacroEntry> Macros { get; set; } = new()
    {
        new MacroEntry { Trigger = "vn", Replacement = "Việt Nam", Enabled = true },
        new MacroEntry { Trigger = "dn", Replacement = "TP. Đồng Nai", Enabled = true },
        new MacroEntry { Trigger = "rk", Replacement = "RinKey - Phần mềm gõ Tiếng Việt trên Windows", Enabled = true }
    };

    public bool AutoRememberPerAppState { get; set; } = false;
    public bool UseImeForMetroApps { get; set; } = false;
    public bool UseImeForBrowsers { get; set; } = false;
    public bool GameModeEnabled { get; set; } = true;
    public bool SpecialAppRulesEnabled { get; set; } = true;
    public bool AutoSwitchEncodingPerApp { get; set; } = true;

    // Dedicated CAD / MicroStation Font-Aware Engine settings
    public CadSettings Cad { get; set; } = new();

    public List<AppRule> AppRules { get; set; } = new()
    {
        new AppRule { ProcessName = "TslGame.exe", Action = AppRuleAction.ExcludeVietnamese, Enabled = true },
        new AppRule { ProcessName = "GameApp.exe", Action = AppRuleAction.ExcludeVietnamese, Enabled = true },
        new AppRule { ProcessName = "Photoshop.exe", Action = AppRuleAction.ForceEnglish, Enabled = false }
    };
    public Dictionary<string, bool> RememberedAppStates { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public CustomKeyMap CustomKeys { get; set; } = new();

    public HotkeyBinding ToggleEvHotkey { get; set; } = new() { Ctrl = true, Shift = true, VirtualKey = 0 };
    public HotkeyBinding EvRestoreHotkey { get; set; } = new() { Alt = true, VirtualKey = 0x5A };
    public HotkeyBinding RestoreWordHotkey { get; set; } = new() { Ctrl = true, Shift = true, VirtualKey = 0x20 };
    public HotkeyBinding ToggleMechanismHotkey { get; set; } = new() { Shift = true, Alt = true, VirtualKey = 0 };
    public FunctionHotkeysConfig FunctionHotkeys { get; set; } = new();

    public bool RunAsAdmin { get; set; } = false;
    public bool StartWithWindows { get; set; } = false;
    public bool ShowWindowOnStartup { get; set; } = true;
    public bool UseModernGui { get; set; } = true;
    public UiLanguage Language { get; set; } = UiLanguage.Vietnamese;
    public AppThemeMode ThemeMode { get; set; } = AppThemeMode.Dark;
    public bool PlaySwitchSound { get; set; } = true;
    public string VietnameseIconColorHex { get; set; } = "#10B981";
    public string EnglishIconColorHex { get; set; } = "#EF4444";
    public string UpdateManifestUrl { get; set; } = "https://api.github.com/repos/RinPT95/RinKey/releases/latest";

    public CharacterEncodingType ConvertSourceEncoding { get; set; } = CharacterEncodingType.Tcvn3Abc;
    public CharacterEncodingType ConvertTargetEncoding { get; set; } = CharacterEncodingType.Unicode;

    // === v2.7.0..v2.8.3 Capabilities ===
    public bool EnableBracketShortcut { get; set; } = true;
    public bool DisableInPasswordFields { get; set; } = true;
    public string RestoreExceptions { get; set; } = string.Empty;
    public bool RestoreOnEvSwitch { get; set; } = true;
    public EvRestoreMode EvRestoreMode { get; set; } = EvRestoreMode.Word;
    public bool SpellUnderlineEnabled { get; set; } = true;
    public bool SpellUnderlineInOffice { get; set; } = false;
    public bool PhraseCheckEnabled { get; set; } = true;
    public HotkeyBinding PhraseFixHotkey { get; set; } = new() { Ctrl = true, VirtualKey = 0x20 };
    public bool ConvertAutoDetectSource { get; set; } = true;
    public bool ConvertRenameFonts { get; set; } = true;
    public bool ConvertRemoveDiacritics { get; set; } = false;
    public HotkeyBinding ConvertSelectionHotkey { get; set; } = new() { Ctrl = true, Shift = true, VirtualKey = 0x78 };
    public bool RemoteShortcutEnabled { get; set; } = true;
    public bool RemoteShortcutUseClipboard { get; set; } = true;
    public HotkeyBinding RemoteShortcutHotkey { get; set; } = new() { Ctrl = true, Shift = true, VirtualKey = 0x4D };
    public string RemoteAppProcesses { get; set; } = "mstsc.exe, ultraviewer_desktop.exe, ultraviewer.exe, anydesk.exe, teamviewer.exe, rustdesk.exe, vncviewer.exe, msrdc.exe";
    public bool AutoDetectOfficeFont { get; set; } = true;
    public TrayColorPreset TrayIconPreset { get; set; } = TrayColorPreset.Green;
    public bool LeftClickTrayOpensFlyout { get; set; } = true;
}
