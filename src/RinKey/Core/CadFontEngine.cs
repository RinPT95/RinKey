using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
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
        "gothice", "monotxt", "txt.shx", "uvn", "utm", "unicode", "cambria", "courier new"
    };

    // Classic MicroStation V7 / SE RSC Vietnamese TCVN3 font numbers
    private static readonly HashSet<string> MicroStationTcvnFontNumbers = new(StringComparer.OrdinalIgnoreCase)
    {
        "101", "102", "103", "104", "105", "106", "107", "108", "109", "110", "111", "112", "115",
        "font 101", "font 102", "font 103", "font 105", "font 107", "font 111"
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
        processName.Contains("kland", StringComparison.OrdinalIgnoreCase);

    public static bool IsAutoCad(string processName) =>
        processName.Contains("acad", StringComparison.OrdinalIgnoreCase) ||
        processName.Contains("autocad", StringComparison.OrdinalIgnoreCase) ||
        processName.Contains("bricscad", StringComparison.OrdinalIgnoreCase) ||
        processName.Contains("zwcad", StringComparison.OrdinalIgnoreCase) ||
        processName.Contains("gstarcad", StringComparison.OrdinalIgnoreCase) ||
        processName.Contains("civil", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Classifies a font name read from AutoCAD or MicroStation Text Editor into TCVN3 / VNI / Unicode.
    /// Returns null if the text does not look like a font name.
    /// </summary>
    public static CharacterEncodingType? ClassifyFontName(string candidate, CadSettings cad)
    {
        if (string.IsNullOrWhiteSpace(candidate)) return null;
        string trimmed = candidate.Trim();
        if (trimmed.Length < 2 || trimmed.Length > 55) return null;
        string lower = trimmed.ToLowerInvariant();

        // 1. Check VNI patterns first (so "vni_..." isn't confused with "vn...")
        foreach (string tok in SplitTokens(cad.CustomVniFontPatterns))
        {
            if (lower.Contains(tok, StringComparison.Ordinal))
                return CharacterEncodingType.VniWindows;
        }

        // 2. Check TCVN3 (ABC / .Vn* / SHX TCVN3 / MicroStation V7 font numbers)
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

        // 3. Check standard Unicode / AutoCAD Unicode SHX fonts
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
    /// Safely inspects foreground CAD / MicroStation window & its floating Text Editor toolboxes
    /// using non-blocking SendMessageTimeout (25ms) — NEVER freezes CAD or keyboard hook!
    /// </summary>
    public static CadDetectionResult DetectForWindow(IntPtr hwnd, string processName, CadSettings cad)
    {
        if (!IsCadProcess(processName, cad))
        {
            return new CadDetectionResult(
                false, processName, string.Empty, CharacterEncodingType.Unicode, false,
                "Đang chờ tiến trình AutoCAD / MicroStation...");
        }

        // 1. Fixed 1-Click Presets override auto-detection when user picked a dedicated profile
        switch (cad.ActivePreset)
        {
            case CadPresetMode.MicroStationV7Tcvn3:
                return new CadDetectionResult(
                    true, processName, "Preset V7 / SE (.Vn*)", CharacterEncodingType.Tcvn3Abc,
                    preferClipboardPaste: !cad.DisableClipboardForTcvn3,
                    $"✓ {processName} · Chế độ MicroStation V7/SE · Bảng mã: TCVN3 (ABC)");

            case CadPresetMode.AutoCadTcvn3:
                return new CadDetectionResult(
                    true, processName, "Preset AutoCAD TCVN3", CharacterEncodingType.Tcvn3Abc,
                    preferClipboardPaste: !cad.DisableClipboardForTcvn3,
                    $"✓ {processName} · Chế độ AutoCAD TCVN3 · Bảng mã: TCVN3 (ABC)");

            case CadPresetMode.AutoCadVni:
                return new CadDetectionResult(
                    true, processName, "Preset AutoCAD VNI", CharacterEncodingType.VniWindows,
                    preferClipboardPaste: false,
                    $"✓ {processName} · Chế độ AutoCAD VNI · Bảng mã: VNI Windows");

            case CadPresetMode.AutoCadUnicode:
                return new CadDetectionResult(
                    true, processName, "Preset AutoCAD Unicode", CharacterEncodingType.Unicode,
                    preferClipboardPaste: false,
                    $"✓ {processName} · Chế độ AutoCAD Unicode · Bảng mã: Unicode");
        }

        // 2. Font-Aware Auto Detection (scans ComboBox / Edit controls in CAD window & floating Text Editor!)
        string detectedFont = string.Empty;
        CharacterEncodingType? detectedEnc = null;

        if (cad.AutoDetectFontEncoding && cad.SmartMicroStationAndAutoCad && hwnd != IntPtr.Zero)
        {
            uint tid = NativeMethods.GetWindowThreadProcessId(hwnd, out _);
            var candidateWindows = new List<IntPtr>(8) { hwnd };

            // Also inspect visible floating toolboxes (e.g., MicroStation "Text Editor - Word Processor" & AutoCAD Ribbon/MText)
            if (tid != 0)
            {
                NativeMethods.EnumThreadWindows(tid, (w, _) =>
                {
                    if (w != hwnd && NativeMethods.IsWindowVisible(w))
                    {
                        string title = NativeMethods.GetWindowTitle(w);
                        if (title.Contains("Text", StringComparison.OrdinalIgnoreCase) ||
                            title.Contains("Word Processor", StringComparison.OrdinalIgnoreCase) ||
                            title.Contains("Font", StringComparison.OrdinalIgnoreCase) ||
                            title.Contains("Place", StringComparison.OrdinalIgnoreCase) ||
                            title.Contains("MText", StringComparison.OrdinalIgnoreCase))
                        {
                            candidateWindows.Insert(0, w); // Prioritize Text Editor dialog!
                        }
                        else if (candidateWindows.Count < 8)
                        {
                            candidateWindows.Add(w);
                        }
                    }
                    return true;
                }, IntPtr.Zero);
            }

            foreach (IntPtr rootWin in candidateWindows)
            {
                if (TryScanWindowForFont(rootWin, cad, out detectedFont, out var foundEnc))
                {
                    detectedEnc = foundEnc;
                    break;
                }
            }
        }

        CharacterEncodingType finalEnc = detectedEnc ?? cad.FallbackEncoding;
        bool useClipboard = DetermineClipboardUsage(processName, finalEnc, cad);

        string status = detectedEnc.HasValue
            ? $"✓ {processName} · Font nhận diện: [{detectedFont}] → {EncodingConverter.GetEncodingDisplayName(finalEnc)}"
            : $"✓ {processName} · Dùng bảng mã dự phòng → {EncodingConverter.GetEncodingDisplayName(finalEnc)}";

        return new CadDetectionResult(true, processName, detectedFont, finalEnc, useClipboard, status);
    }

    private static bool TryScanWindowForFont(IntPtr rootWin, CadSettings cad, out string fontName, out CharacterEncodingType encoding)
    {
        fontName = string.Empty;
        encoding = cad.FallbackEncoding;
        string foundFont = string.Empty;
        CharacterEncodingType? foundEnc = null;
        int inspected = 0;

        NativeMethods.EnumChildWindows(rootWin, (child, _) =>
        {
            if (inspected++ > 160) return false; // Hard cap for zero overhead!
            if (!NativeMethods.IsWindowVisible(child)) return true;

            string cls = NativeMethods.GetWindowClass(child);
            bool isFontHost =
                cls.Contains("ComboBox", StringComparison.OrdinalIgnoreCase) ||
                cls.Equals("Edit", StringComparison.OrdinalIgnoreCase) ||
                cls.Contains("AfxWnd", StringComparison.OrdinalIgnoreCase) ||
                cls.Contains("ComboLBox", StringComparison.OrdinalIgnoreCase) ||
                cls.Contains("Toolbar", StringComparison.OrdinalIgnoreCase);

            if (!isFontHost) return true;

            string text = NativeMethods.GetControlTextSafe(child, 80);
            var enc = ClassifyFontName(text, cad);
            if (enc.HasValue)
            {
                foundFont = text.Trim();
                foundEnc = enc.Value;
                return false; // Stop immediately once found!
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

    private static bool DetermineClipboardUsage(string processName, CharacterEncodingType enc, CadSettings cad)
    {
        if (cad.AlwaysUseClipboardAllApps) return true;
        if (enc == CharacterEncodingType.Tcvn3Abc && cad.DisableClipboardForTcvn3) return false;
        // MicroStation V8i/SE Unicode text editor often prefers atomic Clipboard paste for multi-byte Unicode
        if (cad.SmartMicroStationAndAutoCad && IsMicroStation(processName) && enc == CharacterEncodingType.Unicode)
            return true;
        return false;
    }

    /// <summary>Runs complete system diagnostics: Hook, SendInput, Admin UIPI privilege match with CAD/MicroStation!</summary>
    public static (string Report, bool NeedsAdminElevation) RunDiagnostics(AppSettings settings, bool isHookRunning)
    {
        var sb = new StringBuilder();
        bool rinKeyAdmin = SystemService.IsRunningAsAdministrator();
        bool needsElevation = false;

        sb.AppendLine("=== TỰ CHẨN ĐOÁN HỆ THỐNG RINKEY CAD/MICROSTATION ===");
        sb.AppendLine();
        sb.AppendLine(isHookRunning
            ? "✅ [1/4] Keyboard Hook (WH_KEYBOARD_LL): Đang hoạt động bình thường"
            : "❌ [1/4] Keyboard Hook (WH_KEYBOARD_LL): CHƯA KHỞI ĐỘNG (Hãy nhấn F12/Space để Reset)");

        sb.AppendLine(settings.Cad.DisableClipboardForTcvn3
            ? "✅ [2/4] Cơ chế gửi phím CAD: Gửi trực tiếp SendAtomicReplacement cho TCVN3 (0ms giựt), Clipboard tự động cho Unicode MicroStation"
            : $"✅ [2/4] Cơ chế gửi phím CAD: Đang bật Clipboard Engine (Độ trễ dán: {settings.Cad.ClipboardPasteDelayMs}ms)");

        sb.AppendLine(rinKeyAdmin
            ? "✅ [3/4] Quyền Administrator của RinKey: Đang chạy với quyền ADMIN (gõ được mọi phần mềm CAD/Admin)"
            : "⚠️ [3/4] Quyền Administrator của RinKey: Đang chạy quyền User thường");

        // Scan currently running CAD / MicroStation processes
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
            sb.AppendLine("ℹ️ [4/4] Tiến trình CAD / MicroStation: Chưa phát hiện AutoCAD / MicroStation nào đang mở.");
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
