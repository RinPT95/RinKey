using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Win32;
using RinKey.Core;
using RinKey.Interop;
using RinKey.Models;

namespace RinKey.Services;

public sealed class InstalledFontItem
{
    public string Family { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public string RegistryValueName { get; set; } = string.Empty;
    public CharacterEncodingType Encoding { get; set; } = CharacterEncodingType.Unicode;
    public bool PerUser { get; set; }
    public bool IsProtected { get; set; }

    public string EncodingDisplay => EncodingConverter.GetEncodingDisplayName(Encoding);
    public string ScopeDisplay => IsProtected ? "Hệ thống (Bảo vệ)" : (PerUser ? "Người dùng" : "Hệ thống");
}

public sealed record GoogleFontItem(
    string Family, string Category, string License, string RepoPath, string Sha256)
{
    public string DisplayLabel => Family;
    public override string ToString() => DisplayLabel;
}

public static class FontManagerService
{
    private const string FontsRegKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Fonts";
    private static readonly Regex RegSuffixRegex = new(@"\s*\((TrueType|OpenType|All res|VGA res|8514 res)\)\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly string[] ProtectedSystemFonts =
    {
        "Segoe UI", "Tahoma", "Arial", "Times New Roman", "Courier New",
        "Consolas", "Calibri", "Cambria", "Candara", "Corbel", "Constantia",
        "Verdana", "Georgia", "Trebuchet MS", "Impact", "Comic Sans MS",
        "Lucida Console", "Lucida Sans Unicode", "Microsoft Sans Serif",
        "MS Sans Serif", "MS Serif", "Marlett", "Symbol", "Webdings",
        "Wingdings", "Segoe MDL2 Assets", "Segoe Fluent Icons", "Yu Gothic",
        "Malgun Gothic", "Microsoft YaHei", "SimSun", "Nirmala UI",
        "Ebrima", "Gadugi"
    };

    public static readonly GoogleFontItem[] GoogleFontsCatalog =
    {
        new("Be Vietnam Pro", "Sans", "OFL", "ofl/bevietnampro/BeVietnamPro-Regular.ttf", "cd1ef6e9d7db28ad5cdb88a65ccbe693870e60d340b791f349d248342b4fe4c3"),
        new("Inter", "Sans", "OFL", "ofl/inter/Inter%5Bopsz%2Cwght%5D.ttf", "29160a80ff49ddcab2c97711247e08b1fab27a484a329ce8b813d820dc559031"),
        new("Roboto", "Sans", "OFL", "ofl/roboto/Roboto%5Bwdth%2Cwght%5D.ttf", "d7598e12c5dbef095ff8272cfc55da0250bd07fbdecbac8a530b9b277872a134"),
        new("Open Sans", "Sans", "OFL", "ofl/opensans/OpenSans%5Bwdth%2Cwght%5D.ttf", "36643644f318a812aab2d2ed3bb98f8cf0872527f835fe9398d95fe6b9adb878"),
        new("Montserrat", "Sans", "OFL", "ofl/montserrat/Montserrat%5Bwght%5D.ttf", "0f7b311b2f3279e4eef9b2f968bcdbab6e28f4daeb1f049f4f278a902bcd82f7"),
        new("Nunito", "Sans", "OFL", "ofl/nunito/Nunito%5Bwght%5D.ttf", "bb55a5ca5c2042335b3991af27c4d0705d0ef41cac6164ac737fd8f2a1e85207"),
        new("Quicksand", "Sans", "OFL", "ofl/quicksand/Quicksand%5Bwght%5D.ttf", "39c9b64223561f56aaff6062a6f04063c4fc86809ad6768722c06614d977e1cc"),
        new("Mulish", "Sans", "OFL", "ofl/mulish/Mulish%5Bwght%5D.ttf", "00f1105796291a2fdda117a0fc7f25d8e68f8010cdbb34a411f60b3bd57717ac"),
        new("Lexend", "Sans", "OFL", "ofl/lexend/Lexend%5Bwght%5D.ttf", "3add53e641fbc81da64da4bb254285e2831b52b029527bc0714e2b9610832ee6"),
        new("Plus Jakarta Sans", "Sans", "OFL", "ofl/plusjakartasans/PlusJakartaSans%5Bwght%5D.ttf", "89b3fb38aa0d275d7a731d0d817a4f1622b316b4d7fbdedcf02ee9099ff68bc8"),
        new("Lora", "Serif", "OFL", "ofl/lora/Lora%5Bwght%5D.ttf", "822a6621ccbe8d97d20ac88c1c41f5615c9c2c202eaa75f272cd452aac6475a7"),
        new("Merriweather", "Serif", "OFL", "ofl/merriweather/Merriweather%5Bopsz%2Cwdth%2Cwght%5D.ttf", "d0ed0e359e396af7ad05e73dffd11a3a4c326ea0d0283c56bd9361cb2cc86a96"),
        new("Playfair Display", "Serif", "OFL", "ofl/playfairdisplay/PlayfairDisplay%5Bwght%5D.ttf", "c40f2293766a503bc70cce9e512ef844a4ccb7cbcde792fe2ea31d191917d8d6"),
        new("Noto Serif", "Serif", "OFL", "ofl/notoserif/NotoSerif%5Bwdth%2Cwght%5D.ttf", "4d8e6761424656867019081a1a01336f3cb086982682698714054fc33f782713"),
        new("JetBrains Mono", "Mono", "OFL", "ofl/jetbrainsmono/JetBrainsMono%5Bwght%5D.ttf", "48715a42ec242c21e9f02692891e147d022299a52e48d5e413e1a942193ffeda"),
        new("Space Mono", "Mono", "OFL", "ofl/spacemono/SpaceMono-Regular.ttf", "95837e182baeeada83368f7748db28357f0a1b75c6b84ff7065b5edf933c8e18"),
        new("Dancing Script", "Handwriting", "OFL", "ofl/dancingscript/DancingScript%5Bwght%5D.ttf", "21808625578fe8d8cd10cb684be546dca077b27cd03a53a2f1ec11dc743c924c"),
        new("Pacifico", "Display", "OFL", "ofl/pacifico/Pacifico-Regular.ttf", "5b6c0d5334a7bf77dea52b975c5a0c408878c0f7115ed5b6fb151f634b7bf701")
    };

    private static readonly HttpClient SharedHttp = new() { Timeout = TimeSpan.FromSeconds(45) };

    public static bool IsProtectedSystemFont(string family)
    {
        if (string.IsNullOrWhiteSpace(family)) return false;
        string trimmed = family.Trim();
        for (int i = 0; i < ProtectedSystemFonts.Length; i++)
        {
            string p = ProtectedSystemFonts[i];
            if (trimmed.Equals(p, StringComparison.OrdinalIgnoreCase)) return true;
            if (trimmed.Length > p.Length && trimmed.StartsWith(p, StringComparison.OrdinalIgnoreCase) && trimmed[p.Length] == ' ') return true;
        }
        return false;
    }

    public static CharacterEncodingType ClassifyFontEncoding(string family, string fileName)
    {
        var cadDefault = new CadSettings();
        if (!string.IsNullOrWhiteSpace(family))
        {
            var byFam = CadFontEngine.ClassifyFontName(family, cadDefault);
            if (byFam.HasValue) return byFam.Value;
        }
        if (!string.IsNullOrWhiteSpace(fileName))
        {
            var byFile = CadFontEngine.ClassifyFontName(Path.GetFileName(fileName), cadDefault);
            if (byFile.HasValue) return byFile.Value;
        }
        return CharacterEncodingType.Unicode;
    }

    public static List<InstalledFontItem> EnumerateInstalledFonts()
    {
        var result = new List<InstalledFontItem>(300);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string sysFontsDir = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        string userFontsDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\Fonts");
        ReadFontsFromHive(Registry.CurrentUser, true, userFontsDir, seen, result);
        ReadFontsFromHive(Registry.LocalMachine, false, sysFontsDir, seen, result);
        result.Sort((a, b) => string.Compare(a.Family, b.Family, StringComparison.OrdinalIgnoreCase));
        return result;
    }

    private static void ReadFontsFromHive(RegistryKey hive, bool perUser, string defaultDir, HashSet<string> seen, List<InstalledFontItem> output)
    {
        try
        {
            using var key = hive.OpenSubKey(FontsRegKey, writable: false);
            if (key == null) return;
            foreach (string valName in key.GetValueNames())
            {
                if (key.GetValue(valName) is not string rawFile || string.IsNullOrWhiteSpace(rawFile)) continue;
                string fullPath = Path.IsPathRooted(rawFile) ? rawFile : Path.Combine(defaultDir, rawFile);
                string family = RegSuffixRegex.Replace(valName, string.Empty).Trim();
                if (string.IsNullOrEmpty(family)) family = Path.GetFileNameWithoutExtension(fullPath);
                if (!seen.Add($"{family}|{fullPath}")) continue;
                output.Add(new InstalledFontItem
                {
                    Family = family, FilePath = fullPath, RegistryValueName = valName,
                    Encoding = ClassifyFontEncoding(family, fullPath), PerUser = perUser,
                    IsProtected = IsProtectedSystemFont(family)
                });
            }
        }
        catch { }
    }

    private const string GoogleFontsPinnedRef = "4662aa00aa3cbe69de11428b65ead922c2ab9683";

    public static (bool Success, string Message) InstallFontFile(string sourcePath, bool broadcastChange = true)
    {
        try
        {
            if (!File.Exists(sourcePath)) return (false, "Không tìm thấy tệp font.");
            string ext = Path.GetExtension(sourcePath).ToLowerInvariant();
            if (ext is not (".ttf" or ".otf" or ".ttc")) return (false, $"Định dạng '{ext}' không được hỗ trợ (chỉ nhận .ttf, .otf, .ttc).");
            string userFontsDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\Fonts");
            Directory.CreateDirectory(userFontsDir);
            string fileName = Path.GetFileName(sourcePath);
            string destPath = Path.Combine(userFontsDir, fileName);

            bool sameFile = string.Equals(Path.GetFullPath(sourcePath), Path.GetFullPath(destPath), StringComparison.OrdinalIgnoreCase);
            bool alreadyIdentical = sameFile || AreFilesIdentical(sourcePath, destPath);
            if (!alreadyIdentical)
            {
                bool existed = File.Exists(destPath);
                if (existed)
                {
                    try { NativeMethods.RemoveFontResource(destPath); } catch { }
                }
                try
                {
                    File.Copy(sourcePath, destPath, overwrite: true);
                }
                catch
                {
                    if (existed) { try { NativeMethods.AddFontResource(destPath); } catch { } }
                    throw;
                }
            }

            string displayName = ResolveTrueTypeDisplayNameFromFile(destPath, fileName);
            string suffix = ext == ".otf" ? "(OpenType)" : "(TrueType)";
            if (!alreadyIdentical && NativeMethods.AddFontResource(destPath) == 0)
            {
                if (!sameFile) { try { File.Delete(destPath); } catch { } }
                return (false, $"Tệp font '{fileName}' không hợp lệ hoặc bị hỏng.");
            }
            using (var key = Registry.CurrentUser.CreateSubKey(FontsRegKey)) key?.SetValue($"{displayName} {suffix}", destPath, RegistryValueKind.String);
            if (broadcastChange) NativeMethods.BroadcastFontChange();
            return (true, $"Đã cài đặt font '{displayName}' thành công!");
        }
        catch (Exception ex) { return (false, $"Lỗi cài đặt font: {ex.Message}"); }
    }

    public static (bool Success, string RegisteredName, string DestPath, string Message) InstallFontBytes(
        byte[] data, string fileName, bool broadcastChange = true)
    {
        try
        {
            if (data == null || data.Length < 64)
                return (false, string.Empty, string.Empty, "Dữ liệu font rỗng hoặc không hợp lệ.");
            string safeName = Path.GetFileName(fileName);
            string ext = Path.GetExtension(safeName).ToLowerInvariant();
            if (ext is not (".ttf" or ".otf" or ".ttc"))
                return (false, string.Empty, string.Empty, $"Định dạng '{ext}' không phải font Windows.");

            string userFontsDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\Fonts");
            Directory.CreateDirectory(userFontsDir);
            string destPath = Path.Combine(userFontsDir, safeName);

            bool alreadyIdentical = IsIdenticalBytesOnDisk(destPath, data);
            if (!alreadyIdentical)
            {
                bool existed = File.Exists(destPath);
                if (existed)
                {
                    try { NativeMethods.RemoveFontResource(destPath); } catch { }
                }
                try
                {
                    File.WriteAllBytes(destPath, data);
                }
                catch
                {
                    if (existed) { try { NativeMethods.AddFontResource(destPath); } catch { } }
                    throw;
                }
            }

            string displayName = TryReadTrueTypeFontNames(data, out string fam, out string full)
                ? (!string.IsNullOrWhiteSpace(full) ? full : fam)
                : Path.GetFileNameWithoutExtension(safeName).Replace('-', ' ').Replace('_', ' ');
            string suffix = ext == ".otf" ? "(OpenType)" : "(TrueType)";

            if (!alreadyIdentical && NativeMethods.AddFontResource(destPath) == 0)
            {
                try { File.Delete(destPath); } catch { }
                return (false, displayName, string.Empty, $"Windows từ chối nạp tệp font '{safeName}'.");
            }
            using (var key = Registry.CurrentUser.CreateSubKey(FontsRegKey))
                key?.SetValue($"{displayName} {suffix}", destPath, RegistryValueKind.String);
            if (broadcastChange) NativeMethods.BroadcastFontChange();
            return (true, displayName, destPath, $"Đã cài font '{displayName}' thành công!");
        }
        catch (Exception ex)
        {
            return (false, string.Empty, string.Empty, $"Lỗi cài đặt font '{fileName}': {ex.Message}");
        }
    }

    private static bool AreFilesIdentical(string pathA, string pathB)
    {
        try
        {
            if (!File.Exists(pathA) || !File.Exists(pathB)) return false;
            var fiA = new FileInfo(pathA);
            var fiB = new FileInfo(pathB);
            if (fiA.Length != fiB.Length) return false;
            return string.Equals(
                ComputeSha256Hex(File.ReadAllBytes(pathA)),
                ComputeSha256Hex(File.ReadAllBytes(pathB)),
                StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    private static bool IsIdenticalBytesOnDisk(string path, byte[] data)
    {
        try
        {
            if (!File.Exists(path)) return false;
            if (new FileInfo(path).Length != data.Length) return false;
            return string.Equals(
                ComputeSha256Hex(File.ReadAllBytes(path)),
                ComputeSha256Hex(data),
                StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    private static string ResolveTrueTypeDisplayNameFromFile(string filePath, string fallbackFileName)
    {
        try
        {
            byte[] bytes = File.ReadAllBytes(filePath);
            if (TryReadTrueTypeFontNames(bytes, out string fam, out string full))
                return !string.IsNullOrWhiteSpace(full) ? full : fam;
        }
        catch { }
        return Path.GetFileNameWithoutExtension(fallbackFileName).Replace('-', ' ').Replace('_', ' ');
    }

    /// <summary>
    /// Parses the OpenType / TrueType / TTC binary 'name' table (NameID 1 = Family, NameID 4 = Full Name)
    /// so legacy 8.3 DOS font files (e.g. vntime.TTF -> ".VnTime", vtimesn.TTF -> "VNI-Times") are registered
    /// in Windows Registry under their real font face names that AutoCAD, MicroStation, and Office look up.
    /// </summary>
    public static bool TryReadTrueTypeFontNames(ReadOnlySpan<byte> data, out string familyName, out string fullName)
    {
        familyName = string.Empty;
        fullName = string.Empty;
        if (data.Length < 28) return false;

        int sfntOffset = 0;
        uint tag0 = ReadU32BE(data, 0);
        if (tag0 == 0x74746366u) // 'ttcf' TrueType Collection
        {
            if (data.Length < 16) return false;
            uint numFonts = ReadU32BE(data, 8);
            if (numFonts == 0) return false;
            uint firstOff = ReadU32BE(data, 12);
            if (firstOff > (uint)(data.Length - 12)) return false;
            sfntOffset = (int)firstOff;
            tag0 = ReadU32BE(data, sfntOffset);
        }

        // 0x00010000 (TrueType), 'OTTO' (0x4F54544F), 'true' (0x74727565)
        if (tag0 != 0x00010000u && tag0 != 0x4F54544Fu && tag0 != 0x74727565u)
            return false;

        if (sfntOffset + 12 > data.Length) return false;
        int numTables = ReadU16BE(data, sfntOffset + 4);
        if (numTables <= 0 || numTables > 128 || sfntOffset + 12 + numTables * 16 > data.Length)
            return false;

        int nameTableOff = -1;
        int nameTableLen = 0;
        for (int i = 0; i < numTables; i++)
        {
            int rec = sfntOffset + 12 + i * 16;
            uint tblTag = ReadU32BE(data, rec);
            if (tblTag == 0x6E616D65u) // 'name'
            {
                uint off = ReadU32BE(data, rec + 8);
                uint len = ReadU32BE(data, rec + 12);
                if (off > (uint)data.Length || len < 6 || off + len > (uint)data.Length)
                    return false;
                nameTableOff = (int)off;
                nameTableLen = (int)len;
                break;
            }
        }

        if (nameTableOff < 0) return false;

        int count = ReadU16BE(data, nameTableOff + 2);
        int stringStorageOff = nameTableOff + ReadU16BE(data, nameTableOff + 4);
        int maxRecords = Math.Min(count, (nameTableLen - 6) / 12);
        if (maxRecords <= 0 || stringStorageOff < nameTableOff || stringStorageOff > nameTableOff + nameTableLen)
            return false;

        int bestFamScore = -1;
        int bestFullScore = -1;

        for (int i = 0; i < maxRecords; i++)
        {
            int r = nameTableOff + 6 + i * 12;
            if (r + 12 > nameTableOff + nameTableLen) break;

            ushort platformId = ReadU16BE(data, r);
            ushort encodingId = ReadU16BE(data, r + 2);
            ushort languageId = ReadU16BE(data, r + 4);
            ushort nameId = ReadU16BE(data, r + 6);
            ushort strLen = ReadU16BE(data, r + 8);
            ushort strOff = ReadU16BE(data, r + 10);

            if (nameId is not (1 or 4) || strLen == 0) continue;
            int absStart = stringStorageOff + strOff;
            if (absStart < nameTableOff || absStart + strLen > nameTableOff + nameTableLen || absStart + strLen > data.Length)
                continue;

            var slice = data.Slice(absStart, strLen);
            string decoded;
            int score;
            if (platformId == 3) // Windows UTF-16BE
            {
                if ((strLen & 1) != 0) continue;
                decoded = System.Text.Encoding.BigEndianUnicode.GetString(slice).Trim('\0', ' ', '\t');
                score = languageId == 0x0409 ? 100 : 80;
                if (encodingId == 1) score += 10;
            }
            else if (platformId == 0) // Unicode UTF-16BE
            {
                if ((strLen & 1) != 0) continue;
                decoded = System.Text.Encoding.BigEndianUnicode.GetString(slice).Trim('\0', ' ', '\t');
                score = 60;
            }
            else if (platformId == 1 && encodingId == 0) // Macintosh Roman
            {
                decoded = System.Text.Encoding.Latin1.GetString(slice).Trim('\0', ' ', '\t');
                score = languageId == 0 ? 40 : 30;
            }
            else
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(decoded) || decoded.Length > 96) continue;

            if (nameId == 1 && score > bestFamScore)
            {
                familyName = decoded;
                bestFamScore = score;
            }
            else if (nameId == 4 && score > bestFullScore)
            {
                fullName = decoded;
                bestFullScore = score;
            }
        }

        if (string.IsNullOrWhiteSpace(familyName) && !string.IsNullOrWhiteSpace(fullName))
            familyName = fullName;
        if (string.IsNullOrWhiteSpace(fullName) && !string.IsNullOrWhiteSpace(familyName))
            fullName = familyName;

        return !string.IsNullOrWhiteSpace(familyName);
    }

    private static ushort ReadU16BE(ReadOnlySpan<byte> b, int o) =>
        (ushort)((b[o] << 8) | b[o + 1]);

    private static uint ReadU32BE(ReadOnlySpan<byte> b, int o) =>
        ((uint)b[o] << 24) | ((uint)b[o + 1] << 16) | ((uint)b[o + 2] << 8) | b[o + 3];

    public static (bool Success, string Message) UninstallFont(InstalledFontItem item)
    {
        if (item.IsProtected || IsProtectedSystemFont(item.Family))
            return (false, $"Font '{item.Family}' là font hệ thống quan trọng của Windows nên được bảo vệ không cho gỡ bỏ.");
        try
        {
            var hive = item.PerUser ? Registry.CurrentUser : Registry.LocalMachine;
            using (var key = hive.OpenSubKey(FontsRegKey, writable: true))
            {
                if (key == null)
                    return (false, $"Cần quyền Administrator để gỡ font '{item.Family}'.");
                key.DeleteValue(item.RegistryValueName, throwOnMissingValue: false);
            }
            if (!string.IsNullOrEmpty(item.FilePath)) NativeMethods.RemoveFontResource(item.FilePath);
            if (!string.IsNullOrEmpty(item.FilePath) && File.Exists(item.FilePath)) { try { File.Delete(item.FilePath); } catch { } }
            NativeMethods.BroadcastFontChange();
            return (true, $"Đã gỡ bỏ font '{item.Family}'.");
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException)
        {
            return (false, $"Cần quyền Administrator để gỡ font hệ thống '{item.Family}'.");
        }
        catch (Exception ex) { return (false, $"Không thể gỡ font '{item.Family}': {ex.Message}"); }
    }

    public static string ComputeSha256Hex(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    private static async Task<bool> VerifyGoogleFontLicenseAsync(GoogleFontItem font)
    {
        int slash = font.RepoPath.LastIndexOf('/');
        if (slash <= 0) return false;
        string folder = font.RepoPath.Substring(0, slash);
        foreach (string licFile in new[] { "OFL.txt", "LICENSE.txt" })
        {
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, $"https://raw.githubusercontent.com/google/fonts/{GoogleFontsPinnedRef}/{folder}/{licFile}");
                req.Headers.UserAgent.ParseAdd($"RinKey/{SystemService.CurrentVersion}");
                using var resp = await SharedHttp.SendAsync(req);
                if (!resp.IsSuccessStatusCode) continue;
                string txt = await resp.Content.ReadAsStringAsync();
                if (txt.Contains("SIL OPEN FONT LICENSE", StringComparison.OrdinalIgnoreCase) ||
                    txt.Contains("Apache License", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            catch { }
        }
        return false;
    }

    public static async Task<(bool Success, string Message)> DownloadAndInstallGoogleFontAsync(GoogleFontItem font)
    {
        try
        {
            if (!await VerifyGoogleFontLicenseAsync(font))
                return (false, $"Không thể xác minh giấy phép nguồn mở ({font.License}) của font '{font.Family}' từ Google Fonts.");

            string url = $"https://raw.githubusercontent.com/google/fonts/{GoogleFontsPinnedRef}/{font.RepoPath}";
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.UserAgent.ParseAdd($"RinKey/{SystemService.CurrentVersion}");
            using var resp = await SharedHttp.SendAsync(req);
            if (!resp.IsSuccessStatusCode) return (false, $"Không tải được font '{font.Family}' (HTTP {(int)resp.StatusCode}).");
            byte[] data = await resp.Content.ReadAsByteArrayAsync();
            string actualHash = ComputeSha256Hex(data);
            if (!string.IsNullOrWhiteSpace(font.Sha256) && !string.Equals(actualHash, font.Sha256, StringComparison.OrdinalIgnoreCase))
                return (false, $"Cảnh báo bảo mật: mã băm SHA-256 của font '{font.Family}' không khớp. Đã hủy cài đặt!");

            string cleanName = Path.GetFileName(Uri.UnescapeDataString(Path.GetFileName(font.RepoPath))).Replace('[', '_').Replace(']', '_').Replace(',', '_');
            string userFontsDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\Fonts");
            Directory.CreateDirectory(userFontsDir);
            string destPath = Path.Combine(userFontsDir, cleanName);
            bool alreadyIdentical = IsIdenticalBytesOnDisk(destPath, data);
            if (!alreadyIdentical)
            {
                bool existed = File.Exists(destPath);
                if (existed)
                {
                    try { NativeMethods.RemoveFontResource(destPath); } catch { }
                }
                try
                {
                    await File.WriteAllBytesAsync(destPath, data);
                }
                catch
                {
                    if (existed) { try { NativeMethods.AddFontResource(destPath); } catch { } }
                    throw;
                }
                if (NativeMethods.AddFontResource(destPath) == 0)
                {
                    try { File.Delete(destPath); } catch { }
                    return (false, $"Windows từ chối nạp tệp font '{font.Family}'.");
                }
            }
            using (var key = Registry.CurrentUser.CreateSubKey(FontsRegKey)) key?.SetValue($"{font.Family} (TrueType)", destPath, RegistryValueKind.String);
            NativeMethods.BroadcastFontChange();
            return (true, $"✓ Đã tải và cài đặt font '{font.Family}' thành công!");
        }
        catch (Exception ex) { return (false, $"Lỗi tải font '{font.Family}': {ex.Message}"); }
    }
}
