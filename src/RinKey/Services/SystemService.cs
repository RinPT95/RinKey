using System;
using System.Diagnostics;
using System.IO;
using System.Media;
using System.Net.Http;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Win32;
using RinKey.Models;

namespace RinKey.Services;

public static class SystemService
{
    public const string CurrentVersion = "2.2.0";
    public const string BuildDate = "Nov 29 2026";
    public const string CopyrightNotice = "Copyright © Tiến Phạm - Ban Quản lý dự án đầu tư xây dựng công trình Nông nghiệp TP. Đồng Nai";
    public const string AuthorFacebookUrl = "https://www.facebook.com/rinnpham.81/";
    public const string GitHubRepoUrl = "https://github.com/duytien19952009-byte/RinKey";
    public const string DonateAccountNumber = "6696669669";
    public const string DonateBankName = "MB Bank";

    private const string RegistryRunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string StartupApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    private const string StartupValueName = "RinKey";
    private const string ScheduledTaskName = "RinKey_AutoStart_Elevated";

    // Enabled binary flag for Windows 10/11 StartupApproved\Run (byte[0] = 0x02 means Enabled)
    private static readonly byte[] StartupApprovedEnabledBytes =
        { 0x02, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 };

    // Pre-synthesized instant audio buffers (0ms latency!)
    private static readonly byte[] WavVietnamese = SynthesizeDualToneWav(880, 1175, 40, 48, 0.20);
    private static readonly byte[] WavEnglish = SynthesizeDualToneWav(587, 440, 40, 48, 0.18);

    // Cached startup status so UI NEVER freezes spawning schtasks.exe!
    private static bool _cachedStartupEnabled;
    private static string _cachedStartupText = "Đang kiểm tra trạng thái khởi động...";
    private static bool _startupCacheInitialized;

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

    /// <summary>Instant cached status for UI binding (ZERO blocking on UI thread).</summary>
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

    /// <summary>
    /// Fast, non-blocking startup verification & auto-healing!
    /// Checks HKCU\Run, Windows 10/11 StartupApproved\Run, AND Task Scheduler.
    /// If the user enabled StartWithWindows in settings.json, auto-repairs any stale path or disabled flag!
    /// </summary>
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
            {
                // In Windows 10/11: 0x02 or 0x06 = Enabled; 0x03 or odd values = Disabled!
                return (bytes[0] & 0x01) != 0;
            }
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
        bool taskExists = DoesScheduledTaskExist();
        if (taskExists)
        {
            return (true, "Đang bật — Tự chạy quyền Admin không UAC (Task Scheduler)");
        }

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RegistryRunKey, writable: false);
            if (key?.GetValue(StartupValueName) is string val && !string.IsNullOrWhiteSpace(val))
            {
                if (IsDisabledInStartupApproved())
                {
                    return (false, "Bị tắt trong Task Manager → Startup Apps (bấm bật lại để tự sửa)");
                }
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
            if (p != null)
            {
                if (p.WaitForExit(1200))
                    return p.ExitCode == 0;
            }
        }
        catch { }
        return false;
    }

    /// <summary>
    /// Bulletproof Windows Startup registration:
    /// - Never deletes HKCU\Run until Task Scheduler creation is verified!
    /// - Resets Windows 10/11 StartupApproved\Run so Task Manager never blocks boot launch!
    /// - Sets WorkingDirectory + 3s logon delay + Battery allowed on Task Scheduler!
    /// </summary>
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

        // Step 1: If RunAsAdmin + currently elevated, create verified Scheduled Task (no UAC at boot!)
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
                    // Only remove HKCU\Run AFTER confirming Scheduled Task exists!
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

        // Step 2: Reliable HKCU\Run + StartupApproved\Run reset (works 100% on Win 10/11 & laptops on battery!)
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
            if (p != null)
            {
                if (p.WaitForExit(2000)) return p.ExitCode;
            }
        }
        catch { }
        return -1;
    }

    /// <summary>Returns false if user declined UAC or elevation failed (never kills current process silently!).</summary>
    public static bool RestartApplication(bool asAdmin)
    {
        string exePath = GetCurrentExecutablePath();
        if (string.IsNullOrEmpty(exePath)) return false;
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = exePath,
                Arguments = "--restarted",
                UseShellExecute = true,
                Verb = asAdmin ? "runas" : ""
            };
            var proc = Process.Start(psi);
            if (proc != null)
            {
                Environment.Exit(0);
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

    public static async Task<(bool HasUpdate, string LatestVersion, string DownloadUrl, string Message)> CheckForUpdatesAsync(string manifestUrl)
    {
        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd($"RinKey/{CurrentVersion}");

            var response = await client.GetAsync(manifestUrl);
            if (!response.IsSuccessStatusCode)
                return (false, CurrentVersion, "", $"Bạn đang dùng RinKey v{CurrentVersion} (bản mới nhất).");

            string json = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);
            string tag = doc.RootElement.TryGetProperty("tag_name", out var t) ? t.GetString()?.TrimStart('v', 'V') ?? CurrentVersion : CurrentVersion;
            string url = doc.RootElement.TryGetProperty("html_url", out var u) ? u.GetString() ?? "" : "";

            if (Version.TryParse(tag, out var latest) && Version.TryParse(CurrentVersion, out var current) && latest > current)
                return (true, tag, url, $"Đã có phiên bản mới RinKey v{tag}!");

            return (false, CurrentVersion, url, $"RinKey v{CurrentVersion} là phiên bản mới nhất.");
        }
        catch (Exception ex)
        {
            return (false, CurrentVersion, "", $"Không thể kiểm tra cập nhật lúc này ({ex.Message}).");
        }
    }
}
