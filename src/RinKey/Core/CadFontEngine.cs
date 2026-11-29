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
        "consolas", "roboto", "inter", "isocp", "isocpeur", "romans", "simplex", "complex",
        "gothice", "monotxt", "txt.shx", "uvn", "utm", "unicode", "courier new", "engineering"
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

    public static bool IsCadProcess(string processName, CadSettings cad)
    {
        if (!cad.Enabled || string.IsNullOrWhiteSpace(processName)) return false;
        string procNoExt = processName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? processName.Substring(0, processName.Length - 4)
            : processName;

        var tokens = cad.CadProcessNames.Split(new[] { ',', ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < tokens.Length; i++)
        {
            string tok = tokens[i].Trim();
            if (tok.Length == 0) continue;
            if (tok.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                tok = tok.Substring(0, tok.Length - 4);
            if (procNoExt.Contains(tok, StringComparison.OrdinalIgnoreCase))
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
        if (trimmed.Length < 2 || trimmed.Length > 60) return null;
        string lower = trimmed.ToLowerInvariant();

        // 1. VNI patterns first (so "vni_..." isn't confused with "vn...")
        foreach (string tok in SplitTokens(cad.CustomVniFontPatterns))
        {
            if (lower.Contains(tok, StringComparison.Ordinal))
                return CharacterEncodingType.VniWindows;
        }

        // 2. TCVN3 (ABC / .Vn* / SHX TCVN3 / MicroStation V7 & V8 RSC font numbers 101-125)
        if (trimmed.StartsWith(".Vn", StringComparison.OrdinalIgnoreCase) ||
            MicroStationTcvnFontNumbers.Contains(trimmed))
        {
            return CharacterEncodingType.Tcvn3Abc;
        }
        foreach (string tok in SplitTokens(cad.CustomTcvn3FontPatterns))
        {
            if (lower.Contains(tok, StringComparison.Ordinal))
                return CharacterEncodingType.Tcvn3Abc;
        }

        // 3. Standard Unicode / AutoCAD Unicode SHX / MicroStation V8/V8i/CE TrueType fonts
        for (int i = 0; i < KnownUnicodeFonts.Length; i++)
        {
            if (lower == KnownUnicodeFonts[i] ||
                lower.StartsWith(KnownUnicodeFonts[i] + " ", StringComparison.Ordinal) ||
                lower.StartsWith(KnownUnicodeFonts[i] + ".", StringComparison.Ordinal) ||
                lower.StartsWith(KnownUnicodeFonts[i] + "-", StringComparison.Ordinal))
            {
                return CharacterEncodingType.Unicode;
            }
        }

        return null;
    }

    /// <summary>
    /// Hybrid Win32 + UI Automation Font-Aware Inspector for AutoCAD & MicroStation (V7 / SE / V8 / V8i / CE).
    /// Runs ONLY on background thread — NEVER blocks keyboard hook!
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
                // MicroStation V8 (2004 / XM / V8 DGN): supports both TCVN3 .Vn* / RSC 101-125 and Word Processor!
                // If user has Font-Aware ON and explicitly switches to Arial/Times in V8, honor Unicode; otherwise lock TCVN3!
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
            if (TryDetectFontHybrid(hwnd, cad, out string fName, out var fEnc))
            {
                detectedFont = fName;
                detectedEnc = fEnc;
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

        // Prioritize MicroStation V7/V8/V8i/CE floating "Text Editor - Word Processor" & AutoCAD MText dialogs!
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

        // Layer 1: Ultra-fast Win32 Child Control Scan (works on MicroStation V7/SE/V8/V8i & Classic AutoCAD)
        foreach (IntPtr rootWin in candidateWindows)
        {
            if (TryScanWindowWin32(rootWin, cad, out fontName, out encoding))
                return true;
        }

        // Layer 2: Bounded UI Automation Fallback (for modern WPF Ribbon in AutoCAD 2018-2026 & MicroStation CE)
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
        if (rootWin == _lastUiaHwnd && (now - _lastUiaScanTick) < 3000)
            return false;
        _lastUiaHwnd = rootWin;
        _lastUiaScanTick = now;

        try
        {
            var root = AutomationElement.FromHandle(rootWin);
            if (root == null) return false;

            var cond = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ComboBox);
            var combos = root.FindAll(TreeScope.Descendants, cond);
            int limit = Math.Min(combos.Count, 24);

            for (int i = 0; i < limit; i++)
            {
                var el = combos[i];
                string val = string.Empty;
                if (el.TryGetCurrentPattern(ValuePattern.Pattern, out object? vp) && vp is ValuePattern valuePat)
                    val = valuePat.Current.Value ?? string.Empty;
                else
                    val = el.Current.Name ?? string.Empty;

                var enc = ClassifyFontName(val, cad);
                if (enc.HasValue)
                {
                    fontName = val.Trim();
                    encoding = enc.Value;
                    return true;
                }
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
        // MicroStation V8 / V8i / CE Word Processor handles Unicode reliably via Serialized Atomic Clipboard!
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
            ? "✅ [1/4] Keyboard Hook (WH_KEYBOARD_LL Luồng riêng): Đang hoạt động mượt mà"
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

    private static IEnumerable<string> SplitTokens(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) yield break;
        foreach (string part in raw.Split(new[] { ',', ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
        {
            string t = part.Trim().ToLowerInvariant();
            if (t.Length > 0) yield return t;
        }
    }
}
