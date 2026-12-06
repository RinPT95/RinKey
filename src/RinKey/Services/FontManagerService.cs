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
    public string DisplayLabel => $"{Family} ({Category} · {License})";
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
        string name = (family ?? string.Empty).Trim();
        string file = Path.GetFileName(fileName ?? string.Empty).ToLowerInvariant();
        string lower = name.ToLowerInvariant();
        if (lower.StartsWith("vni-", StringComparison.Ordinal) || lower.StartsWith("vni_", StringComparison.Ordinal) ||
            lower.StartsWith("vni ", StringComparison.Ordinal) || file.StartsWith("vni", StringComparison.Ordinal))
            return CharacterEncodingType.VniWindows;
        if (lower.StartsWith(".vn", StringComparison.Ordinal) || lower.Contains("tcvn") ||
            (file.StartsWith("vn", StringComparison.Ordinal) && !file.StartsWith("vni", StringComparison.Ordinal)))
            return CharacterEncodingType.Tcvn3Abc;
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

    public static (bool Success, string Message) InstallFontFile(string sourcePath)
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
            if (!sameFile)
            {
                if (File.Exists(destPath))
                {
                    try { NativeMethods.RemoveFontResource(destPath); } catch { }
                }
                File.Copy(sourcePath, destPath, overwrite: true);
            }

            string displayName = Path.GetFileNameWithoutExtension(fileName).Replace('-', ' ').Replace('_', ' ');
            string suffix = ext == ".otf" ? "(OpenType)" : "(TrueType)";
            if (NativeMethods.AddFontResource(destPath) == 0)
            {
                if (!sameFile) { try { File.Delete(destPath); } catch { } }
                return (false, $"Tệp font '{fileName}' không hợp lệ hoặc bị hỏng.");
            }
            using (var key = Registry.CurrentUser.CreateSubKey(FontsRegKey)) key?.SetValue($"{displayName} {suffix}", destPath, RegistryValueKind.String);
            NativeMethods.BroadcastFontChange();
            return (true, $"Đã cài đặt font '{displayName}' thành công!");
        }
        catch (Exception ex) { return (false, $"Lỗi cài đặt font: {ex.Message}"); }
    }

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
        catch (UnauthorizedAccessException) { return (false, $"Cần quyền Administrator để gỡ font hệ thống '{item.Family}'."); }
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
            if (File.Exists(destPath))
            {
                try { NativeMethods.RemoveFontResource(destPath); } catch { }
            }
            await File.WriteAllBytesAsync(destPath, data);
            if (NativeMethods.AddFontResource(destPath) == 0)
            {
                try { File.Delete(destPath); } catch { }
                return (false, $"Windows từ chối nạp tệp font '{font.Family}'.");
            }
            using (var key = Registry.CurrentUser.CreateSubKey(FontsRegKey)) key?.SetValue($"{font.Family} (TrueType)", destPath, RegistryValueKind.String);
            NativeMethods.BroadcastFontChange();
            return (true, $"✓ Đã tải, xác minh giấy phép {font.License} + SHA-256 và cài đặt font '{font.Family}'!");
        }
        catch (Exception ex) { return (false, $"Lỗi tải font '{font.Family}': {ex.Message}"); }
    }
}
