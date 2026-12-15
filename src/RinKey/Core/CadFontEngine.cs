using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Windows.Automation;
using RinKey.Interop;
using RinKey.Models;
using RinKey.Services;

namespace RinKey.Core;

public readonly struct CadDetectionResult
{
    public readonly bool IsCadProcess;
    public readonly string ProcessName;
    public readonly string DetectedFontName;
    public readonly CharacterEncodingType ResolvedEncoding;
    public readonly bool PreferClipboardPaste;
    public readonly string StatusSummary;

    public CadDetectionResult(
        bool isCadProcess,
        string processName,
        string detectedFontName,
        CharacterEncodingType resolvedEncoding,
        bool preferClipboardPaste,
        string statusSummary)
    {
        IsCadProcess = isCadProcess;
        ProcessName = processName;
        DetectedFontName = detectedFontName;
        ResolvedEncoding = resolvedEncoding;
        PreferClipboardPaste = preferClipboardPaste;
        StatusSummary = statusSummary;
    }
}

public static class CadFontEngine
{
    private static readonly string[] KnownUnicodeFonts =
    {
        "arial", "times new roman", "tahoma", "segoe ui", "calibri", "cambria", "verdana",
        "consolas", "consola", "roboto", "inter", "aptos", "be vietnam", "source sans",
        "open sans", "montserrat", "nunito", "quicksand", "mulish", "lexend", "lora", "noto",
        "isocp", "isocp2", "isocp3", "isocpeur", "isoct", "isoct2", "isoct3",
        "romans", "romand", "romanc", "romant", "simplex", "complex",
        "gothice", "monotxt", "txt", "txt.shx", "uvn", "utm", "unicode", "courier new", "engineering"
    };

    private static readonly string[] BuiltInVniDosPrefixes =
    {
        "vni-", "vni_", "vni ", "1vni", "2vni", "vn_vni", "vniromans", "vnitxt", "vnitime", "vniheli",
        "vtimes", "vhelve", "vhelvc", "vavo", "vaptim", "vbodon", "vbookm", "vcent", "vcouri",
        "vgaram", "vpalab", "vpalat", "vswis", "vuniver", "vnaround"
    };

    private static readonly string[] BuiltInTcvn3Prefixes =
    {
        ".vn", "tcvn", "abcrom", "pecc3vn", "romancvn", "romandvn", "romansvn", "3chvnr", "bkvnrom",
        "vntime", "vnaria", "vnantiq", "vnavan", "vnblack", "vncent", "vncour", "vnhelv", "vnlucida",
        "vnuniv", "vnsimli", "vnsimple", "vntxt", "vnromans", "vn-abc", "vnabc", "vnstyle", "vn-time",
        "vhantiq", "vharia", "vhavan", "vhblack", "vhcent", "vhcour", "vhhels", "vhtime", "vhuniv",
        "vhbodo", "vhcoop", "vhfree", "vhgoth", "vhlincol", "vhmemo", "vhpark", "vhpres", "vhrevu",
        "vhsouth", "vhtekn", "vhvogu"
    };

    // Classic MicroStation V7 / SE / V8 RSC Vietnamese TCVN3 font IDs (101–125)
    private static readonly HashSet<string> MicroStationTcvnFontNumbers = new(StringComparer.OrdinalIgnoreCase)
    {
        "101", "102", "103", "104", "105", "106", "107", "108", "109", "110",
        "111", "112", "113", "114", "115", "116", "117", "118", "119", "120",
        "121", "122", "123", "124", "125",
        "font 101", "font 102", "font 103", "font 104", "font 105",
        "font 106", "font 107", "font 108", "font 109", "font 110", "font 111", "font 112", "font 115"
    };

    private static readonly char[] TokenSeparators = { ',', ';', '\n', '\r' };

    // Cached pre-parsed token arrays (eliminates 360+ Split/ToLower allocations every 450ms CAD poll!)
    private static string _cachedProcRaw = string.Empty;
    private static string[] _cachedProcTokens = Array.Empty<string>();

    private static string _cachedVniRaw = string.Empty;
    private static string[] _cachedVniTokens = Array.Empty<string>();

    private static string _cachedTcvnRaw = string.Empty;
    private static string[] _cachedTcvnTokens = Array.Empty<string>();

    private static string[] GetProcessTokens(string raw)
    {
        if (ReferenceEquals(raw, _cachedProcRaw) || string.Equals(raw, _cachedProcRaw, StringComparison.Ordinal))
            return _cachedProcTokens;

        var parts = raw.Split(TokenSeparators, StringSplitOptions.RemoveEmptyEntries);
        var list = new List<string>(parts.Length);
        for (int i = 0; i < parts.Length; i++)
        {
            string tok = parts[i].Trim();
            if (tok.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                tok = tok.Substring(0, tok.Length - 4);
            if (tok.Length > 0) list.Add(tok);
        }
        _cachedProcTokens = list.ToArray();
        _cachedProcRaw = raw;
        return _cachedProcTokens;
    }

    private static string[] GetFontTokens(string raw, ref string cachedRaw, ref string[] cachedArr)
    {
        if (ReferenceEquals(raw, cachedRaw) || string.Equals(raw, cachedRaw, StringComparison.Ordinal))
            return cachedArr;

        var parts = raw.Split(TokenSeparators, StringSplitOptions.RemoveEmptyEntries);
        var list = new List<string>(parts.Length);
        for (int i = 0; i < parts.Length; i++)
        {
            string tok = parts[i].Trim().ToLowerInvariant();
            if (tok.Length > 0) list.Add(tok);
        }
        cachedArr = list.ToArray();
        cachedRaw = raw;
        return cachedArr;
    }

    public static bool IsCadProcess(string processName, CadSettings cad)
    {
        if (!cad.Enabled || string.IsNullOrWhiteSpace(processName)) return false;
        ReadOnlySpan<char> procSpan = processName.AsSpan();
        if (procSpan.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            procSpan = procSpan.Slice(0, procSpan.Length - 4);

        string[] tokens = GetProcessTokens(cad.CadProcessNames ?? string.Empty);
        for (int i = 0; i < tokens.Length; i++)
        {
            if (procSpan.Contains(tokens[i].AsSpan(), StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public static bool IsMicroStation(string processName) =>
        processName.Contains("ustation", StringComparison.OrdinalIgnoreCase) ||
        processName.Contains("microstation", StringComparison.OrdinalIgnoreCase) ||
        processName.Contains("bentley", StringComparison.OrdinalIgnoreCase) ||
        processName.Contains("famis", StringComparison.OrdinalIgnoreCase) ||
        processName.Contains("cadas", StringComparison.OrdinalIgnoreCase) ||
        processName.Contains("gcadas", StringComparison.OrdinalIgnoreCase) ||
        processName.Contains("vlis", StringComparison.OrdinalIgnoreCase) ||
        processName.Contains("kland", StringComparison.OrdinalIgnoreCase) ||
        processName.Contains("mapedit", StringComparison.OrdinalIgnoreCase) ||
        processName.Contains("vietas", StringComparison.OrdinalIgnoreCase);

    public static bool IsAutoCad(string processName) =>
        processName.Contains("acad", StringComparison.OrdinalIgnoreCase) ||
        processName.Contains("autocad", StringComparison.OrdinalIgnoreCase) ||
        processName.Contains("bricscad", StringComparison.OrdinalIgnoreCase) ||
        processName.Contains("zwcad", StringComparison.OrdinalIgnoreCase) ||
        processName.Contains("gstarcad", StringComparison.OrdinalIgnoreCase) ||
        processName.Contains("gcad", StringComparison.OrdinalIgnoreCase) ||
        processName.Contains("civil", StringComparison.OrdinalIgnoreCase);

    public static string DetectMicroStationEdition(string processName, string windowTitle)
    {
        if (!IsMicroStation(processName)) return string.Empty;
        if (windowTitle.Contains("V8i", StringComparison.OrdinalIgnoreCase)) return "MicroStation V8i";
        if (windowTitle.Contains("CONNECT", StringComparison.OrdinalIgnoreCase)) return "MicroStation CE";
        if (windowTitle.Contains("V8 XM", StringComparison.OrdinalIgnoreCase)) return "MicroStation V8 XM";
        if (windowTitle.Contains("V8 2004", StringComparison.OrdinalIgnoreCase) ||
            windowTitle.Contains("V8", StringComparison.OrdinalIgnoreCase) ||
            windowTitle.Contains("[V8]", StringComparison.OrdinalIgnoreCase))
            return "MicroStation V8";
        if (windowTitle.Contains("SE", StringComparison.OrdinalIgnoreCase) ||
            windowTitle.Contains("V7", StringComparison.OrdinalIgnoreCase))
            return "MicroStation V7/SE";
        return "MicroStation";
    }

    public static CharacterEncodingType? ClassifyFontName(string candidate, CadSettings cad)
    {
        if (string.IsNullOrWhiteSpace(candidate)) return null;
        string trimmed = candidate.Trim();
        if (trimmed.Contains('\\') || trimmed.Contains('/'))
            trimmed = System.IO.Path.GetFileName(trimmed);
        if (trimmed.Length < 2 || trimmed.Length > 60) return null;

        string lower = trimmed.ToLowerInvariant();
        string stem = lower;
        if (stem.EndsWith(".shx", StringComparison.Ordinal) ||
            stem.EndsWith(".ttf", StringComparison.Ordinal) ||
            stem.EndsWith(".otf", StringComparison.Ordinal) ||
            stem.EndsWith(".ttc", StringComparison.Ordinal) ||
            stem.EndsWith(".rsc", StringComparison.Ordinal))
        {
            stem = stem.Substring(0, stem.Length - 4);
        }

        // 0. Bách Khoa TP.HCM 1 & 2 CAD / Windows fonts (must check BEFORE generic "vn..." TCVN3!)
        if (stem.StartsWith("bk_hcm1", StringComparison.Ordinal) || stem.StartsWith("bkhcm1", StringComparison.Ordinal))
            return CharacterEncodingType.BkHcm1;
        if (stem.StartsWith("bk_hcm2", StringComparison.Ordinal) || stem.StartsWith("bkhcm2", StringComparison.Ordinal))
            return CharacterEncodingType.BkHcm2;

        // 1. VNI patterns & 8.3 DOS VNI filenames (vtimesn.ttf, VHELVEN.TTF, VAVON.TTF, 1vni.shx, vnaround.ttf...)
        for (int i = 0; i < BuiltInVniDosPrefixes.Length; i++)
        {
            if (stem.StartsWith(BuiltInVniDosPrefixes[i], StringComparison.Ordinal))
                return CharacterEncodingType.VniWindows;
        }

        string[] vniTokens = GetFontTokens(cad.CustomVniFontPatterns ?? string.Empty, ref _cachedVniRaw, ref _cachedVniTokens);
        for (int i = 0; i < vniTokens.Length; i++)
        {
            if (lower.Contains(vniTokens[i], StringComparison.Ordinal))
                return CharacterEncodingType.VniWindows;
        }

        // 2. TCVN3 (ABC / .Vn* / 8.3 VHTIME.TTF / SHX TCVN3 / MicroStation V7 & V8 RSC font numbers 101-125)
        if (trimmed.StartsWith(".Vn", StringComparison.OrdinalIgnoreCase) ||
            MicroStationTcvnFontNumbers.Contains(trimmed) ||
            MicroStationTcvnFontNumbers.Contains(stem))
        {
            return CharacterEncodingType.Tcvn3Abc;
        }

        for (int i = 0; i < BuiltInTcvn3Prefixes.Length; i++)
        {
            if (stem.StartsWith(BuiltInTcvn3Prefixes[i], StringComparison.Ordinal))
                return CharacterEncodingType.Tcvn3Abc;
        }

        string[] tcvnTokens = GetFontTokens(cad.CustomTcvn3FontPatterns ?? string.Empty, ref _cachedTcvnRaw, ref _cachedTcvnTokens);
        for (int i = 0; i < tcvnTokens.Length; i++)
        {
            // Avoid matching "vn_vni" as TCVN3 on older saved settings.json files
            if (tcvnTokens[i] == "vn_vni") continue;
            if (lower.Contains(tcvnTokens[i], StringComparison.Ordinal))
                return CharacterEncodingType.Tcvn3Abc;
        }

        // 3. Standard Unicode / AutoCAD Unicode SHX / MicroStation V8/V8i/CE TrueType fonts
        for (int i = 0; i < KnownUnicodeFonts.Length; i++)
        {
            string kf = KnownUnicodeFonts[i];
            if (stem.Equals(kf, StringComparison.Ordinal) ||
                lower.Equals(kf, StringComparison.Ordinal) ||
                (stem.Length > kf.Length && stem.StartsWith(kf, StringComparison.Ordinal) &&
                 stem[kf.Length] is ' ' or '.' or '-' or '_'))
            {
                return CharacterEncodingType.Unicode;
            }
        }

        return null;
    }

    /// <summary>
    /// Hybrid Win32 + UI Automation + COM + Drawing File Font-Aware Inspector for AutoCAD &amp; MicroStation.
    /// Runs ONLY on background thread when CAD is active — NEVER blocks keyboard hook!
    /// </summary>
    public static CadDetectionResult DetectForWindow(IntPtr hwnd, string processName, CadSettings cad)
    {
        if (!IsCadProcess(processName, cad))
        {
            return new CadDetectionResult(
                false, processName, string.Empty, CharacterEncodingType.Unicode, false,
                "Đang chờ tiến trình AutoCAD / MicroStation (V7 / V8 / V8i / CE)...");
        }

        string winTitle = hwnd != IntPtr.Zero ? NativeMethods.GetWindowTitle(hwnd) : string.Empty;
        string msEdition = DetectMicroStationEdition(processName, winTitle);
        string appLabel = string.IsNullOrEmpty(msEdition) ? processName : $"{msEdition} ({processName})";

        // 1. Dedicated 1-Click Presets
        switch (cad.ActivePreset)
        {
            case CadPresetMode.MicroStationV7Tcvn3:
                return new CadDetectionResult(
                    true, processName, "Preset V7 / SE (.Vn*)", CharacterEncodingType.Tcvn3Abc,
                    preferClipboardPaste: !cad.DisableClipboardForTcvn3,
                    $"✓ {appLabel} · Bản vẽ V7/SE · Bảng mã: TCVN3 (ABC)");

            case CadPresetMode.MicroStationV8Tcvn3:
                if (cad.AutoDetectFontEncoding && TryDetectFontHybrid(hwnd, cad, out string v8Font, out var v8Enc))
                {
                    bool v8Clip = DetermineClipboardUsage(processName, v8Enc, cad, isMicroStationV8: true);
                    return new CadDetectionResult(
                        true, processName, v8Font, v8Enc, v8Clip,
                        $"✓ {appLabel} (Bản vẽ V8) · Font [{v8Font}] → {EncodingConverter.GetEncodingDisplayName(v8Enc)}");
                }
                return new CadDetectionResult(
                    true, processName, "Preset Bản vẽ V8 (TCVN3)", CharacterEncodingType.Tcvn3Abc,
                    preferClipboardPaste: !cad.DisableClipboardForTcvn3,
                    $"✓ {appLabel} · Bản vẽ V8 · Bảng mã: TCVN3 (ABC)");

            case CadPresetMode.AutoCadTcvn3:
                return new CadDetectionResult(
                    true, processName, "Preset AutoCAD TCVN3", CharacterEncodingType.Tcvn3Abc,
                    preferClipboardPaste: !cad.DisableClipboardForTcvn3,
                    $"✓ {appLabel} · AutoCAD TCVN3 · Bảng mã: TCVN3 (ABC)");

            case CadPresetMode.AutoCadVni:
                return new CadDetectionResult(
                    true, processName, "Preset AutoCAD VNI", CharacterEncodingType.VniWindows,
                    preferClipboardPaste: false,
                    $"✓ {appLabel} · AutoCAD VNI · Bảng mã: VNI Windows");

            case CadPresetMode.AutoCadUnicode:
                return new CadDetectionResult(
                    true, processName, "Preset AutoCAD Unicode", CharacterEncodingType.Unicode,
                    preferClipboardPaste: false,
                    $"✓ {appLabel} · AutoCAD Unicode · Bảng mã: Unicode");
        }

        // 2. Font-Aware Auto & MicroStation V8i/CE Auto Detection
        string detectedFont = string.Empty;
        CharacterEncodingType? detectedEnc = null;

        if (cad.AutoDetectFontEncoding && cad.SmartMicroStationAndAutoCad && hwnd != IntPtr.Zero)
        {
            // Priority A: Live MTEXT Editor / Ribbon Font ComboBox currently open in UI
            if (TryDetectFontHybrid(hwnd, cad, out string uiFont, out var uiEnc))
            {
                detectedFont = uiFont;
                detectedEnc = uiEnc;
            }

            // Priority B: Active COM TextStyle (TypeFace / FontFile) if specific (not generic default txt/simplex)
            if (!detectedEnc.HasValue)
            {
                string? comFont = TryQueryFontViaCom(processName);
                string comStem = !string.IsNullOrWhiteSpace(comFont)
                    ? StripKnownFontFileExtension(comFont)
                    : string.Empty;
                bool isGenericDefault = comStem.Equals("txt", StringComparison.OrdinalIgnoreCase) ||
                                        comStem.Equals("simplex", StringComparison.OrdinalIgnoreCase) ||
                                        comStem.Equals("standard", StringComparison.OrdinalIgnoreCase);

                if (!string.IsNullOrWhiteSpace(comFont) && !isGenericDefault)
                {
                    var comEnc = ClassifyFontName(comFont, cad);
                    if (comEnc.HasValue)
                    {
                        detectedFont = comFont;
                        detectedEnc = comEnc.Value;
                    }
                }

                // Priority C: Opened CAD Drawing (.dwg/.dxf/.dgn) dominant Vietnamese font encoding!
                if (!detectedEnc.HasValue && cad.AutoSyncDrawingEncoding &&
                    CadDrawingFontScanner.TryGetCachedWindowEncoding(hwnd, winTitle, out string drawFont, out var drawEnc))
                {
                    detectedFont = drawFont;
                    detectedEnc = drawEnc;
                }

                // Priority D: Generic COM default (txt / simplex) when drawing has no legacy TCVN3/VNI styles
                if (!detectedEnc.HasValue && !string.IsNullOrWhiteSpace(comFont))
                {
                    var fallbackComEnc = ClassifyFontName(comFont, cad);
                    if (fallbackComEnc.HasValue)
                    {
                        detectedFont = comFont;
                        detectedEnc = fallbackComEnc.Value;
                    }
                }
            }
        }

        CharacterEncodingType finalEnc = detectedEnc ?? cad.FallbackEncoding;
        bool isV8 = msEdition.Contains("V8", StringComparison.OrdinalIgnoreCase) || msEdition.Contains("CE", StringComparison.OrdinalIgnoreCase);
        bool useClipboard = DetermineClipboardUsage(processName, finalEnc, cad, isMicroStationV8: isV8);

        string status = detectedEnc.HasValue
            ? $"✓ {appLabel} · Font [{detectedFont}] → {EncodingConverter.GetEncodingDisplayName(finalEnc)}"
            : $"✓ {appLabel} · Bảng mã dự phòng → {EncodingConverter.GetEncodingDisplayName(finalEnc)}";

        return new CadDetectionResult(true, processName, detectedFont, finalEnc, useClipboard, status);
    }

    private static bool TryDetectFontHybrid(IntPtr hwnd, CadSettings cad, out string fontName, out CharacterEncodingType encoding)
    {
        fontName = string.Empty;
        encoding = cad.FallbackEncoding;
        if (hwnd == IntPtr.Zero) return false;

        uint tid = NativeMethods.GetWindowThreadProcessId(hwnd, out _);
        var candidateWindows = new List<IntPtr>(10) { hwnd };

        if (tid != 0)
        {
            NativeMethods.EnumThreadWindows(tid, (w, _) =>
            {
                if (w != hwnd && NativeMethods.IsWindowVisible(w))
                {
                    string title = NativeMethods.GetWindowTitle(w);
                    if (title.Contains("Text Editor", StringComparison.OrdinalIgnoreCase) ||
                        title.Contains("Word Processor", StringComparison.OrdinalIgnoreCase) ||
                        title.Contains("Edit Text", StringComparison.OrdinalIgnoreCase) ||
                        title.Contains("Place Text", StringComparison.OrdinalIgnoreCase) ||
                        title.Contains("Font", StringComparison.OrdinalIgnoreCase) ||
                        title.Contains("MText", StringComparison.OrdinalIgnoreCase))
                    {
                        candidateWindows.Insert(0, w);
                    }
                    else if (candidateWindows.Count < 10)
                    {
                        candidateWindows.Add(w);
                    }
                }
                return true;
            }, IntPtr.Zero);
        }

        foreach (IntPtr rootWin in candidateWindows)
        {
            if (TryScanWindowWin32(rootWin, cad, out fontName, out encoding))
                return true;
        }

        if (TryScanWindowUia(candidateWindows[0], cad, out fontName, out encoding))
            return true;

        return false;
    }

    private static bool TryScanWindowWin32(IntPtr rootWin, CadSettings cad, out string fontName, out CharacterEncodingType encoding)
    {
        fontName = string.Empty;
        encoding = cad.FallbackEncoding;
        string foundFont = string.Empty;
        CharacterEncodingType? foundEnc = null;
        int inspected = 0;

        NativeMethods.EnumChildWindows(rootWin, (child, _) =>
        {
            if (inspected++ > 180) return false;
            if (!NativeMethods.IsWindowVisible(child)) return true;

            string cls = NativeMethods.GetWindowClass(child);
            bool isFontHost =
                cls.Contains("ComboBox", StringComparison.OrdinalIgnoreCase) ||
                cls.Equals("Edit", StringComparison.OrdinalIgnoreCase) ||
                cls.Contains("AfxWnd", StringComparison.OrdinalIgnoreCase) ||
                cls.Contains("ComboLBox", StringComparison.OrdinalIgnoreCase) ||
                cls.Contains("Mdl", StringComparison.OrdinalIgnoreCase) ||
                cls.Contains("Bentley", StringComparison.OrdinalIgnoreCase) ||
                cls.Contains("Toolbar", StringComparison.OrdinalIgnoreCase);

            if (!isFontHost) return true;

            string text = NativeMethods.GetControlTextSafe(child, 80);
            var enc = ClassifyFontName(text, cad);
            if (enc.HasValue)
            {
                foundFont = text.Trim();
                foundEnc = enc.Value;
                return false;
            }
            return true;
        }, IntPtr.Zero);

        if (foundEnc.HasValue)
        {
            fontName = foundFont;
            encoding = foundEnc.Value;
            return true;
        }
        return false;
    }

    private static IntPtr _lastUiaHwnd = IntPtr.Zero;
    private static long _lastUiaScanTick;

    private static bool TryScanWindowUia(IntPtr rootWin, CadSettings cad, out string fontName, out CharacterEncodingType encoding)
    {
        fontName = string.Empty;
        encoding = cad.FallbackEncoding;

        long now = Environment.TickCount64;
        if (rootWin == _lastUiaHwnd && (now - _lastUiaScanTick) < 1200)
            return false;
        _lastUiaHwnd = rootWin;
        _lastUiaScanTick = now;

        try
        {
            var root = AutomationElement.FromHandle(rootWin);
            if (root == null) return false;

            var cond = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ComboBox);
            var combos = root.FindAll(TreeScope.Descendants, cond);
            int limit = Math.Min(combos.Count, 96);

            string fallbackVal = string.Empty;
            CharacterEncodingType? fallbackEnc = null;

            for (int i = 0; i < limit; i++)
            {
                var el = combos[i];
                string autoId = string.Empty;
                string elName = string.Empty;
                try
                {
                    autoId = el.Current.AutomationId ?? string.Empty;
                    elName = el.Current.Name ?? string.Empty;
                }
                catch { }

                string val = string.Empty;
                if (el.TryGetCurrentPattern(ValuePattern.Pattern, out object? vp) && vp is ValuePattern valuePat)
                    val = valuePat.Current.Value ?? string.Empty;
                else
                    val = elName;

                var enc = ClassifyFontName(val, cad);
                if (!enc.HasValue) continue;

                bool isPriorityFontBox =
                    autoId.Contains("Font", StringComparison.OrdinalIgnoreCase) ||
                    autoId.Contains("Style", StringComparison.OrdinalIgnoreCase) ||
                    elName.Contains("Font", StringComparison.OrdinalIgnoreCase) ||
                    elName.Contains("Text Style", StringComparison.OrdinalIgnoreCase) ||
                    elName.Contains("Kiểu chữ", StringComparison.OrdinalIgnoreCase);

                if (isPriorityFontBox)
                {
                    fontName = val.Trim();
                    encoding = enc.Value;
                    return true;
                }

                if (!fallbackEnc.HasValue)
                {
                    fallbackVal = val.Trim();
                    fallbackEnc = enc.Value;
                }
            }

            if (fallbackEnc.HasValue)
            {
                fontName = fallbackVal;
                encoding = fallbackEnc.Value;
                return true;
            }
        }
        catch
        {
            // UIA transient errors are safely ignored
        }
        return false;
    }

    private static bool DetermineClipboardUsage(string processName, CharacterEncodingType enc, CadSettings cad, bool isMicroStationV8)
    {
        if (cad.AlwaysUseClipboardAllApps) return true;
        if (enc == CharacterEncodingType.Tcvn3Abc && cad.DisableClipboardForTcvn3) return false;
        if (cad.SmartMicroStationAndAutoCad && (IsMicroStation(processName) || isMicroStationV8) && enc == CharacterEncodingType.Unicode)
            return true;
        return false;
    }

    public static (string Report, bool NeedsAdminElevation) RunDiagnostics(AppSettings settings, bool isHookRunning)
    {
        var sb = new StringBuilder();
        bool rinKeyAdmin = SystemService.IsRunningAsAdministrator();
        bool needsElevation = false;

        sb.AppendLine($"=== TỰ CHẨN ĐOÁN HỆ THỐNG RINKEY v{SystemService.CurrentVersion} CAD/MICROSTATION ===");
        sb.AppendLine();
        sb.AppendLine(isHookRunning
            ? "✅ [1/4] Keyboard Hook (WH_KEYBOARD_LL Luồng riêng độc lập): Đang hoạt động mượt mà"
            : "❌ [1/4] Keyboard Hook (WH_KEYBOARD_LL): CHƯA KHỞI ĐỘNG (Hãy nhấn F12/Space để Reset)");

        sb.AppendLine(settings.Cad.DisableClipboardForTcvn3
            ? "✅ [2/4] Cơ chế gửi phím CAD/V8: Trực tiếp nguyên tử cho TCVN3 (0ms giựt), Clipboard tuần tự cho Unicode MicroStation V8/V8i"
            : $"✅ [2/4] Cơ chế gửi phím CAD/V8: Đang bật Clipboard Engine tuần tự (Độ trễ dán: {settings.Cad.ClipboardPasteDelayMs}ms)");

        sb.AppendLine(rinKeyAdmin
            ? "✅ [3/4] Quyền Administrator của RinKey: Đang chạy với quyền ADMIN (gõ được mọi phần mềm CAD/V8)"
            : "⚠️ [3/4] Quyền Administrator của RinKey: Đang chạy quyền User thường");

        var runningCads = new List<Process>();
        try
        {
            foreach (var p in Process.GetProcesses())
            {
                bool keep = false;
                try
                {
                    if (IsCadProcess(p.ProcessName + ".exe", settings.Cad))
                    {
                        runningCads.Add(p);
                        keep = true;
                    }
                }
                catch { }
                finally
                {
                    if (!keep)
                    {
                        try { p.Dispose(); } catch { }
                    }
                }
            }
        }
        catch { }

        if (runningCads.Count == 0)
        {
            sb.AppendLine("ℹ️ [4/4] Tiến trình CAD / MicroStation: Chưa phát hiện AutoCAD / MicroStation V7/V8/V8i nào đang mở.");
        }
        else
        {
            sb.AppendLine($"✅ [4/4] Phát hiện {runningCads.Count} tiến trình CAD / MicroStation đang chạy:");
            foreach (var p in runningCads)
            {
                bool? cadElevated = NativeMethods.IsProcessElevatedByPid((uint)p.Id);
                string privText = cadElevated == true ? "Quyền ADMIN" : (cadElevated == false ? "Quyền User" : "Quyền ADMIN / Bảo vệ (UIPI)");
                sb.AppendLine($"   • {p.ProcessName}.exe (PID {p.Id}) — {privText}");

                if (!rinKeyAdmin && cadElevated != false)
                {
                    needsElevation = true;
                    sb.AppendLine($"     ⚠️ CẢNH BÁO: {p.ProcessName}.exe đang chạy quyền cao hơn RinKey! Windows sẽ chặn gõ tiếng Việt nếu RinKey không chạy quyền Admin.");
                }

                if (p.MainWindowHandle != IntPtr.Zero)
                {
                    var det = DetectForWindow(p.MainWindowHandle, p.ProcessName + ".exe", settings.Cad);
                    sb.AppendLine($"     → {det.StatusSummary}");
                }
            }
        }

        if (needsElevation)
        {
            sb.AppendLine();
            sb.AppendLine("💡 KHUYẾN NGHỊ: Hãy bấm 'Yes' để khởi động lại RinKey với quyền Administrator ngay bây giờ!");
        }

        foreach (var p in runningCads)
        {
            try { p.Dispose(); } catch { }
        }
        return (sb.ToString(), needsElevation);
    }

    public static bool IsOfficeProcess(string processName) =>
        processName.Equals("winword.exe", StringComparison.OrdinalIgnoreCase) ||
        processName.Equals("excel.exe", StringComparison.OrdinalIgnoreCase) ||
        processName.Equals("powerpnt.exe", StringComparison.OrdinalIgnoreCase);

    public static bool IsWordOrExcel(string processName) =>
        processName.Equals("winword.exe", StringComparison.OrdinalIgnoreCase) ||
        processName.Equals("excel.exe", StringComparison.OrdinalIgnoreCase);

    public static string? TryQueryFontViaCom(string processName)
    {
        if (string.IsNullOrEmpty(processName)) return null;
        try
        {
            if (processName.Equals("winword.exe", StringComparison.OrdinalIgnoreCase))
                return QueryComPropertyChain(NativeMethods.TryGetActiveComObject("Word.Application"), releaseRoot: true, "Selection", "Font", "Name");
            if (processName.Equals("excel.exe", StringComparison.OrdinalIgnoreCase))
            {
                object? app = NativeMethods.TryGetActiveComObject("Excel.Application");
                if (app == null) return null;
                try
                {
                    return QueryComPropertyChain(app, releaseRoot: false, "ActiveCell", "Font", "Name")
                        ?? QueryComPropertyChain(app, releaseRoot: false, "Selection", "Font", "Name");
                }
                finally
                {
                    ReleaseComSafe(app);
                }
            }
            if (processName.Equals("powerpnt.exe", StringComparison.OrdinalIgnoreCase))
                return QueryComPropertyChain(NativeMethods.TryGetActiveComObject("PowerPoint.Application"), releaseRoot: true, "ActiveWindow", "Selection", "TextRange", "Font", "Name");

            if (IsAutoCad(processName))
            {
                string[] progIds = processName.Contains("zwcad", StringComparison.OrdinalIgnoreCase)
                    ? new[] { "ZWCAD.Application" }
                    : processName.Contains("gcad", StringComparison.OrdinalIgnoreCase) || processName.Contains("gstar", StringComparison.OrdinalIgnoreCase)
                        ? new[] { "GstarCAD.Application" }
                        : processName.Contains("bricscad", StringComparison.OrdinalIgnoreCase)
                            ? new[] { "BricscadApp.AcadApplication" }
                            : new[] { "AutoCAD.Application", "AutoCAD.Application.26", "AutoCAD.Application.25", "AutoCAD.Application.24", "AutoCAD.Application.23", "AutoCAD.Application.22" };

                object? app = null;
                foreach (string pid in progIds)
                {
                    app = NativeMethods.TryGetActiveComObject(pid);
                    if (app != null) break;
                }
                if (app == null) return null;

                object? doc = null;
                object? style = null;
                try
                {
                    doc = app.GetType().InvokeMember("ActiveDocument", System.Reflection.BindingFlags.GetProperty, null, app, null);
                    if (doc == null) return null;
                    style = doc.GetType().InvokeMember("ActiveTextStyle", System.Reflection.BindingFlags.GetProperty, null, doc, null);
                    if (style == null) return null;

                    // 1. Check TrueType TypeFace via ActiveTextStyle.GetFont(out TypeFace, ...)
                    try
                    {
                        object?[] args = { string.Empty, false, false, 0, 0 };
                        var mod = new System.Reflection.ParameterModifier(5);
                        for (int i = 0; i < 5; i++) mod[i] = true;
                        style.GetType().InvokeMember("GetFont", System.Reflection.BindingFlags.InvokeMethod, null, style, args, new[] { mod }, null, null);
                        if (args[0] is string tf && !string.IsNullOrWhiteSpace(tf))
                            return StripKnownFontFileExtension(tf);
                    }
                    catch { }

                    // 2. Check FontFile / BigFontFile / Style Name
                    if (style.GetType().InvokeMember("FontFile", System.Reflection.BindingFlags.GetProperty, null, style, null) is string ff &&
                        !string.IsNullOrWhiteSpace(ff))
                    {
                        return StripKnownFontFileExtension(ff);
                    }
                    if (style.GetType().InvokeMember("BigFontFile", System.Reflection.BindingFlags.GetProperty, null, style, null) is string bf &&
                        !string.IsNullOrWhiteSpace(bf))
                    {
                        return StripKnownFontFileExtension(bf);
                    }
                    if (style.GetType().InvokeMember("Name", System.Reflection.BindingFlags.GetProperty, null, style, null) is string nm &&
                        !string.IsNullOrWhiteSpace(nm))
                    {
                        return StripKnownFontFileExtension(nm);
                    }
                }
                finally
                {
                    ReleaseComSafe(style);
                    ReleaseComSafe(doc);
                    ReleaseComSafe(app);
                }
            }
        }
        catch { }
        return null;
    }

    public static string StripKnownFontFileExtension(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        string s = raw.Trim();
        if (s.Contains('\\') || s.Contains('/'))
            s = System.IO.Path.GetFileName(s);

        // Critical: NEVER call Path.GetFileNameWithoutExtension on ".VnTime" (returns empty string because '.' is at index 0!).
        if (s.Length > 4 &&
            (s.EndsWith(".shx", StringComparison.OrdinalIgnoreCase) ||
             s.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase) ||
             s.EndsWith(".otf", StringComparison.OrdinalIgnoreCase) ||
             s.EndsWith(".ttc", StringComparison.OrdinalIgnoreCase) ||
             s.EndsWith(".rsc", StringComparison.OrdinalIgnoreCase)))
        {
            return s.Substring(0, s.Length - 4);
        }
        return s;
    }

    private static void ReleaseComSafe(object? obj)
    {
        if (obj != null && System.Runtime.InteropServices.Marshal.IsComObject(obj))
        {
            try { System.Runtime.InteropServices.Marshal.ReleaseComObject(obj); } catch { }
        }
    }

    private static string? QueryComPropertyChain(object? root, bool releaseRoot, params string[] chain)
    {
        if (root == null) return null;
        var allocated = new List<object>(chain.Length + 1);
        if (releaseRoot) allocated.Add(root);
        object? cur = root;
        try
        {
            for (int i = 0; i < chain.Length; i++)
            {
                if (cur == null) return null;
                cur = cur.GetType().InvokeMember(chain[i], System.Reflection.BindingFlags.GetProperty, null, cur, null);
                if (cur != null && System.Runtime.InteropServices.Marshal.IsComObject(cur))
                    allocated.Add(cur);
            }
            if (cur is string s && !string.IsNullOrWhiteSpace(s))
                return StripKnownFontFileExtension(s);
        }
        catch { }
        finally
        {
            for (int i = allocated.Count - 1; i >= 0; i--)
                ReleaseComSafe(allocated[i]);
        }
        return null;
    }

    public static CadDetectionResult DetectOfficeFont(string processName, CadSettings cad, CharacterEncodingType defaultEncoding = CharacterEncodingType.Unicode)
    {
        if (!IsOfficeProcess(processName))
            return new CadDetectionResult(false, processName, string.Empty, defaultEncoding, false, string.Empty);
        string? fontName = TryQueryFontViaCom(processName);
        if (!string.IsNullOrWhiteSpace(fontName))
        {
            // Any Office font that isn't legacy .Vn* (TCVN3) or VNI-* resolves back to defaultEncoding (Unicode),
            // so switching from .VnTime to Aptos / Be Vietnam Pro / Calibri restores Unicode immediately!
            var enc = ClassifyFontName(fontName, cad) ?? defaultEncoding;
            return new CadDetectionResult(true, processName, fontName, enc, false,
                $"✓ Office ({processName}) · Font [{fontName}] → {EncodingConverter.GetEncodingDisplayName(enc)}");
        }
        return new CadDetectionResult(false, processName, string.Empty, defaultEncoding, false, string.Empty);
    }
}
