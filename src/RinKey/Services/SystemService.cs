using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Media;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Win32;
using RinKey.Models;

namespace RinKey.Services;

public sealed record UpdateCheckResult(
    bool HasUpdate,
    string LatestVersion,
    string ReleasePageUrl,
    string InstallerDownloadUrl,
    string SumsDownloadUrl,
    string InstallerAssetName,
    string Message);

public static class SystemService
{
    /// <summary>Single Source of Truth: dynamically read from compiled Assembly version (stamped from root VERSION file).</summary>
    public static readonly string CurrentVersion = ResolveAssemblyVersion();

    /// <summary>Automatically stamped at compile time via MSBuild AssemblyMetadata("BuildDate").</summary>
    public static readonly string BuildDate = ResolveBuildDate();

    public const string CopyrightNotice = "Copyright © Tiến Phạm - Ban Quản lý dự án đầu tư xây dựng công trình Nông nghiệp TP. Đồng Nai";
    public const string AuthorFacebookUrl = "https://www.facebook.com/rinnpham.81/";
    public const string GitHubRepoUrl = "https://github.com/RinPT95/RinKey";
    public const string DonateAccountNumber = "6696669669";
    public const string DonateBankName = "MB Bank";
    public const string BrandColorVietnamese = "#16A34A";
    public const string BrandColorEnglish = "#DC2626";

    private const string RegistryRunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string StartupApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    private const string StartupValueName = "RinKey";
    private const string ScheduledTaskName = "RinKey_AutoStart_Elevated";

    private static readonly byte[] StartupApprovedEnabledBytes =
        { 0x02, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 };

    private static readonly byte[] WavVietnamese = SynthesizeDualToneWav(880, 1175, 40, 48, 0.20);
    private static readonly byte[] WavEnglish = SynthesizeDualToneWav(587, 440, 40, 48, 0.18);

    private static bool _cachedStartupEnabled;
    private static string _cachedStartupText = "Đang kiểm tra trạng thái khởi động...";
    private static bool _startupCacheInitialized;

    private static string ResolveAssemblyVersion()
    {
        try
        {
            var asm = Assembly.GetExecutingAssembly();
            var info = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            if (!string.IsNullOrWhiteSpace(info))
            {
                int plus = info.IndexOf('+');
                return plus > 0 ? info.Substring(0, plus).Trim() : info.Trim();
            }
            var v = asm.GetName().Version;
            if (v != null) return $"{v.Major}.{v.Minor}.{Math.Max(0, v.Build)}";
        }
        catch { }
        return "2.8.1";
    }

    private static string ResolveBuildDate()
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        try
        {
            var asm = Assembly.GetExecutingAssembly();
            var meta = asm.GetCustomAttributes<AssemblyMetadataAttribute>()
                          .FirstOrDefault(a => string.Equals(a.Key, "BuildDate", StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrWhiteSpace(meta?.Value))
            {
                string raw = meta.Value.Trim();
                if (DateTime.TryParseExact(raw, "yyyy-MM-dd", inv, System.Globalization.DateTimeStyles.None, out var dt))
                    return dt.ToString("MMM dd yyyy", inv);
                return raw;
            }
        }
        catch { }
        return DateTime.Now.ToString("MMM dd yyyy", inv);
    }

    public static bool IsRunningAsAdministrator()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch { return false; }
    }

    public static bool IsWindowsAppDarkMode()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (key?.GetValue("AppsUseLightTheme") is int val) return val == 0;
        }
        catch { }
        return false;
    }

    public static bool ResolveShouldUseDarkTheme(AppThemeMode mode) => mode switch
    {
        AppThemeMode.Dark => true,
        AppThemeMode.Light => false,
        _ => IsWindowsAppDarkMode()
    };

    public static void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true }); }
        catch { }
    }

    public static string GetCurrentExecutablePath()
    {
        string? p = Environment.ProcessPath;
        if (!string.IsNullOrWhiteSpace(p) && File.Exists(p)) return p;
        try
        {
            string? m = Process.GetCurrentProcess().MainModule?.FileName;
            if (!string.IsNullOrWhiteSpace(m) && File.Exists(m)) return m;
        }
        catch { }
        return string.Empty;
    }

    /// <summary>
    /// Returns the REAL directory containing RinKey.exe (never the .NET Single-File %TEMP%\.net\ self-extract cache!).
    /// </summary>
    public static string GetApplicationDirectory()
    {
        string exe = GetCurrentExecutablePath();
        if (!string.IsNullOrEmpty(exe))
        {
            string? dir = Path.GetDirectoryName(exe);
            if (!string.IsNullOrWhiteSpace(dir)) return dir;
        }
        return AppContext.BaseDirectory;
    }

    public static (bool IsEnabled, string StatusText) GetCachedStartupStatus(bool fallbackSetting)
    {
        if (!_startupCacheInitialized)
        {
            return (fallbackSetting, fallbackSetting
                ? "Đang bật — Tự chạy khi khởi động Windows"
                : "Đang tắt — Bật để RinKey tự chạy khi mở máy");
        }
        return (_cachedStartupEnabled, _cachedStartupText);
    }

    public static Task<(bool IsEnabled, string StatusText)> RefreshAndHealStartupAsync(bool userWantsStartup, bool runAsAdmin)
    {
        return Task.Run(() =>
        {
            if (userWantsStartup)
            {
                var (ok, _) = ConfigureStartup(enable: true, runAsAdmin: runAsAdmin);
                if (ok)
                {
                    var st = QueryStartupStatusBlocking();
                    UpdateStartupCache(st.IsEnabled, st.StatusText);
                    return st;
                }
            }

            var current = QueryStartupStatusBlocking();
            UpdateStartupCache(current.IsEnabled, current.StatusText);
            return current;
        });
    }

    private static void UpdateStartupCache(bool enabled, string text)
    {
        _cachedStartupEnabled = enabled;
        _cachedStartupText = text;
        _startupCacheInitialized = true;
    }

    private static bool IsDisabledInStartupApproved()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(StartupApprovedKey, writable: false);
            if (key?.GetValue(StartupValueName) is byte[] bytes && bytes.Length > 0)
                return (bytes[0] & 0x01) != 0;
        }
        catch { }
        return false;
    }

    private static void EnsureEnabledInStartupApproved()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(StartupApprovedKey, writable: true)
                            ?? Registry.CurrentUser.CreateSubKey(StartupApprovedKey);
            key?.SetValue(StartupValueName, StartupApprovedEnabledBytes, RegistryValueKind.Binary);
        }
        catch { }
    }

    public static (bool IsEnabled, string StatusText) QueryStartupStatusBlocking()
    {
        if (DoesScheduledTaskExist())
            return (true, "Đang bật — Tự chạy quyền Admin không UAC (Task Scheduler)");

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RegistryRunKey, writable: false);
            if (key?.GetValue(StartupValueName) is string val && !string.IsNullOrWhiteSpace(val))
            {
                if (IsDisabledInStartupApproved())
                    return (false, "Bị tắt trong Task Manager → Startup Apps (bấm bật lại để tự sửa)");
                return (true, "Đang bật — Tự chạy cùng Windows (Registry HKCU)");
            }
        }
        catch { }

        return (false, "Đang tắt — Bật công tắc để RinKey tự chạy khi mở máy");
    }

    private static bool DoesScheduledTaskExist()
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "schtasks.exe",
                Arguments = $"/Query /TN \"{ScheduledTaskName}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };
            using var p = Process.Start(psi);
            if (p != null && p.WaitForExit(1200))
                return p.ExitCode == 0;
        }
        catch { }
        return false;
    }

    public static (bool Success, string Message) ConfigureStartup(bool enable, bool runAsAdmin)
    {
        string exePath = GetCurrentExecutablePath();
        if (string.IsNullOrEmpty(exePath))
            return (false, "Không xác định được đường dẫn tệp thực thi RinKey.exe.");

        if (!enable)
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RegistryRunKey, writable: true);
                key?.DeleteValue(StartupValueName, throwOnMissingValue: false);
            }
            catch { }

            RunSchtasks($"/Delete /TN \"{ScheduledTaskName}\" /F");
            UpdateStartupCache(false, "Đang tắt — Bật công tắc để RinKey tự chạy khi mở máy");
            return (true, "Đã tắt tự khởi động cùng Windows.");
        }

        if (runAsAdmin && IsRunningAsAdministrator())
        {
            string workDir = Path.GetDirectoryName(exePath) ?? "";
            string xml = $@"<?xml version=""1.0"" encoding=""UTF-16""?>
<Task version=""1.2"" xmlns=""http://schemas.microsoft.com/windows/2004/02/mit/task"">
  <Triggers>
    <LogonTrigger>
      <Enabled>true</Enabled>
      <Delay>PT2S</Delay>
    </LogonTrigger>
  </Triggers>
  <Principals>
    <Principal id=""Author"">
      <LogonType>InteractiveToken</LogonType>
      <RunLevel>HighestAvailable</RunLevel>
    </Principal>
  </Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <AllowHardTerminate>false</AllowHardTerminate>
    <StartWhenAvailable>true</StartWhenAvailable>
    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
    <Priority>5</Priority>
  </Settings>
  <Actions Context=""Author"">
    <Exec>
      <Command>{System.Security.SecurityElement.Escape(exePath)}</Command>
      <Arguments>--minimized</Arguments>
      <WorkingDirectory>{System.Security.SecurityElement.Escape(workDir)}</WorkingDirectory>
    </Exec>
  </Actions>
</Task>";
            string tempXml = Path.Combine(Path.GetTempPath(), $"rinkey_task_{Environment.ProcessId}.xml");
            try
            {
                File.WriteAllText(tempXml, xml, Encoding.Unicode);
                int code = RunSchtasks($"/Create /TN \"{ScheduledTaskName}\" /XML \"{tempXml}\" /F");
                try { File.Delete(tempXml); } catch { }

                if (code == 0 && DoesScheduledTaskExist())
                {
                    try
                    {
                        using var key = Registry.CurrentUser.OpenSubKey(RegistryRunKey, writable: true);
                        key?.DeleteValue(StartupValueName, throwOnMissingValue: false);
                    }
                    catch { }

                    UpdateStartupCache(true, "Đang bật — Tự chạy quyền Admin không UAC (Task Scheduler)");
                    return (true, "Đã bật khởi động cùng Windows quyền Admin không UAC (Task Scheduler).");
                }
            }
            catch { }
        }

        try
        {
            RunSchtasks($"/Delete /TN \"{ScheduledTaskName}\" /F");
            using var key = Registry.CurrentUser.OpenSubKey(RegistryRunKey, writable: true)
                            ?? Registry.CurrentUser.CreateSubKey(RegistryRunKey);
            key.SetValue(StartupValueName, $"\"{exePath}\" --minimized", RegistryValueKind.String);
            EnsureEnabledInStartupApproved();

            UpdateStartupCache(true, "Đang bật — Tự chạy cùng Windows (Registry HKCU)");
            return (true, "Đã bật khởi động cùng Windows (Registry HKCU).");
        }
        catch (Exception ex)
        {
            return (false, $"Không thể ghi mục khởi động Windows: {ex.Message}");
        }
    }

    private static int RunSchtasks(string args)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "schtasks.exe",
                Arguments = args,
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };
            using var p = Process.Start(psi);
            if (p != null && p.WaitForExit(2000)) return p.ExitCode;
        }
        catch { }
        return -1;
    }

    public static bool RestartApplication(bool asAdmin)
    {
        string exePath = GetCurrentExecutablePath();
        if (string.IsNullOrEmpty(exePath)) return false;
        try
        {
            SettingsService.FlushPending();
            var psi = new ProcessStartInfo
            {
                FileName = exePath,
                Arguments = "--replace --restarted",
                UseShellExecute = true,
                Verb = asAdmin ? "runas" : ""
            };
            var proc = Process.Start(psi);
            if (proc != null)
            {
                if (System.Windows.Application.Current is App app)
                {
                    app.ExitApplication();
                }
                else
                {
                    Environment.Exit(0);
                }
                return true;
            }
        }
        catch { }
        return false;
    }

    public static void PlaySwitchTone(bool switchedToVietnamese)
    {
        byte[] wav = switchedToVietnamese ? WavVietnamese : WavEnglish;
        Task.Run(() =>
        {
            try
            {
                using var ms = new MemoryStream(wav, writable: false);
                using var player = new SoundPlayer(ms);
                player.PlaySync();
            }
            catch { }
        });
    }

    private static byte[] SynthesizeDualToneWav(double f1, double f2, int ms1, int ms2, double volume)
    {
        const int sampleRate = 22050;
        int n1 = sampleRate * ms1 / 1000;
        int n2 = sampleRate * ms2 / 1000;
        int totalSamples = n1 + n2;
        int dataSize = totalSamples * 2;

        using var ms = new MemoryStream(44 + dataSize);
        using var bw = new BinaryWriter(ms);

        bw.Write(Encoding.ASCII.GetBytes("RIFF"));
        bw.Write(36 + dataSize);
        bw.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
        bw.Write(16);
        bw.Write((short)1);
        bw.Write((short)1);
        bw.Write(sampleRate);
        bw.Write(sampleRate * 2);
        bw.Write((short)2);
        bw.Write((short)16);
        bw.Write(Encoding.ASCII.GetBytes("data"));
        bw.Write(dataSize);

        for (int i = 0; i < totalSamples; i++)
        {
            double freq = i < n1 ? f1 : f2;
            int local = i < n1 ? i : i - n1;
            int localLen = i < n1 ? n1 : n2;
            double env = Math.Sin(Math.PI * local / localLen);
            double sample = Math.Sin(2.0 * Math.PI * freq * local / sampleRate) * volume * env;
            bw.Write((short)(sample * short.MaxValue));
        }
        return ms.ToArray();
    }

    private static readonly HttpClient SharedHttpClient = CreateSharedHttpClient(TimeSpan.FromSeconds(12));
    private static readonly HttpClient DownloadHttpClient = CreateSharedHttpClient(TimeSpan.FromMinutes(3));

    private static HttpClient CreateSharedHttpClient(TimeSpan timeout)
    {
        var handler = new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(5)
        };
        var client = new HttpClient(handler)
        {
            Timeout = timeout
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"RinKey/{CurrentVersion}");
        return client;
    }

    /// <summary>Queries GitHub Releases API (TLS 1.3) and locates architecture-matching Setup.exe + SHA256SUMS.txt.</summary>
    public static async Task<UpdateCheckResult> CheckForUpdatesAsync(string manifestUrl)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, manifestUrl);
            req.Headers.UserAgent.ParseAdd($"RinKey/{CurrentVersion}");
            req.Headers.Accept.ParseAdd("application/vnd.github+json");
            using var response = await SharedHttpClient.SendAsync(req);
            if (!response.IsSuccessStatusCode)
                return new UpdateCheckResult(false, CurrentVersion, GitHubRepoUrl + "/releases", "", "", "", $"Không tìm thấy bản phát hành mới (HTTP {(int)response.StatusCode}). Hiện tại: v{CurrentVersion}.");

            string json = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            string tag = root.TryGetProperty("tag_name", out var t) ? t.GetString()?.TrimStart('v', 'V') ?? CurrentVersion : CurrentVersion;
            string pageUrl = root.TryGetProperty("html_url", out var u) ? u.GetString() ?? (GitHubRepoUrl + "/releases") : (GitHubRepoUrl + "/releases");
            string setupUrl = string.Empty, setupName = string.Empty, sumsUrl = string.Empty;
            bool is64Bit = Environment.Is64BitProcess;

            if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
            {
                foreach (var asset in assets.EnumerateArray())
                {
                    string name = asset.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
                    string dl = asset.TryGetProperty("browser_download_url", out var d) ? d.GetString() ?? "" : "";
                    if (string.IsNullOrEmpty(dl)) continue;
                    if (name.Equals("SHA256SUMS.txt", StringComparison.OrdinalIgnoreCase)) sumsUrl = dl;
                    else if (name.StartsWith("RinKey_Setup_", StringComparison.OrdinalIgnoreCase) && name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                    {
                        bool isX86Asset = name.Contains("x86", StringComparison.OrdinalIgnoreCase);
                        if ((is64Bit && !isX86Asset) || (!is64Bit && isX86Asset))
                        {
                            setupUrl = dl;
                            setupName = name;
                        }
                    }
                }
            }
            if (Version.TryParse(tag, out var latest) && Version.TryParse(CurrentVersion, out var current) && latest > current)
                return new UpdateCheckResult(true, tag, pageUrl, setupUrl, sumsUrl, setupName, $"Đã có phiên bản mới RinKey v{tag} (hiện tại: v{CurrentVersion})!");
            return new UpdateCheckResult(false, CurrentVersion, pageUrl, setupUrl, sumsUrl, setupName, $"RinKey v{CurrentVersion} là phiên bản mới nhất.");
        }
        catch (Exception ex)
        {
            return new UpdateCheckResult(false, CurrentVersion, GitHubRepoUrl + "/releases", "", "", "", $"Không thể kiểm tra cập nhật lúc này ({ex.Message}).");
        }
    }

    public static string? ExtractExactSha256ForAsset(string sumsText, string targetFileName)
    {
        if (string.IsNullOrWhiteSpace(sumsText) || string.IsNullOrWhiteSpace(targetFileName)) return null;
        string cleanTarget = Path.GetFileName(targetFileName);
        foreach (string line in sumsText.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            string[] parts = line.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2 || parts[0].Length != 64) continue;
            string listedFile = Path.GetFileName(parts[^1].TrimStart('*', '.', '/'));
            if (string.Equals(listedFile, cleanTarget, StringComparison.OrdinalIgnoreCase))
                return parts[0].ToLowerInvariant();
        }
        return null;
    }

    public static async Task<(bool Success, string Message)> DownloadAndLaunchInstallerAsync(
        string installerUrl, string latestVersion, string? sumsUrl = null, string? assetName = null)
    {
        try
        {
            string defaultName = Environment.Is64BitProcess
                ? $"RinKey_Setup_{latestVersion}.exe"
                : $"RinKey_Setup_{latestVersion}_x86.exe";
            string rawName = string.IsNullOrWhiteSpace(assetName)
                ? (Uri.TryCreate(installerUrl, UriKind.Absolute, out var u) && !string.IsNullOrWhiteSpace(Path.GetFileName(u.LocalPath))
                    ? Path.GetFileName(u.LocalPath)
                    : defaultName)
                : assetName;
            string fileName = Path.GetFileName(rawName);
            if (string.IsNullOrWhiteSpace(fileName) || !fileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                fileName = Path.GetFileName(defaultName);

            string destPath = Path.Combine(Path.GetTempPath(), fileName);
            string? expectedSha256 = null;
            if (!string.IsNullOrWhiteSpace(sumsUrl))
            {
                using var sReq = new HttpRequestMessage(HttpMethod.Get, sumsUrl);
                sReq.Headers.UserAgent.ParseAdd($"RinKey/{CurrentVersion}");
                using var sResp = await SharedHttpClient.SendAsync(sReq);
                if (!sResp.IsSuccessStatusCode)
                    return (false, $"Không tải được tệp xác minh SHA256SUMS.txt (HTTP {(int)sResp.StatusCode}). Đã hủy cập nhật tự động để đảm bảo an toàn!");

                string sumsText = await sResp.Content.ReadAsStringAsync();
                expectedSha256 = ExtractExactSha256ForAsset(sumsText, fileName);
                if (string.IsNullOrEmpty(expectedSha256))
                    return (false, $"Không tìm thấy mã băm SHA-256 cho '{fileName}' trong SHA256SUMS.txt. Đã hủy cài đặt!");
            }

            using var req = new HttpRequestMessage(HttpMethod.Get, installerUrl);
            req.Headers.UserAgent.ParseAdd($"RinKey/{CurrentVersion}");
            using var resp = await DownloadHttpClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead);
            resp.EnsureSuccessStatusCode();
            await using (var fs = new FileStream(destPath, FileMode.Create, FileAccess.Write, FileShare.None))
                await resp.Content.CopyToAsync(fs);

            if (!string.IsNullOrEmpty(expectedSha256))
            {
                await using var checkStream = File.OpenRead(destPath);
                byte[] hashBytes = await SHA256.HashDataAsync(checkStream);
                string actualSha256 = Convert.ToHexString(hashBytes).ToLowerInvariant();
                if (!string.Equals(actualSha256, expectedSha256, StringComparison.OrdinalIgnoreCase))
                {
                    try { File.Delete(destPath); } catch { }
                    return (false, "Cảnh báo bảo mật: mã băm SHA-256 của bộ cài đặt không khớp. Đã hủy cài đặt!");
                }
            }
            Process.Start(new ProcessStartInfo { FileName = destPath, UseShellExecute = true });
            string verifiedNote = !string.IsNullOrEmpty(expectedSha256) ? " (đã xác minh SHA-256 ✓)" : "";
            return (true, $"Đang khởi chạy bộ cài đặt RinKey v{latestVersion}{verifiedNote}...");
        }
        catch (Exception ex) { return (false, $"Tải bộ cài đặt thất bại: {ex.Message}"); }
    }

    /// <summary>
    /// Cleans stale .NET single-file extraction folders (%TEMP%\.net\RinKey\&lt;old_hash&gt;),
    /// leftover update installers (%TEMP%\RinKey_Setup_*.exe), temp Task XMLs, and old crash dumps
    /// while strictly preserving the currently running AppContext.BaseDirectory.
    /// </summary>
    public static (int RemovedCount, long FreedBytes) CleanStaleTempCache(bool silentAutoRun = false)
    {
        int totalRemoved = 0;
        long totalFreed = 0;
        string activeBase = NormalizeDirectoryPath(AppContext.BaseDirectory);

        try
        {
            // 1. Clean stale .NET Single-File self-extract directories (%TEMP%\.net\RinKey\<BundleId>)
            var candidateRoots = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string userTemp = Path.GetTempPath();
            if (!string.IsNullOrWhiteSpace(userTemp))
                candidateRoots.Add(Path.Combine(userTemp, ".net", "RinKey"));

            string? customExtractRoot = Environment.GetEnvironmentVariable("DOTNET_BUNDLE_EXTRACT_BASE_DIR");
            if (!string.IsNullOrWhiteSpace(customExtractRoot))
                candidateRoots.Add(Path.Combine(customExtractRoot, "RinKey"));

            foreach (string bundleRoot in candidateRoots)
            {
                var (rem, bytes) = CleanBundleRootSafe(bundleRoot, activeBase, silentAutoRun);
                totalRemoved += rem;
                totalFreed += bytes;
            }

            // 2. Clean leftover downloaded update installers & temporary Task Scheduler XML files in %TEMP%
            if (!string.IsNullOrWhiteSpace(userTemp) && Directory.Exists(userTemp))
            {
                DateTime installerCutoff = silentAutoRun ? DateTime.UtcNow.AddMinutes(-15) : DateTime.UtcNow.AddSeconds(5);
                foreach (string installerFile in Directory.EnumerateFiles(userTemp, "RinKey_Setup_*.exe"))
                {
                    try
                    {
                        var fi = new FileInfo(installerFile);
                        if (fi.LastWriteTimeUtc <= installerCutoff)
                        {
                            long len = fi.Length;
                            fi.Delete();
                            totalRemoved++;
                            totalFreed += len;
                        }
                    }
                    catch { }
                }

                string ownTaskXml = $"rinkey_task_{Environment.ProcessId}.xml";
                foreach (string xmlFile in Directory.EnumerateFiles(userTemp, "rinkey_task_*.xml"))
                {
                    try
                    {
                        if (string.Equals(Path.GetFileName(xmlFile), ownTaskXml, StringComparison.OrdinalIgnoreCase))
                            continue;
                        var fi = new FileInfo(xmlFile);
                        long len = fi.Length;
                        fi.Delete();
                        totalRemoved++;
                        totalFreed += len;
                    }
                    catch { }
                }
            }

            // 3. Clean old WER crash dumps for RinKey.exe (%LOCALAPPDATA%\CrashDumps\RinKey.exe*.dmp)
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (!string.IsNullOrWhiteSpace(localAppData))
            {
                string crashDir = Path.Combine(localAppData, "CrashDumps");
                if (Directory.Exists(crashDir))
                {
                    foreach (string dmp in Directory.EnumerateFiles(crashDir, "RinKey.exe*.dmp"))
                    {
                        try
                        {
                            var fi = new FileInfo(dmp);
                            long len = fi.Length;
                            fi.Delete();
                            totalRemoved++;
                            totalFreed += len;
                        }
                        catch { }
                    }
                }
            }
        }
        catch { }

        return (totalRemoved, totalFreed);
    }

    internal static (int RemovedCount, long FreedBytes) CleanBundleRootSafe(string bundleRoot, string activeBaseDir, bool skipVeryRecent)
    {
        int removed = 0;
        long freed = 0;
        if (string.IsNullOrWhiteSpace(bundleRoot) || !Directory.Exists(bundleRoot))
            return (0, 0);

        string normActive = NormalizeDirectoryPath(activeBaseDir);
        DateTime recentCutoff = DateTime.UtcNow.AddSeconds(-45);

        foreach (string subDir in Directory.EnumerateDirectories(bundleRoot))
        {
            try
            {
                string normSub = NormalizeDirectoryPath(subDir);
                if (string.IsNullOrEmpty(normSub))
                    continue;

                // Strictly protect currently running bundle directory (and any parent/child relationship)
                if (!string.IsNullOrEmpty(normActive) &&
                    (string.Equals(normSub, normActive, StringComparison.OrdinalIgnoreCase) ||
                     normActive.StartsWith(normSub + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
                     normSub.StartsWith(normActive + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                var di = new DirectoryInfo(subDir);
                if (skipVeryRecent && di.LastWriteTimeUtc > recentCutoff)
                    continue;

                long dirBytes = MeasureDirectoryBytesSafe(di);
                Directory.Delete(subDir, recursive: true);
                if (!Directory.Exists(subDir))
                {
                    removed++;
                    freed += dirBytes;
                }
            }
            catch
            {
                // Locked by an active process or insufficient permission -> safely leave untouched
            }
        }

        return (removed, freed);
    }

    private static string NormalizeDirectoryPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return string.Empty;
        try
        {
            return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
        catch
        {
            return path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
    }

    private static long MeasureDirectoryBytesSafe(DirectoryInfo dir)
    {
        long sum = 0;
        try
        {
            foreach (var fi in dir.EnumerateFiles("*", SearchOption.AllDirectories))
            {
                try { sum += fi.Length; } catch { }
            }
        }
        catch { }
        return sum;
    }
}
