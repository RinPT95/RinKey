using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using RinKey.Core;
using RinKey.Interop;
using RinKey.Models;

namespace RinKey.Services;

public sealed class CadDetectedFontInfo
{
    public string RawReference { get; init; } = string.Empty;
    public string NormalizedName { get; init; } = string.Empty;
    public bool IsShxOrRsc { get; init; }
    public CharacterEncodingType? DetectedEncoding { get; init; }
    public bool IsMissing { get; set; }
    public bool AvailableInAutoPack { get; set; }

    public string TypeLabel => IsShxOrRsc ? "CAD SHX/RSC" : "Windows TTF/OTF";
    public string EncodingLabel => DetectedEncoding.HasValue
        ? EncodingConverter.GetEncodingDisplayName(DetectedEncoding.Value)
        : "CAD Tiêu chuẩn";
    public string StatusLabel => IsMissing
        ? (AvailableInAutoPack ? "⚠ Thiếu trên máy (Có sẵn tải tự động)" : "⚠ Thiếu trên máy (Chọn từ thư mục/ZIP)")
        : "✓ Đã cài đặt đầy đủ";
}

public sealed class CadDrawingScanResult
{
    public string DrawingPath { get; init; } = string.Empty;
    public string DrawingDisplayName { get; init; } = string.Empty;
    public string CadVersionTag { get; init; } = string.Empty;
    public string ActiveStyleFont { get; init; } = string.Empty;
    public string? RunningCadExePath { get; set; }
    public CharacterEncodingType? DominantEncoding { get; init; }
    public List<CadDetectedFontInfo> Fonts { get; init; } = new();

    public List<CadDetectedFontInfo> MissingFonts => Fonts.FindAll(f => f.IsMissing);
    public bool HasMissingFonts => Fonts.Exists(f => f.IsMissing);
}

/// <summary>
/// Background-only CAD Drawing Font Inspector (.dwg AC1012–AC1032, .dxf, .dgn, and AutoCAD/ZWCAD/GstarCAD/BricsCAD COM).
/// Decompresses AutoCAD 2004–2026 LZ77 pages and scans MSB-first 8-bit-shifted bitstreams for all STYLE &amp; MTEXT fonts.
/// Never runs on the low-level keyboard hook thread.
/// </summary>
public static class CadDrawingFontScanner
{
    private static readonly Regex AsciiFontFileRegex = new(
        @"(?<![A-Za-z0-9_.\-])[A-Za-z0-9_.\-]{2,44}\.(?:shx|ttf|otf|ttc|rsc)(?![A-Za-z0-9_])",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex AsciiMtextFontRegex = new(
        @"\\[fF]([A-Za-z0-9_.\- ]{2,44})(?:\|[bBiIcCpP]\d|;)",
        RegexOptions.Compiled);

    private static readonly Regex AsciiVnFamilyRegex = new(
        @"(?:(?<![A-Za-z0-9])\.Vn[A-Za-z][A-Za-z0-9 \-]{1,34}|(?<![A-Za-z0-9])VNI-[A-Za-z][A-Za-z0-9 \-]{1,34})",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex TitleBracketPathRegex = new(
        @"\[([^\[\]]+\.(?:dwg|dxf|dgn))\]",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex TitleDirectFileRegex = new(
        @"([A-Za-z]:\\[^:*?""<>|\r\n]+\.(?:dwg|dxf|dgn)|[^\\/:*?""<>|\r\n\[\]]+\.(?:dwg|dxf|dgn))",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly ConcurrentDictionary<string, (long LastWriteTicks, CadDrawingScanResult Result)> FileScanCache =
        new(StringComparer.OrdinalIgnoreCase);

    private static readonly ConcurrentDictionary<IntPtr, (string WindowTitle, CadDrawingScanResult Result)> WindowScanCache = new();
    private static volatile CadDrawingScanResult? _latestScanResult;

    public static CadDrawingScanResult? LatestScanResult => _latestScanResult;

    public static bool TryGetCachedWindowEncoding(IntPtr hwnd, out string fontName, out CharacterEncodingType encoding) =>
        TryGetCachedWindowEncoding(hwnd, null, out fontName, out encoding);

    public static bool TryGetCachedWindowEncoding(IntPtr hwnd, string? currentWindowTitle, out string fontName, out CharacterEncodingType encoding)
    {
        fontName = string.Empty;
        encoding = CharacterEncodingType.Unicode;
        if (hwnd == IntPtr.Zero) return false;
        if (WindowScanCache.TryGetValue(hwnd, out var entry) &&
            (string.IsNullOrEmpty(currentWindowTitle) || string.Equals(entry.WindowTitle, currentWindowTitle, StringComparison.Ordinal)) &&
            entry.Result.DominantEncoding.HasValue)
        {
            var res = entry.Result;
            var resolvedEnc = res.DominantEncoding.Value;
            encoding = resolvedEnc;
            var matchFont = res.Fonts.Find(f => f.DetectedEncoding == resolvedEnc);
            fontName = !string.IsNullOrWhiteSpace(res.ActiveStyleFont)
                ? res.ActiveStyleFont
                : (matchFont?.NormalizedName ?? res.DrawingDisplayName);
            return true;
        }
        return false;
    }

    public static void InvalidateCachesAfterInstall()
    {
        FileScanCache.Clear();
        WindowScanCache.Clear();
    }

    public static CadDrawingScanResult? InspectActiveCadWindow(IntPtr hwnd, string processName, CadSettings cad)
    {
        if (hwnd == IntPtr.Zero && string.IsNullOrWhiteSpace(processName)) return null;

        string winTitle = hwnd != IntPtr.Zero ? NativeMethods.GetWindowTitle(hwnd) : string.Empty;
        string? runningExePath = TryGetProcessExecutablePath(hwnd);

        string comFullPath = string.Empty;
        string comDocName = string.Empty;
        string comActiveFont = string.Empty;
        var comFonts = new List<string>();
        TryInspectActiveCadCom(processName, out comFullPath, out comDocName, out comActiveFont, comFonts);

        string resolvedPath = !string.IsNullOrWhiteSpace(comFullPath) && File.Exists(comFullPath)
            ? comFullPath
            : ResolveDrawingPathFromTitleAndSystem(winTitle, comDocName);

        CadDrawingScanResult? result = null;
        if (!string.IsNullOrWhiteSpace(resolvedPath) && File.Exists(resolvedPath))
        {
            result = ScanDrawingFile(
                resolvedPath,
                cad,
                runningExePath,
                comFonts.Count > 0 ? comFonts : null,
                string.IsNullOrWhiteSpace(comActiveFont) ? null : comActiveFont);
        }
        else if (comFonts.Count > 0 || !string.IsNullOrWhiteSpace(comActiveFont))
        {
            var rawSet = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (!string.IsNullOrWhiteSpace(comActiveFont)) AddCleanCandidate(rawSet, comActiveFont);
            foreach (string cf in comFonts) AddCleanCandidate(rawSet, cf);

            string disp = !string.IsNullOrWhiteSpace(comDocName)
                ? comDocName
                : ExtractDrawingTokenFromTitle(winTitle);
            if (string.IsNullOrWhiteSpace(disp)) disp = processName;

            result = BuildScanResult(
                drawingPath: string.Empty,
                displayName: disp,
                versionTag: "COM ActiveDocument",
                activeStyleFont: comActiveFont,
                candidates: rawSet.Values,
                cad: cad,
                runningCadExePath: runningExePath);
        }

        if (result != null)
        {
            if (hwnd != IntPtr.Zero)
            {
                string liveTitleNow = NativeMethods.GetWindowTitle(hwnd);
                if (string.Equals(liveTitleNow, winTitle, StringComparison.Ordinal))
                {
                    WindowScanCache[hwnd] = (winTitle, result);
                }
            }
            _latestScanResult = result;
        }
        return result;
    }

    public static CadDrawingScanResult ScanDrawingFile(
        string filePath,
        CadSettings cad,
        string? runningCadExePath = null,
        IEnumerable<string>? extraKnownFonts = null,
        string? activeStyleFont = null,
        IEnumerable<string>? extraCadSearchDirs = null)
    {
        string fullPath = Path.GetFullPath(filePath);
        var fi = new FileInfo(fullPath);
        if (!fi.Exists)
        {
            return new CadDrawingScanResult
            {
                DrawingPath = fullPath,
                DrawingDisplayName = Path.GetFileName(fullPath),
                CadVersionTag = "Không tìm thấy file",
                RunningCadExePath = runningCadExePath
            };
        }

        long ticks = fi.LastWriteTimeUtc.Ticks;
        if (extraKnownFonts == null && extraCadSearchDirs == null && string.IsNullOrWhiteSpace(activeStyleFont) &&
            FileScanCache.TryGetValue(fullPath, out var cached) && cached.LastWriteTicks == ticks)
        {
            // Refresh missing status dynamically in case user just installed fonts
            if (!string.IsNullOrWhiteSpace(runningCadExePath))
                cached.Result.RunningCadExePath = runningCadExePath;
            string? drawDir = Path.GetDirectoryName(fullPath);
            CadFontPackService.PopulateMissingStatus(cached.Result.Fonts, drawDir, runningCadExePath ?? cached.Result.RunningCadExePath);
            _latestScanResult = cached.Result;
            return cached.Result;
        }

        string ext = fi.Extension.ToLowerInvariant();
        var rawCandidates = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string versionTag = ext.TrimStart('.').ToUpperInvariant();

        if (!string.IsNullOrWhiteSpace(activeStyleFont))
            AddCleanCandidate(rawCandidates, activeStyleFont);
        if (extraKnownFonts != null)
        {
            foreach (string ef in extraKnownFonts) AddCleanCandidate(rawCandidates, ef);
        }

        try
        {
            const int MaxReadBytes = 48 * 1024 * 1024; // 48 MB safety cap
            using var fs = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            int toRead = (int)Math.Min(fs.Length, MaxReadBytes);
            byte[] buf = new byte[toRead];
            int read = 0;
            while (read < toRead)
            {
                int n = fs.Read(buf, read, toRead - read);
                if (n <= 0) break;
                read += n;
            }
            ReadOnlySpan<byte> span = buf.AsSpan(0, read);

            if (ext == ".dxf")
            {
                versionTag = "AutoCAD DXF";
                ExtractFontsFromDxf(span, rawCandidates);
            }
            else if (ext == ".dgn")
            {
                versionTag = DetectDgnVersion(span);
                ExtractFontsFromRawBytes(span, includeBitShifts: false, rawCandidates);
            }
            else
            {
                versionTag = ExtractFontsFromDwg(span, rawCandidates);
            }
        }
        catch
        {
            // Keep any COM-collected candidates if file read is interrupted
        }

        var result = BuildScanResult(
            drawingPath: fullPath,
            displayName: Path.GetFileName(fullPath),
            versionTag: versionTag,
            activeStyleFont: activeStyleFont ?? string.Empty,
            candidates: rawCandidates.Values,
            cad: cad,
            runningCadExePath: runningCadExePath,
            extraCadSearchDirs: extraCadSearchDirs);

        if (extraCadSearchDirs == null)
        {
            if (FileScanCache.Count > 64) FileScanCache.Clear();
            FileScanCache[fullPath] = (ticks, result);
        }
        _latestScanResult = result;
        return result;
    }

    public static CadDrawingScanResult ScanDwgBytesForTest(
        ReadOnlySpan<byte> dwgBytes,
        string displayName,
        CadSettings cad,
        IEnumerable<string>? extraCadSearchDirs = null)
    {
        var rawCandidates = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string ver = ExtractFontsFromDwg(dwgBytes, rawCandidates);
        return BuildScanResult(
            drawingPath: string.Empty,
            displayName: displayName,
            versionTag: ver,
            activeStyleFont: string.Empty,
            candidates: rawCandidates.Values,
            cad: cad,
            runningCadExePath: null,
            extraCadSearchDirs: extraCadSearchDirs);
    }

    private static CadDrawingScanResult BuildScanResult(
        string drawingPath,
        string displayName,
        string versionTag,
        string activeStyleFont,
        IEnumerable<string> candidates,
        CadSettings cad,
        string? runningCadExePath,
        IEnumerable<string>? extraCadSearchDirs = null)
    {
        var list = new List<CadDetectedFontInfo>();
        var seenNorm = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (string raw in candidates)
        {
            string trimmed = raw.Trim();
            if (!IsPlausibleFontReference(trimmed)) continue;

            string ext = Path.GetExtension(trimmed).ToLowerInvariant();
            bool isShxOrRsc = ext is ".shx" or ".rsc";
            string norm = isShxOrRsc
                ? Path.GetFileName(trimmed)
                : (ext is ".ttf" or ".otf" or ".ttc"
                    ? CadFontPackService.ResolveFriendlyNameOrFile(Path.GetFileName(trimmed))
                    : trimmed);

            if (!seenNorm.Add(norm)) continue;

            var enc = CadFontEngine.ClassifyFontName(trimmed, cad)
                   ?? CadFontEngine.ClassifyFontName(CadFontEngine.StripKnownFontFileExtension(trimmed), cad)
                   ?? CadFontEngine.ClassifyFontName(norm, cad);

            list.Add(new CadDetectedFontInfo
            {
                RawReference = trimmed,
                NormalizedName = norm,
                IsShxOrRsc = isShxOrRsc,
                DetectedEncoding = enc
            });
        }

        string? drawDir = !string.IsNullOrWhiteSpace(drawingPath) ? Path.GetDirectoryName(drawingPath) : null;
        CadFontPackService.PopulateMissingStatus(list, drawDir, runningCadExePath, extraCadSearchDirs);

        // Sort: Missing Vietnamese fonts first, then Missing other fonts, then Installed Vietnamese fonts, then Standard fonts
        list.Sort((a, b) =>
        {
            int cMiss = b.IsMissing.CompareTo(a.IsMissing);
            if (cMiss != 0) return cMiss;
            bool aVn = a.DetectedEncoding is CharacterEncodingType.Tcvn3Abc or CharacterEncodingType.VniWindows or CharacterEncodingType.BkHcm1 or CharacterEncodingType.BkHcm2;
            bool bVn = b.DetectedEncoding is CharacterEncodingType.Tcvn3Abc or CharacterEncodingType.VniWindows or CharacterEncodingType.BkHcm1 or CharacterEncodingType.BkHcm2;
            int cVn = bVn.CompareTo(aVn);
            if (cVn != 0) return cVn;
            return string.Compare(a.NormalizedName, b.NormalizedName, StringComparison.OrdinalIgnoreCase);
        });

        CharacterEncodingType? dominant = ComputeDominantDrawingEncoding(list, activeStyleFont, cad);

        return new CadDrawingScanResult
        {
            DrawingPath = drawingPath,
            DrawingDisplayName = displayName,
            CadVersionTag = versionTag,
            ActiveStyleFont = activeStyleFont,
            RunningCadExePath = runningCadExePath,
            DominantEncoding = dominant,
            Fonts = list
        };
    }

    private static CharacterEncodingType? ComputeDominantDrawingEncoding(
        List<CadDetectedFontInfo> fonts, string activeStyleFont, CadSettings cad)
    {
        if (!string.IsNullOrWhiteSpace(activeStyleFont))
        {
            string stem = CadFontEngine.StripKnownFontFileExtension(activeStyleFont);
            // Ignore generic AutoCAD default "txt" / "simplex" when deciding if a Vietnamese legacy drawing is open
            if (!stem.Equals("txt", StringComparison.OrdinalIgnoreCase) &&
                !stem.Equals("simplex", StringComparison.OrdinalIgnoreCase) &&
                !stem.Equals("standard", StringComparison.OrdinalIgnoreCase))
            {
                var activeEnc = CadFontEngine.ClassifyFontName(activeStyleFont, cad)
                             ?? CadFontEngine.ClassifyFontName(stem, cad);
                if (activeEnc.HasValue) return activeEnc.Value;
            }
        }

        int tcvnScore = 0, vniScore = 0, bk1Score = 0, bk2Score = 0, uniScore = 0;
        foreach (var f in fonts)
        {
            if (!f.DetectedEncoding.HasValue) continue;
            string stem = CadFontEngine.StripKnownFontFileExtension(f.RawReference);
            // Exclude AutoCAD's default FONTALT ("simplex.shx") and default "txt.shx" / "ltypeshp.shx" from outvoting real Vietnamese text styles
            if (stem.Equals("simplex", StringComparison.OrdinalIgnoreCase) ||
                stem.Equals("txt", StringComparison.OrdinalIgnoreCase) ||
                stem.Equals("ltypeshp", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            switch (f.DetectedEncoding.Value)
            {
                case CharacterEncodingType.Tcvn3Abc: tcvnScore += 3; break;
                case CharacterEncodingType.VniWindows: vniScore += 3; break;
                case CharacterEncodingType.BkHcm1: bk1Score += 3; break;
                case CharacterEncodingType.BkHcm2: bk2Score += 3; break;
                case CharacterEncodingType.Unicode: uniScore += 1; break;
            }
        }

        if (tcvnScore == 0 && vniScore == 0 && bk1Score == 0 && bk2Score == 0)
            return uniScore > 0 ? CharacterEncodingType.Unicode : null;

        if (vniScore > tcvnScore && vniScore >= bk1Score && vniScore >= bk2Score)
            return CharacterEncodingType.VniWindows;
        if (bk1Score > tcvnScore && bk1Score >= bk2Score)
            return CharacterEncodingType.BkHcm1;
        if (bk2Score > tcvnScore)
            return CharacterEncodingType.BkHcm2;
        return CharacterEncodingType.Tcvn3Abc;
    }

    private static void ExtractFontsFromDxf(ReadOnlySpan<byte> bytes, Dictionary<string, string> output)
    {
        string text = Encoding.UTF8.GetString(bytes);
        using var sr = new StringReader(text);
        bool inStyleTable = false;
        bool inStyleRecord = false;

        while (true)
        {
            string? codeLine = sr.ReadLine();
            if (codeLine == null) break;
            string? valLine = sr.ReadLine();
            if (valLine == null) break;

            if (!int.TryParse(codeLine.Trim(), out int code)) continue;
            string val = valLine.Trim();

            if (code == 0)
            {
                if (val.Equals("TABLE", StringComparison.OrdinalIgnoreCase)) { inStyleRecord = false; }
                else if (val.Equals("ENDTAB", StringComparison.OrdinalIgnoreCase)) { inStyleTable = false; inStyleRecord = false; }
                else if (val.Equals("STYLE", StringComparison.OrdinalIgnoreCase)) { inStyleTable = true; inStyleRecord = true; }
                else { inStyleRecord = false; }
                continue;
            }

            if (code == 2 && !inStyleRecord && val.Equals("STYLE", StringComparison.OrdinalIgnoreCase))
            {
                inStyleTable = true;
                continue;
            }

            if (inStyleTable && inStyleRecord)
            {
                if (code is 3 or 4 && !string.IsNullOrWhiteSpace(val))
                {
                    string f = val.Contains('.') ? val : (val + ".shx");
                    AddCleanCandidate(output, f);
                }
                else if (code == 1000 && !string.IsNullOrWhiteSpace(val) &&
                         !val.Equals("ACAD", StringComparison.OrdinalIgnoreCase))
                {
                    AddCleanCandidate(output, val);
                }
            }
            else if (code is 1 or 3 && val.Contains('\\'))
            {
                foreach (Match m in AsciiMtextFontRegex.Matches(val))
                {
                    if (m.Groups.Count > 1) AddCleanCandidate(output, m.Groups[1].Value);
                }
            }
        }
    }

    private static string DetectDgnVersion(ReadOnlySpan<byte> span)
    {
        if (span.Length >= 8 && span[0] == 0xD0 && span[1] == 0xCF && span[2] == 0x11 && span[3] == 0xE0)
            return "MicroStation V8/CE DGN";
        return "MicroStation V7 DGN";
    }

    private static string ExtractFontsFromDwg(ReadOnlySpan<byte> dwg, Dictionary<string, string> output)
    {
        if (dwg.Length < 64) return "DWG";
        string magic = Encoding.ASCII.GetString(dwg.Slice(0, 6));
        string label = magic switch
        {
            "AC1032" => "DWG AC1032 (AutoCAD 2018–2026)",
            "AC1027" => "DWG AC1027 (AutoCAD 2013–2017)",
            "AC1024" => "DWG AC1024 (AutoCAD 2010–2012)",
            "AC1021" => "DWG AC1021 (AutoCAD 2007–2009)",
            "AC1018" => "DWG AC1018 (AutoCAD 2004–2006)",
            "AC1015" => "DWG AC1015 (AutoCAD 2000–2002)",
            "AC1014" => "DWG AC1014 (AutoCAD R14)",
            "AC1012" => "DWG AC1012 (AutoCAD R13)",
            _ => $"DWG ({magic})"
        };

        bool decompressedOk = false;
        if (magic is "AC1018" or "AC1024" or "AC1027" or "AC1032")
        {
            decompressedOk = TryExtractFromR18PlusSections(dwg, output);
        }

        // Fallback or supplement for R13/R14/R2000 (AC1012–AC1015) and R2007 (AC1021):
        if (!decompressedOk || output.Count == 0)
        {
            int rawCap = Math.Min(dwg.Length, 12 * 1024 * 1024);
            ExtractFontsFromRawBytes(dwg.Slice(0, rawCap), includeBitShifts: true, output);
        }

        return label;
    }

    private static bool TryExtractFromR18PlusSections(ReadOnlySpan<byte> dwg, Dictionary<string, string> output)
    {
        if (dwg.Length < 0x100 + 20) return false;

        Span<byte> hdr = stackalloc byte[0x6C];
        dwg.Slice(0x80, 0x6C).CopyTo(hdr);
        uint seed = 1;
        for (int i = 0; i < 0x6C; i++)
        {
            seed = seed * 0x343FDu + 0x269EC3u;
            hdr[i] ^= (byte)(seed >> 16);
        }

        // Verify "AcFssFcAJMB" decrypted header signature
        if (hdr[0] != (byte)'A' || hdr[1] != (byte)'c' || hdr[2] != (byte)'F' || hdr[3] != (byte)'s')
            return false;

        uint sectionMapId = ReadU32LE(hdr, 0x5C);
        ulong pageMapRelAddr = ReadU64LE(hdr, 0x54);
        if (pageMapRelAddr > (ulong)(dwg.Length - 0x100 - 20))
            return false;

        int pmOff = (int)(pageMapRelAddr + 0x100UL);
        uint pmType = ReadU32LE(dwg, pmOff);
        uint pmDecompSz = ReadU32LE(dwg, pmOff + 4);
        uint pmCompSz = ReadU32LE(dwg, pmOff + 8);
        uint pmCompType = ReadU32LE(dwg, pmOff + 12);

        if (pmType != 0x41630E3Bu && pmType != 0x4163003Bu) return false;
        if (pmDecompSz == 0 || pmDecompSz > 8 * 1024 * 1024) return false;
        if (pmOff + 20 + (long)pmCompSz > dwg.Length) return false;

        byte[] pmRaw = pmCompType == 2
            ? DecompressR18Lz77(dwg.Slice(pmOff + 20, (int)pmCompSz), (int)pmDecompSz)
            : dwg.Slice(pmOff + 20, (int)Math.Min(pmCompSz, pmDecompSz)).ToArray();

        var pages = new Dictionary<int, (int Offset, int Size)>();
        int pos = 0;
        long curFileOff = 0x100;
        while (pos + 8 <= pmRaw.Length)
        {
            int pid = ReadI32LE(pmRaw, pos);
            int psz = ReadI32LE(pmRaw, pos + 4);
            pos += 8;
            if (psz == 0) continue;
            long absSz = Math.Abs((long)psz);
            if (absSz <= 0 || absSz > dwg.Length) break;
            if (pid > 0 && curFileOff >= 0x100 && curFileOff < dwg.Length)
                pages[pid] = ((int)curFileOff, (int)absSz);
            curFileOff += absSz;
        }

        if (!pages.TryGetValue((int)sectionMapId, out var smPage))
            return false;
        if (smPage.Offset + 20 > dwg.Length)
            return false;

        uint smDecompSz = ReadU32LE(dwg, smPage.Offset + 4);
        uint smCompSz = ReadU32LE(dwg, smPage.Offset + 8);
        uint smCompType = ReadU32LE(dwg, smPage.Offset + 12);
        if (smDecompSz == 0 || smDecompSz > 8 * 1024 * 1024) return false;
        if (smPage.Offset + 20 + (long)smCompSz > dwg.Length) return false;

        byte[] smRaw = smCompType == 2
            ? DecompressR18Lz77(dwg.Slice(smPage.Offset + 20, (int)smCompSz), (int)smDecompSz)
            : dwg.Slice(smPage.Offset + 20, (int)Math.Min(smCompSz, smDecompSz)).ToArray();

        if (smRaw.Length < 20) return false;
        uint numDesc = ReadU32LE(smRaw, 0);
        if (numDesc > 512) return false;

        int p = 20;
        int totalDecompressedBytes = 0;
        const int MaxTotalDecompBytes = 36 * 1024 * 1024;
        bool scannedAnySection = false;

        for (uint d = 0; d < numDesc; d++)
        {
            if (p + 96 > smRaw.Length) break;
            uint pageCount = ReadU32LE(smRaw, p + 8);
            uint maxPageSize = ReadU32LE(smRaw, p + 12);
            uint compCode = ReadU32LE(smRaw, p + 20);

            int nameEnd = p + 32;
            while (nameEnd < p + 96 && smRaw[nameEnd] != 0) nameEnd++;
            string secName = Encoding.ASCII.GetString(smRaw, p + 32, nameEnd - (p + 32));
            p += 96;

            if (pageCount > 16384 || p + (long)pageCount * 16 > smRaw.Length)
                break;

            bool wantSection = secName.Equals("AcDb:AcDbObjects", StringComparison.OrdinalIgnoreCase) ||
                               secName.Equals("AcDb:Header", StringComparison.OrdinalIgnoreCase);

            if (!wantSection || maxPageSize == 0 || maxPageSize > 4 * 1024 * 1024)
            {
                p += (int)pageCount * 16;
                continue;
            }

            using var sectionStream = new MemoryStream();
            for (uint pg = 0; pg < pageCount; pg++)
            {
                int pgNum = ReadI32LE(smRaw, p);
                uint pgCompSz = ReadU32LE(smRaw, p + 4);
                p += 16;

                if (totalDecompressedBytes >= MaxTotalDecompBytes) continue;
                if (!pages.TryGetValue(pgNum, out var dataPg)) continue;
                if (dataPg.Offset + 32 + (long)pgCompSz > dwg.Length) continue;

                var compSlice = dwg.Slice(dataPg.Offset + 32, (int)pgCompSz);
                if (compCode == 2)
                {
                    byte[] dec = DecompressR18Lz77(compSlice, (int)maxPageSize);
                    sectionStream.Write(dec, 0, dec.Length);
                    totalDecompressedBytes += dec.Length;
                }
                else
                {
                    int rawLen = (int)Math.Min(pgCompSz, maxPageSize);
                    sectionStream.Write(compSlice.Slice(0, rawLen));
                    totalDecompressedBytes += rawLen;
                }
            }

            if (sectionStream.Length > 0)
            {
                scannedAnySection = true;
                byte[] secBytes = sectionStream.ToArray();
                ExtractFontsFromRawBytes(secBytes, includeBitShifts: true, output);
            }
        }

        return scannedAnySection;
    }

    /// <summary>
    /// Safe, bounds-checked AutoCAD R18 (2004–2026) LZ77 decompressor.
    /// </summary>
    public static byte[] DecompressR18Lz77(ReadOnlySpan<byte> src, int maxOut)
    {
        if (src.IsEmpty || maxOut <= 0) return Array.Empty<byte>();
        byte[] dst = new byte[maxOut];
        int si = 0, di = 0, n = src.Length;

        static int ReadExtended(ReadOnlySpan<byte> s, ref int idx, int initialLow, int addOffset, int maxAllowed)
        {
            long val = initialLow;
            if (val == 0)
            {
                if (idx >= s.Length) return 0;
                byte b = s[idx++];
                while (b == 0 && idx < s.Length)
                {
                    val += 255;
                    if (val > maxAllowed) return maxAllowed;
                    b = s[idx++];
                }
                val += b + addOffset;
                if (val > maxAllowed) return maxAllowed;
            }
            return (int)val;
        }

        byte op = src[si++];
        if ((op & 0xF0) == 0)
        {
            int lit = ((op & 0x0F) == 0 ? ReadExtended(src, ref si, 0, 15, maxOut) : (op & 0x0F)) + 3;
            int cnt = Math.Min(lit, Math.Min(n - si, maxOut - di));
            if (cnt > 0)
            {
                src.Slice(si, cnt).CopyTo(dst.AsSpan(di, cnt));
                si += cnt;
                di += cnt;
            }
            if (si >= n || di >= maxOut) return di == dst.Length ? dst : dst.AsSpan(0, di).ToArray();
            op = src[si++];
        }

        while (di < maxOut)
        {
            if (op == 0x11) break;

            int compBytes;
            int backOffset;
            int remLit;

            if (op is >= 0x10 and < 0x20)
            {
                compBytes = ((op & 0x07) == 0 ? ReadExtended(src, ref si, 0, 7, maxOut) : (op & 0x07)) + 2;
                if (si + 2 > n) break;
                byte b0 = src[si];
                byte b1 = src[si + 1];
                si += 2;
                backOffset = (((op & 0x08) << 11) | ((b0 >> 2) | (b1 << 6))) + 0x4000;
                remLit = b0 & 0x03;
            }
            else if (op is >= 0x20 and < 0x40)
            {
                compBytes = ((op & 0x1F) == 0 ? ReadExtended(src, ref si, 0, 31, maxOut) : (op & 0x1F)) + 2;
                if (si + 2 > n) break;
                byte b0 = src[si];
                byte b1 = src[si + 1];
                si += 2;
                backOffset = ((b0 >> 2) | (b1 << 6)) + 1;
                remLit = b0 & 0x03;
            }
            else if (op >= 0x40)
            {
                compBytes = (op >> 4) - 1;
                if (si >= n) break;
                byte b2 = src[si++];
                backOffset = (((op & 0x0C) >> 2) | (b2 << 2)) + 1;
                remLit = op & 0x03;
            }
            else
            {
                break;
            }

            if (compBytes <= 0) break;

            int srcPos = di - backOffset;
            int copyLen = Math.Min(compBytes, maxOut - di);
            if (srcPos >= 0)
            {
                for (int k = 0; k < copyLen; k++)
                    dst[di++] = dst[srcPos++];
            }
            else
            {
                di += copyLen;
            }

            if (di >= maxOut) break;

            if (remLit > 0)
            {
                int cnt = Math.Min(remLit, Math.Min(n - si, maxOut - di));
                if (cnt > 0)
                {
                    src.Slice(si, cnt).CopyTo(dst.AsSpan(di, cnt));
                    si += cnt;
                    di += cnt;
                }
                if (si >= n) break;
                op = src[si++];
            }
            else
            {
                if (si >= n) break;
                op = src[si++];
                if ((op & 0xF0) == 0)
                {
                    int lit = ((op & 0x0F) == 0 ? ReadExtended(src, ref si, 0, 15, maxOut) : (op & 0x0F)) + 3;
                    int cnt = Math.Min(lit, Math.Min(n - si, maxOut - di));
                    if (cnt > 0)
                    {
                        src.Slice(si, cnt).CopyTo(dst.AsSpan(di, cnt));
                        si += cnt;
                        di += cnt;
                    }
                    if (si >= n) break;
                    op = src[si++];
                }
            }
        }

        return di == dst.Length ? dst : dst.AsSpan(0, di).ToArray();
    }

    private static void ExtractFontsFromRawBytes(ReadOnlySpan<byte> data, bool includeBitShifts, Dictionary<string, string> output)
    {
        if (data.Length < 6) return;
        int maxShift = includeBitShifts ? 7 : 0;
        byte[]? shiftedBuf = includeBitShifts ? new byte[data.Length - 1] : null;

        for (int shift = 0; shift <= maxShift; shift++)
        {
            ReadOnlySpan<byte> cur;
            if (shift == 0)
            {
                cur = data;
            }
            else
            {
                int len = data.Length - 1;
                int rShift = 8 - shift;
                for (int i = 0; i < len; i++)
                {
                    shiftedBuf![i] = (byte)(((data[i] << shift) & 0xFF) | (data[i + 1] >> rShift));
                }
                cur = shiftedBuf.AsSpan(0, len);
            }

            ScanByteAlignedBufferForFonts(cur, output);
        }
    }

    private static void ScanByteAlignedBufferForFonts(ReadOnlySpan<byte> buf, Dictionary<string, string> output)
    {
        // Fast single-pass dot & backslash scanner (avoids allocating giant multi-MB strings for Regex!)
        int n = buf.Length;
        for (int i = 0; i < n - 3; i++)
        {
            byte b = buf[i];

            // 1. Check ASCII ".shx", ".ttf", ".otf", ".ttc", ".rsc" or ".Vn..."
            if (b == (byte)'.')
            {
                if (i + 3 < n && IsFontExtensionAscii(buf[i + 1], buf[i + 2], buf[i + 3]) &&
                    (i + 4 >= n || !IsAsciiWordChar(buf[i + 4])))
                {
                    int start = i - 1;
                    int minStart = Math.Max(0, i - 44);
                    while (start >= minStart && IsFontFileChar(buf[start])) start--;
                    start++;
                    int stemLen = i - start;
                    if (stemLen >= 2)
                    {
                        string found = Encoding.ASCII.GetString(buf.Slice(start, stemLen + 4));
                        AddCleanCandidate(output, found);
                    }
                }
                else if (i + 3 < n && (buf[i + 1] == 'V' || buf[i + 1] == 'v') && (buf[i + 2] == 'n' || buf[i + 2] == 'N') &&
                         IsAsciiLetter(buf[i + 3]) && (i == 0 || !IsAsciiWordChar(buf[i - 1])))
                {
                    int end = i + 4;
                    int maxEnd = Math.Min(n, i + 36);
                    while (end < maxEnd && (IsFontFileChar(buf[end]) || buf[end] == (byte)' ')) end++;
                    string fam = Encoding.ASCII.GetString(buf.Slice(i, end - i)).Trim();
                    AddCleanCandidate(output, fam);
                }
                // 2. Check UTF-16LE ".\0s\0h\0x\0" / ".\0t\0t\0f\0" / ".\0V\0n\0"
                else if (i + 7 < n && buf[i + 1] == 0)
                {
                    if (buf[i + 3] == 0 && buf[i + 5] == 0 && buf[i + 7] == 0 &&
                        IsFontExtensionAscii(buf[i + 2], buf[i + 4], buf[i + 6]) &&
                        (i + 9 >= n || buf[i + 9] != 0 || !IsAsciiWordChar(buf[i + 8])))
                    {
                        int start = i - 2;
                        int minStart = Math.Max(0, i - 88);
                        while (start >= minStart && buf[start + 1] == 0 && IsFontFileChar(buf[start])) start -= 2;
                        start += 2;
                        int charCount = (i - start) / 2;
                        if (charCount >= 2)
                        {
                            string found = Encoding.Unicode.GetString(buf.Slice(start, (charCount + 4) * 2));
                            AddCleanCandidate(output, found);
                        }
                    }
                    else if (i + 7 < n && buf[i + 3] == 0 && buf[i + 5] == 0 && buf[i + 7] == 0 &&
                             (buf[i + 2] == 'V' || buf[i + 2] == 'v') && (buf[i + 4] == 'n' || buf[i + 4] == 'N') &&
                             IsAsciiLetter(buf[i + 6]))
                    {
                        int end = i + 8;
                        int maxEnd = Math.Min(n - 1, i + 72);
                        while (end < maxEnd && buf[end + 1] == 0 && (IsFontFileChar(buf[end]) || buf[end] == (byte)' ')) end += 2;
                        string fam = Encoding.Unicode.GetString(buf.Slice(i, end - i)).Trim();
                        AddCleanCandidate(output, fam);
                    }
                }
            }
            // 3. Check ASCII "VNI-..." or UTF-16LE "V\0N\0I\0-\0..."
            else if ((b == (byte)'V' || b == (byte)'v') && (i == 0 || !IsAsciiWordChar(buf[i - 1])))
            {
                if (i + 5 < n && (buf[i + 1] == 'N' || buf[i + 1] == 'n') && (buf[i + 2] == 'I' || buf[i + 2] == 'i') &&
                    buf[i + 3] == '-' && IsAsciiLetter(buf[i + 4]))
                {
                    int end = i + 5;
                    int maxEnd = Math.Min(n, i + 36);
                    while (end < maxEnd && (IsFontFileChar(buf[end]) || buf[end] == (byte)' ')) end++;
                    string fam = Encoding.ASCII.GetString(buf.Slice(i, end - i)).Trim();
                    AddCleanCandidate(output, fam);
                }
                else if (i + 9 < n && buf[i + 1] == 0 &&
                         (buf[i + 2] == 'N' || buf[i + 2] == 'n') && buf[i + 3] == 0 &&
                         (buf[i + 4] == 'I' || buf[i + 4] == 'i') && buf[i + 5] == 0 &&
                         buf[i + 6] == '-' && buf[i + 7] == 0 &&
                         IsAsciiLetter(buf[i + 8]) && buf[i + 9] == 0)
                {
                    int end = i + 10;
                    int maxEnd = Math.Min(n - 1, i + 72);
                    while (end < maxEnd && buf[end + 1] == 0 && (IsFontFileChar(buf[end]) || buf[end] == (byte)' ')) end += 2;
                    string fam = Encoding.Unicode.GetString(buf.Slice(i, end - i)).Trim();
                    AddCleanCandidate(output, fam);
                }
            }
            // 4. Check MTEXT inline font override "\fFontName|b..." or "\FFontFile;" (ASCII & UTF-16LE)
            else if (b == (byte)'\\')
            {
                if (i + 5 < n && (buf[i + 1] == 'f' || buf[i + 1] == 'F') && (IsAsciiLetter(buf[i + 2]) || buf[i + 2] == '.'))
                {
                    int end = i + 3;
                    int maxEnd = Math.Min(n, i + 46);
                    while (end < maxEnd && (IsFontFileChar(buf[end]) || buf[end] == (byte)' ')) end++;
                    if (end < n && (buf[end] == (byte)'|' || buf[end] == (byte)';') && (end - (i + 2)) >= 3)
                    {
                        if (buf[end] != (byte)'|' || (end + 2 < n && IsMtextFormatFlag(buf[end + 1]) && IsAsciiDigit(buf[end + 2])))
                        {
                            string fam = Encoding.ASCII.GetString(buf.Slice(i + 2, end - (i + 2))).Trim();
                            AddCleanCandidate(output, fam);
                        }
                    }
                }
                else if (i + 10 < n && buf[i + 1] == 0 && (buf[i + 2] == 'f' || buf[i + 2] == 'F') && buf[i + 3] == 0 &&
                         (IsAsciiLetter(buf[i + 4]) || buf[i + 4] == '.') && buf[i + 5] == 0)
                {
                    int end = i + 6;
                    int maxEnd = Math.Min(n - 1, i + 92);
                    while (end < maxEnd && buf[end + 1] == 0 && (IsFontFileChar(buf[end]) || buf[end] == (byte)' ')) end += 2;
                    if (end + 1 < n && buf[end + 1] == 0 && (buf[end] == (byte)'|' || buf[end] == (byte)';') && (end - (i + 4)) >= 6)
                    {
                        if (buf[end] != (byte)'|' || (end + 5 < n && buf[end + 3] == 0 && buf[end + 5] == 0 &&
                                                      IsMtextFormatFlag(buf[end + 2]) && IsAsciiDigit(buf[end + 4])))
                        {
                            string fam = Encoding.Unicode.GetString(buf.Slice(i + 4, end - (i + 4))).Trim();
                            AddCleanCandidate(output, fam);
                        }
                    }
                }
            }
        }
    }

    private static bool IsFontExtensionAscii(byte c1, byte c2, byte c3)
    {
        byte l1 = (byte)(c1 | 0x20), l2 = (byte)(c2 | 0x20), l3 = (byte)(c3 | 0x20);
        return (l1 == 's' && l2 == 'h' && l3 == 'x') ||
               (l1 == 't' && l2 == 't' && (l3 == 'f' || l3 == 'c')) ||
               (l1 == 'o' && l2 == 't' && l3 == 'f') ||
               (l1 == 'r' && l2 == 's' && l3 == 'c');
    }

    private static bool IsAsciiLetter(byte b) => (b >= 'A' && b <= 'Z') || (b >= 'a' && b <= 'z');
    private static bool IsAsciiDigit(byte b) => b >= '0' && b <= '9';
    private static bool IsAsciiWordChar(byte b) => IsAsciiLetter(b) || IsAsciiDigit(b) || b == '_';
    private static bool IsFontFileChar(byte b) => IsAsciiWordChar(b) || b == '-' || b == '.';
    private static bool IsMtextFormatFlag(byte b)
    {
        byte l = (byte)(b | 0x20);
        return l is (byte)'b' or (byte)'i' or (byte)'c' or (byte)'p';
    }

    private static void AddCleanCandidate(Dictionary<string, string> dict, string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return;
        string s = raw.Trim().Trim('"', '\'', ';', ',');
        if (s.Contains('\\') || s.Contains('/'))
            s = Path.GetFileName(s);
        if (!IsPlausibleFontReference(s)) return;
        if (!dict.ContainsKey(s)) dict[s] = s;
    }

    private static bool IsPlausibleFontReference(string s)
    {
        if (string.IsNullOrWhiteSpace(s) || s.Length < 2 || s.Length > 48) return false;
        if (s.StartsWith("..", StringComparison.Ordinal) || s.StartsWith("-", StringComparison.Ordinal)) return false;

        int letters = 0;
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c < 0x20 || c > 0x7E) return false;
            if (c is ':' or '*' or '?' or '"' or '<' or '>' or '|' or '\\' or '/') return false;
            if (char.IsLetter(c)) letters++;
        }
        return letters >= 2;
    }

    private static bool TryInspectActiveCadCom(
        string processName,
        out string fullPath,
        out string docName,
        out string activeFont,
        List<string> allStyleFonts)
    {
        fullPath = string.Empty;
        docName = string.Empty;
        activeFont = string.Empty;
        if (string.IsNullOrWhiteSpace(processName)) return false;

        string[] progIds;
        if (processName.Contains("zwcad", StringComparison.OrdinalIgnoreCase))
            progIds = new[] { "ZWCAD.Application" };
        else if (processName.Contains("gcad", StringComparison.OrdinalIgnoreCase) || processName.Contains("gstar", StringComparison.OrdinalIgnoreCase))
            progIds = new[] { "GstarCAD.Application" };
        else if (processName.Contains("bricscad", StringComparison.OrdinalIgnoreCase))
            progIds = new[] { "BricscadApp.AcadApplication" };
        else if (processName.Contains("acad", StringComparison.OrdinalIgnoreCase) || processName.Contains("autocad", StringComparison.OrdinalIgnoreCase) || processName.Contains("civil", StringComparison.OrdinalIgnoreCase))
            progIds = new[] { "AutoCAD.Application", "AutoCAD.Application.26", "AutoCAD.Application.25", "AutoCAD.Application.24", "AutoCAD.Application.23", "AutoCAD.Application.22" };
        else
            return false;

        object? app = null;
        foreach (string pid in progIds)
        {
            app = NativeMethods.TryGetActiveComObject(pid);
            if (app != null) break;
        }
        if (app == null) return false;

        object? doc = null;
        object? activeStyle = null;
        object? styles = null;
        try
        {
            doc = GetComProp(app, "ActiveDocument");
            if (doc == null) return false;

            fullPath = GetComProp(doc, "FullName") as string ?? string.Empty;
            docName = GetComProp(doc, "Name") as string ?? string.Empty;

            activeStyle = GetComProp(doc, "ActiveTextStyle");
            if (activeStyle != null)
            {
                activeFont = ExtractBestFontFromComTextStyle(activeStyle);
                if (!string.IsNullOrWhiteSpace(activeFont)) allStyleFonts.Add(activeFont);
            }

            styles = GetComProp(doc, "TextStyles");
            if (styles != null && GetComProp(styles, "Count") is int count && count > 0)
            {
                int limit = Math.Min(count, 128);
                for (int i = 0; i < limit; i++)
                {
                    object? st = null;
                    try
                    {
                        st = styles.GetType().InvokeMember("Item", BindingFlags.InvokeMethod | BindingFlags.GetProperty, null, styles, new object[] { i });
                        if (st != null)
                        {
                            ExtractAllFontsFromComTextStyle(st, allStyleFonts);
                        }
                    }
                    catch { }
                    finally { ReleaseCom(st); }
                }
            }
            return true;
        }
        catch
        {
            return false;
        }
        finally
        {
            ReleaseCom(styles);
            ReleaseCom(activeStyle);
            ReleaseCom(doc);
            ReleaseCom(app);
        }
    }

    private static string ExtractBestFontFromComTextStyle(object styleObj)
    {
        string typeFace = TryInvokeGetFontTypeFace(styleObj);
        if (!string.IsNullOrWhiteSpace(typeFace)) return typeFace;
        string fontFile = GetComProp(styleObj, "FontFile") as string ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(fontFile)) return Path.GetFileName(fontFile);
        string bigFont = GetComProp(styleObj, "BigFontFile") as string ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(bigFont)) return Path.GetFileName(bigFont);
        return GetComProp(styleObj, "Name") as string ?? string.Empty;
    }

    private static void ExtractAllFontsFromComTextStyle(object styleObj, List<string> target)
    {
        string tf = TryInvokeGetFontTypeFace(styleObj);
        if (!string.IsNullOrWhiteSpace(tf)) target.Add(tf);
        if (GetComProp(styleObj, "FontFile") is string ff && !string.IsNullOrWhiteSpace(ff))
            target.Add(Path.GetFileName(ff));
        if (GetComProp(styleObj, "BigFontFile") is string bf && !string.IsNullOrWhiteSpace(bf))
            target.Add(Path.GetFileName(bf));
    }

    private static string TryInvokeGetFontTypeFace(object styleObj)
    {
        try
        {
            object?[] args = { string.Empty, false, false, 0, 0 };
            var mod = new ParameterModifier(5);
            for (int i = 0; i < 5; i++) mod[i] = true;
            styleObj.GetType().InvokeMember("GetFont", BindingFlags.InvokeMethod, null, styleObj, args, new[] { mod }, null, null);
            return args[0] as string ?? string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    private static object? GetComProp(object target, string propName)
    {
        try { return target.GetType().InvokeMember(propName, BindingFlags.GetProperty, null, target, null); }
        catch { return null; }
    }

    private static void ReleaseCom(object? obj)
    {
        if (obj != null && Marshal.IsComObject(obj))
        {
            try { Marshal.ReleaseComObject(obj); } catch { }
        }
    }

    public static string ExtractDrawingTokenFromTitle(string? windowTitle)
    {
        if (string.IsNullOrWhiteSpace(windowTitle)) return string.Empty;
        var mBracket = TitleBracketPathRegex.Match(windowTitle);
        if (mBracket.Success) return mBracket.Groups[1].Value.Trim();

        var mDirect = TitleDirectFileRegex.Match(windowTitle);
        if (mDirect.Success) return mDirect.Groups[1].Value.Trim();

        return string.Empty;
    }

    private static string ResolveDrawingPathFromTitleAndSystem(string windowTitle, string comDocName)
    {
        string token = !string.IsNullOrWhiteSpace(comDocName) ? comDocName.Trim() : ExtractDrawingTokenFromTitle(windowTitle);
        if (string.IsNullOrWhiteSpace(token))
            token = ExtractDrawingTokenFromTitle(windowTitle);
        if (string.IsNullOrWhiteSpace(token))
            return string.Empty;

        if (Path.IsPathRooted(token) && File.Exists(token))
            return token;

        string fileNameOnly = Path.GetFileName(token);
        if (string.IsNullOrWhiteSpace(fileNameOnly)) return string.Empty;

        // 1. Check Windows Recent Shell Links (%APPDATA%\Microsoft\Windows\Recent\*.lnk)
        try
        {
            string recentDir = Environment.GetFolderPath(Environment.SpecialFolder.Recent);
            if (!string.IsNullOrEmpty(recentDir) && Directory.Exists(recentDir))
            {
                string[] candidateLnks =
                {
                    Path.Combine(recentDir, fileNameOnly + ".lnk"),
                    Path.Combine(recentDir, Path.GetFileNameWithoutExtension(fileNameOnly) + ".lnk")
                };
                foreach (string lnk in candidateLnks)
                {
                    if (File.Exists(lnk) && TryResolveLnkTarget(lnk, out string target) &&
                        string.Equals(Path.GetFileName(target), fileNameOnly, StringComparison.OrdinalIgnoreCase) && File.Exists(target))
                    {
                        return target;
                    }
                }
            }
        }
        catch { }

        // 2. Check AutoCAD / ZWCAD / GstarCAD / BricsCAD Registry Recent File Lists
        string? regMatch = TryFindInCadRegistryMru(fileNameOnly);
        if (!string.IsNullOrEmpty(regMatch)) return regMatch;

        // 3. Check Desktop and Documents top-level directories
        foreach (var folder in new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.MyDocuments })
        {
            try
            {
                string dir = Environment.GetFolderPath(folder);
                if (!string.IsNullOrEmpty(dir))
                {
                    string p = Path.Combine(dir, fileNameOnly);
                    if (File.Exists(p)) return p;
                }
            }
            catch { }
        }

        return string.Empty;
    }

    private static string? TryFindInCadRegistryMru(string fileNameOnly)
    {
        string[] roots =
        {
            @"SOFTWARE\Autodesk\AutoCAD",
            @"SOFTWARE\ZWSOFT\ZWCAD",
            @"SOFTWARE\Gstarsoft\GstarCAD",
            @"SOFTWARE\Bricsys\BricsCAD"
        };

        foreach (string rootPath in roots)
        {
            try
            {
                using var root = Registry.CurrentUser.OpenSubKey(rootPath, writable: false);
                if (root == null) continue;
                string? found = SearchRegistryMruRecursive(root, fileNameOnly, depth: 0);
                if (!string.IsNullOrEmpty(found)) return found;
            }
            catch { }
        }
        return null;
    }

    private static string? SearchRegistryMruRecursive(RegistryKey key, string fileNameOnly, int depth)
    {
        if (depth > 4) return null;
        foreach (string subName in key.GetSubKeyNames())
        {
            try
            {
                using var sub = key.OpenSubKey(subName, writable: false);
                if (sub == null) continue;
                if (subName.Contains("Recent File List", StringComparison.OrdinalIgnoreCase) ||
                    subName.Equals("File History", StringComparison.OrdinalIgnoreCase))
                {
                    foreach (string vn in sub.GetValueNames())
                    {
                        if (sub.GetValue(vn) is string path &&
                            string.Equals(Path.GetFileName(path), fileNameOnly, StringComparison.OrdinalIgnoreCase) &&
                            File.Exists(path))
                        {
                            return path;
                        }
                    }
                }
                else
                {
                    string? nested = SearchRegistryMruRecursive(sub, fileNameOnly, depth + 1);
                    if (!string.IsNullOrEmpty(nested)) return nested;
                }
            }
            catch { }
        }
        return null;
    }

    /// <summary>Pure managed MS-SHLLINK (.lnk) target path extractor (zero COM Shell32 dependency).</summary>
    private static bool TryResolveLnkTarget(string lnkPath, out string targetPath)
    {
        targetPath = string.Empty;
        try
        {
            byte[] b = File.ReadAllBytes(lnkPath);
            if (b.Length < 78 || ReadU32LE(b, 0) != 0x0000004Cu) return false;

            uint flags = ReadU32LE(b, 20);
            int pos = 76;
            if ((flags & 0x01) != 0) // HasLinkTargetIDList
            {
                if (pos + 2 > b.Length) return false;
                ushort idListSize = (ushort)(b[pos] | (b[pos + 1] << 8));
                pos += 2 + idListSize;
            }
            if ((flags & 0x02) == 0 || pos < 0 || pos + 28 > b.Length) return false; // HasLinkInfo

            uint linkInfoSize = ReadU32LE(b, pos);
            uint linkInfoHeaderSize = ReadU32LE(b, pos + 4);
            uint linkInfoFlags = ReadU32LE(b, pos + 8);
            if ((linkInfoFlags & 0x01) == 0 || (ulong)pos + linkInfoSize > (ulong)b.Length) return false; // VolumeIDAndLocalBasePath

            if (linkInfoHeaderSize >= 0x24 && pos + 32 <= b.Length)
            {
                uint uniOff = ReadU32LE(b, pos + 28);
                if (uniOff > 0 && (ulong)pos + uniOff + 2 <= (ulong)b.Length)
                {
                    int abs = pos + (int)uniOff;
                    int end = abs;
                    while (end + 1 < b.Length && (b[end] != 0 || b[end + 1] != 0)) end += 2;
                    targetPath = Encoding.Unicode.GetString(b, abs, end - abs);
                    if (!string.IsNullOrWhiteSpace(targetPath)) return true;
                }
            }

            uint localOff = ReadU32LE(b, pos + 16);
            if (localOff > 0 && (ulong)pos + localOff < (ulong)b.Length)
            {
                int absAnsi = pos + (int)localOff;
                int end = absAnsi;
                while (end < b.Length && b[end] != 0) end++;
                targetPath = Encoding.Default.GetString(b, absAnsi, end - absAnsi);
                return !string.IsNullOrWhiteSpace(targetPath);
            }
        }
        catch { }
        return false;
    }

    private static string? TryGetProcessExecutablePath(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return null;
        try
        {
            NativeMethods.GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid == 0) return null;
            using var proc = Process.GetProcessById((int)pid);
            return proc.MainModule?.FileName;
        }
        catch
        {
            return null;
        }
    }

    private static int ReadI32LE(ReadOnlySpan<byte> b, int o) =>
        b[o] | (b[o + 1] << 8) | (b[o + 2] << 16) | (b[o + 3] << 24);

    private static uint ReadU32LE(ReadOnlySpan<byte> b, int o) =>
        (uint)(b[o] | (b[o + 1] << 8) | (b[o + 2] << 16) | (b[o + 3] << 24));

    private static ulong ReadU64LE(ReadOnlySpan<byte> b, int o) =>
        ReadU32LE(b, o) | ((ulong)ReadU32LE(b, o + 4) << 32);
}
