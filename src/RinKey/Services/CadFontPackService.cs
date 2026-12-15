using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.Win32;
using RinKey.Core;
using RinKey.Interop;

namespace RinKey.Services;

public sealed class CadFontInstallReport
{
    public bool Success { get; init; }
    public int InstalledTtfCount { get; init; }
    public int InstalledShxCount { get; init; }
    public List<string> TargetCadDirectories { get; init; } = new();
    public List<string> UnresolvedFonts { get; init; } = new();
    public string SummaryMessage { get; init; } = string.Empty;
}

/// <summary>
/// Manages missing CAD font detection, SHA-256-verified Vietnamese CAD Font Pack auto-downloading,
/// Windows TrueType installation, and automatic deployment of .SHX fonts into AutoCAD / ZWCAD / GstarCAD / BricsCAD Support folders.
/// </summary>
public static class CadFontPackService
{
    // Pinned SHA-256 Vietnamese Engineering CAD Font Pack (350 fonts: 246 SHX + 104 TCVN3/VNI/Unicode TTF)
    public const string PrimaryCadFontPackUrl = "https://iic.huce.edu.vn/assets/tai-lieu/bo-font-cad-tieng-viet-iic.zip";
    public const string PrimaryCadFontPackSha256 = "7f9a363fabb3fcf30bfd8c049d1c1f583841e4dd3799857d274dc33ac866e514";

    private static readonly HttpClient SharedHttp = new() { Timeout = TimeSpan.FromSeconds(75) };

    // Standard Autodesk English/ISO SHX fonts shipped inside AutoCAD\Fonts (never flag as missing Vietnamese fonts)
    private static readonly HashSet<string> StandardAutoCadBuiltInShx = new(StringComparer.OrdinalIgnoreCase)
    {
        "txt", "simplex", "romans", "romand", "romanc", "romant", "italic", "italicc", "italict",
        "isocp", "isocp2", "isocp3", "isoct", "isoct2", "isoct3", "monotxt", "complex",
        "gothice", "gothicg", "gothici", "greeks", "greekc", "scripts", "scriptc",
        "syastro", "symap", "symath", "symeteo", "symusic", "ltypeshp", "acaderef",
        "amgdt", "amgdtans", "dim", "hand1", "spec_bar", "spec_sl", "special",
        "times", "timesout", "euroroman", "panose", "chineset", "extfont", "extfont2",
        "gbcbig", "gbeitc", "gbenor", "whgdtxt", "whgtxt", "whtgtxt", "whtmtxt", "gdt"
    };

    // Known 8.3 DOS TTF filename stem -> Real TrueType Family Name in the Vietnamese CAD Font Pack
    private static readonly Dictionary<string, string> DosStemToFamilyMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["vntime"] = ".VnTime", ["vntimeb"] = ".VnTime", ["vntimei"] = ".VnTime", ["vntimebi"] = ".VnTime",
        ["vhtime"] = ".VnTimeH", ["vhtimeb"] = ".VnTimeH", ["vhtimei"] = ".VnTimeH", ["vhtimebi"] = ".VnTimeH",
        ["vnarial"] = ".VnArial", ["vnarialb"] = ".VnArial", ["vnariali"] = ".VnArial", ["vnariabi"] = ".VnArial",
        ["vnarialn"] = ".VnArial Narrow", ["vnarianb"] = ".VnArial Narrow", ["vnariani"] = ".VnArial Narrow",
        ["vharial"] = ".VnArialH", ["vharialb"] = ".VnArialH", ["vhariali"] = ".VnArialH", ["vhariabi"] = ".VnArialH",
        ["vharialn"] = ".VnArial NarrowH",
        ["vnavan"] = ".VnAvant", ["vnavanb"] = ".VnAvant", ["vnavani"] = ".VnAvant", ["vnavanbi"] = ".VnAvant",
        ["vhavan"] = ".VnAvantH", ["vhavanb"] = ".VnAvantH", ["vhavani"] = ".VnAvantH", ["vhavanbi"] = ".VnAvantH",
        ["vnantiq"] = ".VnBook-Antiqua", ["vnantiqb"] = ".VnBook-Antiqua", ["vhantiq"] = ".VnBook-AntiquaH",
        ["vnblack"] = ".VnBlack", ["vhblack"] = ".VnBlackH",
        ["vncentn"] = ".VnCentury Schoolbook", ["vncentb"] = ".VnCentury Schoolbook", ["vncenti"] = ".VnCentury Schoolbook", ["vncentbi"] = ".VnCentury Schoolbook",
        ["vhcentn"] = ".VnCentury SchoolbookH", ["vhcentb"] = ".VnCentury SchoolbookH", ["vhcenti"] = ".VnCentury SchoolbookH", ["vhcentbi"] = ".VnCentury SchoolbookH",
        ["vncour"] = ".VnCourier New", ["vncourb"] = ".VnCourier New", ["vncouri"] = ".VnCourier New", ["vncourbi"] = ".VnCourier New",
        ["vncour2"] = ".VnCourier", ["vhcour"] = ".VnCourier NewH", ["vhcourb"] = ".VnCourier NewH",
        ["vnhelvs"] = ".VnHelvetIns", ["vhhels"] = ".VnHelvetInsH",
        ["vnlucida"] = ".VnLucida sans",
        ["vnuniv"] = ".VnUniverse", ["vhuniv"] = ".VnUniverseH",

        ["vtimesn"] = "VNI-Times", ["vtimesb"] = "VNI-Times", ["vtimesi"] = "VNI-Times", ["vtimesb0"] = "VNI-Times",
        ["vhelven"] = "VNI-Helve", ["vhelveb"] = "VNI-Helve", ["vhelvei"] = "VNI-Helve", ["vhelveb2"] = "VNI-Helve",
        ["vhelvcn"] = "VNI-Helve-Condense", ["vhelvcb"] = "VNI-Helve-Condense", ["vhelvci"] = "VNI-Helve-Condense", ["vhelvcb2"] = "VNI-Helve-Condense",
        ["vavon"] = "VNI-Avo", ["vavob"] = "VNI-Avo", ["vavoi"] = "VNI-Avo", ["vavobi"] = "VNI-Avo",
        ["vaptimn"] = "VNI-Aptima", ["vaptimb"] = "VNI-Aptima", ["vaptimi"] = "VNI-Aptima", ["vaptimb2"] = "VNI-Aptima",
        ["vbodon"] = "VNI-Bodon", ["vbodonb"] = "VNI-Bodon", ["vbodoni0"] = "VNI-Bodon", ["vbodonb2"] = "VNI-Bodon",
        ["vbookmn"] = "VNI-Book", ["vbookmb"] = "VNI-Book", ["vbookmi"] = "VNI-Book", ["vbookmb2"] = "VNI-Book",
        ["vcentn"] = "VNI-Centur", ["vcentb"] = "VNI-Centur", ["vcenti"] = "VNI-Centur", ["vcentbi"] = "VNI-Centur",
        ["vcouri"] = "VNI-Couri", ["vcourib"] = "VNI-Couri", ["vcourii"] = "VNI-Couri", ["vcouribi"] = "VNI-Couri",
        ["vgaramn"] = "VNI-Garam", ["vgaramb"] = "VNI-Garam", ["vgarami"] = "VNI-Garam", ["vgaramb2"] = "VNI-Garam",
        ["vpalati0"] = "VNI-Palatin", ["vpalati2"] = "VNI-Palatin", ["vpalati"] = "VNI-Palatin", ["vpalabi"] = "VNI-Palatin",
        ["vswisec"] = "VNI-Swiss-Condense", ["vswisc"] = "VNI-Swiss-Condense",
        ["vuniver"] = "VNI-Univer",
        ["vnaround"] = "VNI-Arial Rounded"
    };

    public static string GetRinKeyCadFontsDirectory()
    {
        string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RinKey", "CadFonts");
        try { Directory.CreateDirectory(dir); } catch { }
        return dir;
    }

    public static string GetCachedPackZipPath()
    {
        string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RinKey", "Cache");
        try { Directory.CreateDirectory(dir); } catch { }
        return Path.Combine(dir, "bo-font-cad-tieng-viet-iic.zip");
    }

    public static string ResolveFriendlyNameOrFile(string fileName)
    {
        string stem = CadFontEngine.StripKnownFontFileExtension(fileName);
        if (DosStemToFamilyMap.TryGetValue(stem, out string? fam))
            return fam;
        return fileName;
    }

    public static bool IsStandardBuiltInCadShx(string nameOrFile)
    {
        string stem = CadFontEngine.StripKnownFontFileExtension(nameOrFile);
        return StandardAutoCadBuiltInShx.Contains(stem);
    }

    public static void PopulateMissingStatus(
        IList<CadDetectedFontInfo> fonts,
        string? drawingDir = null,
        string? runningCadExePath = null,
        IEnumerable<string>? extraCadSearchDirs = null)
    {
        if (fonts == null || fonts.Count == 0) return;

        var installedTtfKeys = BuildInstalledWindowsFontKeySet();
        var installedShxStems = BuildInstalledCadShxStemSet(drawingDir, runningCadExePath, extraCadSearchDirs);

        for (int i = 0; i < fonts.Count; i++)
        {
            var f = fonts[i];
            if (f.IsShxOrRsc)
            {
                string stem = CadFontEngine.StripKnownFontFileExtension(f.RawReference);
                bool present = StandardAutoCadBuiltInShx.Contains(stem) || installedShxStems.Contains(stem);
                f.IsMissing = !present;
                f.AvailableInAutoPack = f.IsMissing && IsLikelyAvailableInVietnameseCadPack(f);
            }
            else
            {
                string rawStem = CadFontEngine.StripKnownFontFileExtension(f.RawReference);
                string normKey = NormalizeFontLookupKey(f.NormalizedName);
                string rawKey = NormalizeFontLookupKey(rawStem);
                bool present = (!string.IsNullOrEmpty(normKey) && installedTtfKeys.Contains(normKey)) ||
                               (!string.IsNullOrEmpty(rawKey) && installedTtfKeys.Contains(rawKey)) ||
                               (DosStemToFamilyMap.TryGetValue(rawStem, out string? mappedFam) &&
                                installedTtfKeys.Contains(NormalizeFontLookupKey(mappedFam)));
                f.IsMissing = !present;
                f.AvailableInAutoPack = f.IsMissing && IsLikelyAvailableInVietnameseCadPack(f);
            }
        }
    }

    private static bool IsLikelyAvailableInVietnameseCadPack(CadDetectedFontInfo f)
    {
        string stem = CadFontEngine.StripKnownFontFileExtension(f.RawReference);
        if (DosStemToFamilyMap.ContainsKey(stem)) return true;

        string norm = f.NormalizedName.Trim();
        if (norm.StartsWith(".Vn", StringComparison.OrdinalIgnoreCase) ||
            norm.StartsWith("VNI-", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (f.IsShxOrRsc && f.DetectedEncoding is Models.CharacterEncodingType.Tcvn3Abc
            or Models.CharacterEncodingType.VniWindows
            or Models.CharacterEncodingType.BkHcm1)
        {
            return true;
        }

        return FontManagerService.GoogleFontsCatalog.Any(g =>
            NormalizeFontLookupKey(g.Family) == NormalizeFontLookupKey(norm));
    }

    private static HashSet<string> BuildInstalledWindowsFontKeySet()
    {
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var item in FontManagerService.EnumerateInstalledFonts())
            {
                AddNormalizedFontVariants(keys, item.Family);
                if (!string.IsNullOrEmpty(item.FilePath))
                    AddNormalizedFontVariants(keys, Path.GetFileNameWithoutExtension(item.FilePath));
            }
        }
        catch { }

        string[] fontDirs =
        {
            Environment.GetFolderPath(Environment.SpecialFolder.Fonts),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\Fonts")
        };
        foreach (string dir in fontDirs)
        {
            try
            {
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) continue;
                foreach (string file in Directory.EnumerateFiles(dir))
                {
                    string ext = Path.GetExtension(file);
                    if (!ext.Equals(".ttf", StringComparison.OrdinalIgnoreCase) &&
                        !ext.Equals(".otf", StringComparison.OrdinalIgnoreCase) &&
                        !ext.Equals(".ttc", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    string stem = Path.GetFileNameWithoutExtension(file);
                    AddNormalizedFontVariants(keys, stem);
                    if (DosStemToFamilyMap.TryGetValue(stem, out string? mapped))
                        AddNormalizedFontVariants(keys, mapped);
                }
            }
            catch { }
        }

        return keys;
    }

    private static HashSet<string> BuildInstalledCadShxStemSet(
        string? drawingDir,
        string? runningCadExePath,
        IEnumerable<string>? extraCadSearchDirs)
    {
        var stems = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var searchDirs = DiscoverAllCadFontSearchDirectories(drawingDir, runningCadExePath);
        if (extraCadSearchDirs != null)
        {
            foreach (string d in extraCadSearchDirs)
            {
                if (!string.IsNullOrWhiteSpace(d)) searchDirs.Add(d);
            }
        }

        foreach (string dir in searchDirs)
        {
            try
            {
                if (!Directory.Exists(dir)) continue;
                foreach (string f in Directory.EnumerateFiles(dir))
                {
                    string ext = Path.GetExtension(f);
                    if (ext.Equals(".shx", StringComparison.OrdinalIgnoreCase) ||
                        ext.Equals(".rsc", StringComparison.OrdinalIgnoreCase))
                    {
                        stems.Add(Path.GetFileNameWithoutExtension(f));
                    }
                }
            }
            catch { }
        }
        return stems;
    }

    public static HashSet<string> DiscoverAllCadFontSearchDirectories(string? drawingDir = null, string? runningCadExePath = null)
    {
        var dirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(drawingDir) && Directory.Exists(drawingDir))
            dirs.Add(drawingDir);

        string rkDir = GetRinKeyCadFontsDirectory();
        if (Directory.Exists(rkDir)) dirs.Add(rkDir);

        if (!string.IsNullOrWhiteSpace(runningCadExePath))
        {
            string? exeDir = Path.GetDirectoryName(runningCadExePath);
            if (!string.IsNullOrEmpty(exeDir))
            {
                AddIfExists(dirs, Path.Combine(exeDir, "Fonts"));
                AddIfExists(dirs, Path.Combine(exeDir, "Support"));
            }
        }

        // User %APPDATA% Support directories (AutoCAD, Civil 3D, ZWCAD, GstarCAD, BricsCAD)
        foreach (string sup in DiscoverUserCadSupportDirectories())
            dirs.Add(sup);

        // Program Files CAD\Fonts directories (read-only lookup)
        foreach (var pfFolder in new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 })
        {
            try
            {
                string pf = Environment.GetFolderPath(pfFolder);
                if (string.IsNullOrEmpty(pf) || !Directory.Exists(pf)) continue;

                foreach (string vendor in new[] { "Autodesk", "ZWSOFT", "Gstarsoft", "Bricsys" })
                {
                    string vDir = Path.Combine(pf, vendor);
                    if (!Directory.Exists(vDir)) continue;
                    foreach (string prodDir in Directory.EnumerateDirectories(vDir))
                    {
                        AddIfExists(dirs, Path.Combine(prodDir, "Fonts"));
                        AddIfExists(dirs, Path.Combine(prodDir, "Support"));
                    }
                }
            }
            catch { }
        }

        // Also include paths from AutoCAD profile "ACAD" support search path in HKCU
        foreach (string regDir in ReadAutoCadRegistrySupportPaths())
            AddIfExists(dirs, regDir);

        return dirs;
    }

    public static List<string> DiscoverWritableCadSupportDirectories(string? runningCadExePath = null)
    {
        var targets = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void TryAddWritable(string dir)
        {
            if (string.IsNullOrWhiteSpace(dir) || !seen.Add(dir)) return;
            try
            {
                Directory.CreateDirectory(dir);
                string probe = Path.Combine(dir, $".rinkey_probe_{Guid.NewGuid():N}.tmp");
                File.WriteAllBytes(probe, Array.Empty<byte>());
                File.Delete(probe);
                targets.Add(dir);
            }
            catch { }
        }

        // 1. Always install into RinKey's dedicated CadFonts directory (registered into AutoCAD HKCU profile paths)
        string rkCadFonts = GetRinKeyCadFontsDirectory();
        TryAddWritable(rkCadFonts);

        // 2. All user %APPDATA% CAD Support folders (no Admin elevation needed, natively searched by AutoCAD/ZWCAD/GstarCAD/BricsCAD!)
        foreach (string sup in DiscoverUserCadSupportDirectories())
            TryAddWritable(sup);

        // 3. Running CAD's Fonts directory if RinKey has write permission (e.g. running as Admin or user-installed CAD)
        if (!string.IsNullOrWhiteSpace(runningCadExePath))
        {
            string? exeDir = Path.GetDirectoryName(runningCadExePath);
            if (!string.IsNullOrEmpty(exeDir))
            {
                string fontsDir = Path.Combine(exeDir, "Fonts");
                if (Directory.Exists(fontsDir)) TryAddWritable(fontsDir);
            }
        }

        RegisterFolderInAutoCadSupportPath(rkCadFonts);
        return targets;
    }

    private static List<string> DiscoverUserCadSupportDirectories()
    {
        var list = new List<string>();
        try
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            if (string.IsNullOrEmpty(appData) || !Directory.Exists(appData)) return list;

            string[] vendorRoots =
            {
                Path.Combine(appData, "Autodesk"),
                Path.Combine(appData, "ZWSOFT"),
                Path.Combine(appData, "Gstarsoft"),
                Path.Combine(appData, "Bricsys")
            };

            foreach (string root in vendorRoots)
            {
                if (!Directory.Exists(root)) continue;
                CollectSupportSubdirs(root, list, depth: 0);
            }
        }
        catch { }
        return list;
    }

    private static void CollectSupportSubdirs(string current, List<string> results, int depth)
    {
        if (depth > 4) return;
        try
        {
            foreach (string sub in Directory.EnumerateDirectories(current))
            {
                string name = Path.GetFileName(sub);
                if (name.Equals("Support", StringComparison.OrdinalIgnoreCase))
                    results.Add(sub);
                else
                    CollectSupportSubdirs(sub, results, depth + 1);
            }
        }
        catch { }
    }

    private static List<string> ReadAutoCadRegistrySupportPaths()
    {
        var list = new List<string>();
        try
        {
            using var acadRoot = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Autodesk\AutoCAD", writable: false);
            if (acadRoot == null) return list;
            foreach (string rVer in acadRoot.GetSubKeyNames())
            {
                using var rKey = acadRoot.OpenSubKey(rVer, writable: false);
                if (rKey == null) continue;
                foreach (string prod in rKey.GetSubKeyNames())
                {
                    using var profiles = rKey.OpenSubKey($@"{prod}\Profiles", writable: false);
                    if (profiles == null) continue;
                    foreach (string prof in profiles.GetSubKeyNames())
                    {
                        using var gen = profiles.OpenSubKey($@"{prof}\General", writable: false);
                        if (gen?.GetValue("ACAD") is string acadPaths && !string.IsNullOrWhiteSpace(acadPaths))
                        {
                            foreach (string part in acadPaths.Split(';', StringSplitOptions.RemoveEmptyEntries))
                            {
                                string expanded = Environment.ExpandEnvironmentVariables(part.Trim());
                                if (!string.IsNullOrEmpty(expanded)) list.Add(expanded);
                            }
                        }
                    }
                }
            }
        }
        catch { }
        return list;
    }

    private static void RegisterFolderInAutoCadSupportPath(string folderToRegister)
    {
        if (string.IsNullOrWhiteSpace(folderToRegister)) return;
        try
        {
            using var acadRoot = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Autodesk\AutoCAD", writable: false);
            if (acadRoot == null) return;
            foreach (string rVer in acadRoot.GetSubKeyNames())
            {
                using var rKey = acadRoot.OpenSubKey(rVer, writable: false);
                if (rKey == null) continue;
                foreach (string prod in rKey.GetSubKeyNames())
                {
                    using var profiles = rKey.OpenSubKey($@"{prod}\Profiles", writable: false);
                    if (profiles == null) continue;
                    foreach (string prof in profiles.GetSubKeyNames())
                    {
                        try
                        {
                            using var gen = profiles.OpenSubKey($@"{prof}\General", writable: true);
                            if (gen?.GetValue("ACAD") is string acadPaths && !string.IsNullOrWhiteSpace(acadPaths))
                            {
                                var parts = acadPaths.Split(';', StringSplitOptions.RemoveEmptyEntries);
                                bool exists = parts.Any(p =>
                                    string.Equals(Environment.ExpandEnvironmentVariables(p.Trim()).TrimEnd('\\'),
                                        folderToRegister.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase));
                                if (!exists)
                                {
                                    var kind = gen.GetValueKind("ACAD");
                                    string updated = acadPaths.TrimEnd(';') + ";" + folderToRegister;
                                    gen.SetValue("ACAD", updated, kind);
                                }
                            }
                        }
                        catch { }
                    }
                }
            }
        }
        catch { }
    }

    public static async Task<CadFontInstallReport> DownloadAndInstallCadFontsAsync(
        IReadOnlyList<CadDetectedFontInfo>? missingFonts,
        bool installFullPack,
        string? drawingDir = null,
        string? runningCadExePath = null,
        bool copyShxToDrawingDir = false,
        IProgress<string>? progress = null)
    {
        try
        {
            if (!installFullPack && missingFonts != null && !missingFonts.Any(f => f.IsMissing))
            {
                return new CadFontInstallReport
                {
                    Success = true,
                    SummaryMessage = "Tất cả font của bản vẽ đã được cài đặt đầy đủ trên máy."
                };
            }

            string zipPath = await EnsureVerifiedCadFontPackCachedAsync(progress);
            var targetShxDirs = DiscoverWritableCadSupportDirectories(runningCadExePath);
            if (copyShxToDrawingDir && !string.IsNullOrWhiteSpace(drawingDir) && Directory.Exists(drawingDir))
            {
                if (!targetShxDirs.Contains(drawingDir, StringComparer.OrdinalIgnoreCase))
                    targetShxDirs.Add(drawingDir);
            }

            progress?.Report("Đang giải nén và cài đặt Font vào Windows Fonts & thư mục Support CAD...");
            var report = await Task.Run(() => InstallCadFontsFromArchiveOrFolder(
                zipPath, missingFonts, installAllInSource: installFullPack, targetShxDirs));

            // If specific missing fonts included Google Fonts (e.g., Be Vietnam Pro, Roboto), install them too!
            if (missingFonts != null && !installFullPack)
            {
                int googleInstalled = 0;
                var resolvedGoogleNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var mf in missingFonts)
                {
                    if (!mf.IsMissing || mf.IsShxOrRsc) continue;
                    var gf = FontManagerService.GoogleFontsCatalog.FirstOrDefault(g =>
                        NormalizeFontLookupKey(g.Family) == NormalizeFontLookupKey(mf.NormalizedName));
                    if (gf != null)
                    {
                        progress?.Report($"Đang tải thêm font Unicode '{gf.Family}' từ Google Fonts...");
                        var (ok, _) = await FontManagerService.DownloadAndInstallGoogleFontAsync(gf);
                        if (ok)
                        {
                            googleInstalled++;
                            resolvedGoogleNames.Add(mf.NormalizedName);
                            resolvedGoogleNames.Add(gf.Family);
                        }
                    }
                }

                if (googleInstalled > 0)
                {
                    var remaining = report.UnresolvedFonts
                        .Where(u => !resolvedGoogleNames.Contains(u))
                        .ToList();
                    int totalTtf = report.InstalledTtfCount + googleInstalled;
                    report = new CadFontInstallReport
                    {
                        Success = report.Success || totalTtf > 0 || report.InstalledShxCount > 0,
                        InstalledShxCount = report.InstalledShxCount,
                        InstalledTtfCount = totalTtf,
                        TargetCadDirectories = report.TargetCadDirectories,
                        UnresolvedFonts = remaining,
                        SummaryMessage =
                            $"Đã cài đặt thành công {report.InstalledShxCount} font CAD (.SHX) và {totalTtf} font hệ thống (.TTF/.OTF, gồm {googleInstalled} font Google Fonts)." +
                            (remaining.Count > 0 ? $"\nCòn {remaining.Count} font chưa có trong kho: {string.Join(", ", remaining)}" : "")
                    };
                }
            }

            CadDrawingFontScanner.InvalidateCachesAfterInstall();
            return report;
        }
        catch (Exception ex)
        {
            return new CadFontInstallReport
            {
                Success = false,
                SummaryMessage = $"Không thể tải tự động bộ Font CAD: {ex.Message}\nBạn có thể bấm 'Cài từ file .ZIP / Thư mục' để cài ngoại tuyến."
            };
        }
    }

    private const int MaxFontArchiveBytes = 32 * 1024 * 1024;

    private static async Task<string> EnsureVerifiedCadFontPackCachedAsync(IProgress<string>? progress)
    {
        // 1. Check if an already-verified cached pack exists in %LOCALAPPDATA%\RinKey\Cache
        string cacheZip = GetCachedPackZipPath();
        if (File.Exists(cacheZip))
        {
            try
            {
                var fi = new FileInfo(cacheZip);
                if (fi.Length > 0 && fi.Length <= MaxFontArchiveBytes)
                {
                    byte[] existing = await File.ReadAllBytesAsync(cacheZip);
                    if (string.Equals(FontManagerService.ComputeSha256Hex(existing), PrimaryCadFontPackSha256, StringComparison.OrdinalIgnoreCase))
                        return cacheZip;
                }
            }
            catch { }
        }

        // 2. Check if an offline bundle exists beside RinKey.exe
        string appDir = SystemService.GetApplicationDirectory();
        foreach (string localName in new[] { "bo-font-cad-tieng-viet-iic.zip", "CadFontPack.zip" })
        {
            try
            {
                string localPath = Path.Combine(appDir, localName);
                if (File.Exists(localPath))
                {
                    var fi = new FileInfo(localPath);
                    if (fi.Length > 0 && fi.Length <= MaxFontArchiveBytes)
                    {
                        byte[] localBytes = await File.ReadAllBytesAsync(localPath);
                        if (string.Equals(FontManagerService.ComputeSha256Hex(localBytes), PrimaryCadFontPackSha256, StringComparison.OrdinalIgnoreCase))
                            return localPath;
                    }
                }
            }
            catch { }
        }

        // 3. Download from verified engineering font repository with strict 32 MB streaming cap & SHA-256 checksum
        progress?.Report("Đang tải gói 350 Font CAD Tiếng Việt tiêu chuẩn (.SHX + TCVN3 .Vn + VNI)...");
        using var req = new HttpRequestMessage(HttpMethod.Get, PrimaryCadFontPackUrl);
        req.Headers.UserAgent.ParseAdd($"RinKey/{SystemService.CurrentVersion}");
        using var resp = await SharedHttp.SendAsync(req, HttpCompletionOption.ResponseHeadersRead);
        resp.EnsureSuccessStatusCode();

        if (resp.Content.Headers.ContentLength.HasValue && resp.Content.Headers.ContentLength.Value > MaxFontArchiveBytes)
            throw new InvalidDataException("Kích thước gói Font CAD vượt quá giới hạn an toàn 32 MB.");

        await using var netStream = await resp.Content.ReadAsStreamAsync();
        byte[] data = await ReadStreamBoundedAsync(netStream, MaxFontArchiveBytes);
        string actualHash = FontManagerService.ComputeSha256Hex(data);
        if (!string.Equals(actualHash, PrimaryCadFontPackSha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Mã kiểm tra toàn vẹn SHA-256 của gói Font CAD không khớp. Đã chặn cài đặt để bảo vệ máy!");

        string tmpZip = $"{cacheZip}.{Environment.ProcessId}.{Guid.NewGuid():N}.part";
        try
        {
            await File.WriteAllBytesAsync(tmpZip, data);
            File.Move(tmpZip, cacheZip, overwrite: true);
        }
        finally
        {
            try { if (File.Exists(tmpZip)) File.Delete(tmpZip); } catch { }
        }
        return cacheZip;
    }

    public static CadFontInstallReport InstallCadFontsFromArchiveOrFolder(
        string zipOrFolderPath,
        IReadOnlyList<CadDetectedFontInfo>? missingFonts,
        bool installAllInSource,
        IList<string>? targetShxDirs = null,
        bool installTtfToWindows = true)
    {
        targetShxDirs ??= DiscoverWritableCadSupportDirectories();

        var wantedShxStems = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var wantedTtfKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (!installAllInSource && missingFonts != null)
        {
            foreach (var mf in missingFonts)
            {
                if (!mf.IsMissing) continue;
                if (mf.IsShxOrRsc)
                {
                    string shxStem = CadFontEngine.StripKnownFontFileExtension(mf.RawReference);
                    if (!string.IsNullOrEmpty(shxStem)) wantedShxStems.Add(shxStem);
                }
                else
                {
                    string stem = CadFontEngine.StripKnownFontFileExtension(mf.RawReference);
                    AddNormalizedFontVariants(wantedTtfKeys, mf.NormalizedName);
                    AddNormalizedFontVariants(wantedTtfKeys, stem);
                    if (DosStemToFamilyMap.TryGetValue(stem, out string? fam))
                        AddNormalizedFontVariants(wantedTtfKeys, fam);
                }
            }
        }

        int candidateCount = 0;
        int installedTtf = 0;
        int installedShx = 0;
        var matchedTtfKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var matchedShxStems = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        ForEachCandidateFont(zipOrFolderPath, (fileName, readBytesLazy) =>
        {
            candidateCount++;
            string ext = Path.GetExtension(fileName).ToLowerInvariant();
            string stem = CadFontEngine.StripKnownFontFileExtension(fileName);

            if (ext is ".shx" or ".rsc")
            {
                // Lazy filter BEFORE opening/decompressing SHX stream!
                if (!installAllInSource && !wantedShxStems.Contains(stem))
                    return;

                byte[]? bytes = readBytesLazy();
                if (bytes == null || bytes.Length < 8) return;

                bool copiedAny = false;
                foreach (string shxDir in targetShxDirs)
                {
                    try
                    {
                        Directory.CreateDirectory(shxDir);
                        string dest = Path.Combine(shxDir, fileName);
                        File.WriteAllBytes(dest, bytes);
                        copiedAny = true;
                    }
                    catch { }
                }

                if (copiedAny)
                {
                    installedShx++;
                    matchedShxStems.Add(stem);
                }
            }
            else if (installTtfToWindows && ext is ".ttf" or ".otf" or ".ttc")
            {
                byte[]? bytes = readBytesLazy();
                if (bytes == null || bytes.Length < 64) return;

                FontManagerService.TryReadTrueTypeFontNames(bytes, out string fam, out string full);
                string famKey = NormalizeFontLookupKey(fam);
                string fullKey = NormalizeFontLookupKey(full);
                string stemKey = NormalizeFontLookupKey(stem);

                if (!installAllInSource)
                {
                    bool match = (!string.IsNullOrEmpty(famKey) && wantedTtfKeys.Contains(famKey)) ||
                                 (!string.IsNullOrEmpty(fullKey) && wantedTtfKeys.Contains(fullKey)) ||
                                 (!string.IsNullOrEmpty(stemKey) && wantedTtfKeys.Contains(stemKey));
                    if (!match) return;
                }

                var (ok, _, _, _) = FontManagerService.InstallFontBytes(bytes, fileName, broadcastChange: false);
                if (ok)
                {
                    installedTtf++;
                    if (!string.IsNullOrEmpty(famKey)) matchedTtfKeys.Add(famKey);
                    if (!string.IsNullOrEmpty(fullKey)) matchedTtfKeys.Add(fullKey);
                    if (!string.IsNullOrEmpty(stemKey)) matchedTtfKeys.Add(stemKey);
                }
            }
        });

        if (candidateCount == 0)
        {
            return new CadFontInstallReport
            {
                Success = false,
                TargetCadDirectories = targetShxDirs.ToList(),
                SummaryMessage = "Không tìm thấy tệp font (.shx, .ttf, .otf) nào trong nguồn đã chọn."
            };
        }

        if (installedTtf > 0)
            NativeMethods.BroadcastFontChange();

        var unresolved = new List<string>();
        if (!installAllInSource && missingFonts != null)
        {
            foreach (var mf in missingFonts)
            {
                if (!mf.IsMissing) continue;
                if (mf.IsShxOrRsc)
                {
                    string stem = CadFontEngine.StripKnownFontFileExtension(mf.RawReference);
                    if (!matchedShxStems.Contains(stem)) unresolved.Add(mf.NormalizedName);
                }
                else
                {
                    string k = NormalizeFontLookupKey(mf.NormalizedName);
                    string sk = NormalizeFontLookupKey(CadFontEngine.StripKnownFontFileExtension(mf.RawReference));
                    if ((!string.IsNullOrEmpty(k) && matchedTtfKeys.Contains(k)) ||
                        (!string.IsNullOrEmpty(sk) && matchedTtfKeys.Contains(sk)))
                    {
                        continue;
                    }
                    unresolved.Add(mf.NormalizedName);
                }
            }
        }

        CadDrawingFontScanner.InvalidateCachesAfterInstall();

        bool anyInstalled = installedTtf > 0 || installedShx > 0;
        string cadDirsText = targetShxDirs.Count > 0
            ? string.Join("\n   • ", targetShxDirs.Take(4))
            : GetRinKeyCadFontsDirectory();

        string msg = anyInstalled
            ? $"✅ Đã cài đặt thành công {installedTtf} font Windows (.TTF/.OTF) và {installedShx} font bản vẽ CAD (.SHX)!\n\n" +
              $"📂 Thư mục Support CAD đã đồng bộ:\n   • {cadDirsText}\n\n" +
              "💡 Lưu ý: Nếu bản vẽ AutoCAD đang mở sẵn từ trước khi cài font, hãy Lưu rồi Đóng & Mở lại bản vẽ (hoặc khởi động lại AutoCAD / gõ REGEN) để AutoCAD nạp font Tiếng Việt mới thay cho font simplex.shx."
            : "Không tìm thấy font phù hợp cần cài mới (hoặc các font đã được cài đặt sẵn trên máy).";

        if (unresolved.Count > 0)
        {
            msg += $"\n\n⚠ Còn {unresolved.Count} font đặc thù riêng chưa có trong gói tiêu chuẩn: {string.Join(", ", unresolved.Take(8))}. Bạn có thể chọn thư mục/ZIP chứa font riêng của đơn vị để cài bổ sung.";
        }

        return new CadFontInstallReport
        {
            Success = anyInstalled,
            InstalledTtfCount = installedTtf,
            InstalledShxCount = installedShx,
            TargetCadDirectories = targetShxDirs.ToList(),
            UnresolvedFonts = unresolved,
            SummaryMessage = msg
        };
    }

    private static void ForEachCandidateFont(string zipOrFolderPath, Action<string, Func<byte[]?>> visitor)
    {
        var seenFile = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (Directory.Exists(zipOrFolderPath))
        {
            foreach (string file in Directory.EnumerateFiles(zipOrFolderPath, "*.*", SearchOption.AllDirectories))
            {
                string ext = Path.GetExtension(file).ToLowerInvariant();
                if (ext is not (".shx" or ".rsc" or ".ttf" or ".otf" or ".ttc")) continue;
                string fn = Path.GetFileName(file);
                if (!seenFile.Add(fn)) continue;
                string captured = file;
                visitor(fn, () => TryReadFileBounded(captured, MaxFontArchiveBytes));
            }
        }
        else if (File.Exists(zipOrFolderPath) && Path.GetExtension(zipOrFolderPath).Equals(".zip", StringComparison.OrdinalIgnoreCase))
        {
            using var fs = new FileStream(zipOrFolderPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var za = new ZipArchive(fs, ZipArchiveMode.Read);
            long totalDecompressed = 0;
            const long MaxTotalZipDecompressed = 128L * 1024 * 1024;

            foreach (var e in za.Entries)
            {
                if (totalDecompressed >= MaxTotalZipDecompressed) break;
                string fn = Path.GetFileName(e.FullName);
                if (string.IsNullOrWhiteSpace(fn) || fn.StartsWith("._", StringComparison.Ordinal)) continue;
                string ext = Path.GetExtension(fn).ToLowerInvariant();
                if (ext is not (".shx" or ".rsc" or ".ttf" or ".otf" or ".ttc")) continue;
                if (!seenFile.Add(fn)) continue;

                var entryRef = e;
                visitor(fn, () =>
                {
                    try
                    {
                        using var es = entryRef.Open();
                        if (TryReadStreamBounded(es, MaxFontArchiveBytes, out byte[] data))
                        {
                            totalDecompressed += data.Length;
                            return totalDecompressed <= MaxTotalZipDecompressed ? data : null;
                        }
                    }
                    catch { }
                    return null;
                });
            }
        }
        else if (File.Exists(zipOrFolderPath))
        {
            string ext = Path.GetExtension(zipOrFolderPath).ToLowerInvariant();
            if (ext is ".shx" or ".rsc" or ".ttf" or ".otf" or ".ttc")
            {
                string fn = Path.GetFileName(zipOrFolderPath);
                visitor(fn, () => TryReadFileBounded(zipOrFolderPath, MaxFontArchiveBytes));
            }
        }
    }

    private static byte[]? TryReadFileBounded(string path, int maxBytes)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            if (fs.Length <= 0 || fs.Length > maxBytes) return null;
            return TryReadStreamBounded(fs, maxBytes, out byte[] data) ? data : null;
        }
        catch
        {
            return null;
        }
    }

    private static bool TryReadStreamBounded(Stream stream, int maxBytes, out byte[] data)
    {
        data = Array.Empty<byte>();
        using var ms = new MemoryStream();
        byte[] chunk = new byte[65536];
        int total = 0;
        while (true)
        {
            int n = stream.Read(chunk, 0, chunk.Length);
            if (n <= 0) break;
            total += n;
            if (total > maxBytes) return false;
            ms.Write(chunk, 0, n);
        }
        if (total == 0) return false;
        data = ms.ToArray();
        return true;
    }

    private static async Task<byte[]> ReadStreamBoundedAsync(Stream stream, int maxBytes)
    {
        using var ms = new MemoryStream();
        byte[] chunk = new byte[65536];
        int total = 0;
        while (true)
        {
            int n = await stream.ReadAsync(chunk.AsMemory(0, chunk.Length)).ConfigureAwait(false);
            if (n <= 0) break;
            total += n;
            if (total > maxBytes)
                throw new InvalidDataException("Kích thước gói dữ liệu vượt quá giới hạn an toàn 32 MB.");
            ms.Write(chunk, 0, n);
        }
        return ms.ToArray();
    }

    private static void AddNormalizedFontVariants(HashSet<string> set, string? rawName)
    {
        if (string.IsNullOrWhiteSpace(rawName)) return;
        string k = NormalizeFontLookupKey(rawName);
        if (!string.IsNullOrEmpty(k)) set.Add(k);
    }

    public static string NormalizeFontLookupKey(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return string.Empty;
        string s = CadFontEngine.StripKnownFontFileExtension(name.Trim());

        // Strip common trailing style qualifiers (" Bold Italic", "-Bold", " Regular", " Medium", " Normal")
        string[] suffixes =
        {
            "-bold-italic", " bold italic", "-bold", " bold", "-italic", " italic",
            " regular", "-regular", " medium", " normal"
        };
        bool stripped = true;
        while (stripped)
        {
            stripped = false;
            foreach (string suf in suffixes)
            {
                if (s.Length > suf.Length + 2 && s.EndsWith(suf, StringComparison.OrdinalIgnoreCase))
                {
                    s = s.Substring(0, s.Length - suf.Length).Trim();
                    stripped = true;
                }
            }
        }

        var sb = new System.Text.StringBuilder(s.Length);
        foreach (char c in s)
        {
            if (c is ' ' or '-' or '_' or '.') continue;
            sb.Append(char.ToLowerInvariant(c));
        }
        return sb.ToString();
    }

    private static void AddIfExists(HashSet<string> set, string dir)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(dir) && Directory.Exists(dir))
                set.Add(dir);
        }
        catch { }
    }
}
