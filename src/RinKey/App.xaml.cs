using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using RinKey.Core;
using RinKey.Models;
using RinKey.Services;
using RinKey.UI;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace RinKey;

public partial class App : Application
{
    private const string SingleInstanceMutexName = @"Local\RinKey_SingleInstance_Mutex_v2";
    private const string ShowWindowEventName = @"Local\RinKey_ShowWindow_Event_v2";

    public static readonly uint WM_SHOW_RINKEY = Interop.NativeMethods.RegisterWindowMessage("RINKEY_ACTIVATE_WINDOW_V2");
    public static readonly uint WM_EXIT_RINKEY = Interop.NativeMethods.RegisterWindowMessage("RINKEY_EXIT_FOR_UPDATE_V2");
    private Mutex? _singleInstanceMutex;
    private EventWaitHandle? _showWindowEvent;
    private CancellationTokenSource? _ipcCts;

    private Forms.NotifyIcon? _trayIcon;
    private Drawing.Icon? _cachedIconV;
    private Drawing.Icon? _cachedIconE;
    private string _cachedColorV = string.Empty;
    private string _cachedColorE = string.Empty;

    public AppSettings Settings { get; private set; } = new();
    public KeyboardHookService HookService { get; private set; } = null!;
    public MainWindow? MainSettingsWindow { get; private set; }
    public TrayPopupWindow? TrayPopup { get; private set; }
    public CompositionWindow? ImeOverlay { get; private set; }
    public SpellOverlayWindow? SpellOverlay { get; private set; }
    public bool IsExiting { get; private set; }

    public App()
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            LogError("UnobservedTaskException", args.Exception);
            args.SetObserved();
        };
        SessionEnding += (_, _) =>
        {
            SettingsService.FlushPending();
            try { SpellOverlay?.Close(); } catch { }
        try { ImeOverlay?.Close(); } catch { }
        HookService?.Dispose();
        };
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            // Built-in automated self-test mode (RinKey.exe --selftest)
            if (e.Args.Contains("--selftest", StringComparer.OrdinalIgnoreCase))
            {
                var (ok, passed, total, report) = SelfTestRunner.RunAll();
                string reportPath = Path.Combine(SystemService.GetApplicationDirectory(), "selftest_report.txt");
                try { File.WriteAllText(reportPath, report, System.Text.Encoding.UTF8); } catch { }
                if (!e.Args.Contains("--silent", StringComparer.OrdinalIgnoreCase))
                {
                    MessageBox.Show(report, ok ? "RinKey Self-Test: PASS" : "RinKey Self-Test: FAIL",
                        MessageBoxButton.OK, ok ? MessageBoxImage.Information : MessageBoxImage.Error);
                }
                Shutdown(ok ? 0 : 1);
                return;
            }

            try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.AboveNormal; } catch { }

            bool forceReplace = e.Args.Contains("--replace", StringComparer.OrdinalIgnoreCase);

            bool createdNew = TryAcquireSingleInstanceMutex();

            // If --replace is passed (e.g. from installer or test script), politely ask any running instance
            // (even an elevated Admin instance!) to exit cleanly via UIPI-allowed WM_EXIT_RINKEY, then retry!
            if (!createdNew && forceReplace)
            {
                if (WM_EXIT_RINKEY != 0)
                {
                    Interop.NativeMethods.PostMessage(Interop.NativeMethods.HWND_BROADCAST, WM_EXIT_RINKEY, IntPtr.Zero, IntPtr.Zero);
                }
                for (int waitStep = 0; waitStep < 25 && !createdNew; waitStep++)
                {
                    Thread.Sleep(100);
                    createdNew = TryAcquireSingleInstanceMutex();
                }
            }

            if (!createdNew)
            {
                // If an older version (e.g., v2.2.0 [ADMIN]) is still holding the mutex, warn clearly instead of silently hijacking!
                if (forceReplace)
                {
                    MessageBox.Show(
                        $"Một phiên bản RinKey cũ hơn đang chạy ngầm với quyền Administrator (ADMIN) nên bản mới v{SystemService.CurrentVersion} chưa thể thay thế được.\n\nHãy chuột phải vào biểu tượng chữ V/E dưới khay hệ thống → chọn 'Thoát' (hoặc tắt RinKey.exe trong Task Manager), sau đó mở lại RinKey v{SystemService.CurrentVersion}!",
                        $"RinKey v{SystemService.CurrentVersion} — Cần tắt bản cũ đang chạy Admin",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    Shutdown();
                    return;
                }

                // Normal single-instance behavior: bring the already-running RinKey window to front
                try
                {
                    if (EventWaitHandle.TryOpenExisting(ShowWindowEventName, out var existingEvt))
                    {
                        existingEvt.Set();
                        existingEvt.Dispose();
                        Shutdown();
                        return;
                    }
                }
                catch { }

                if (WM_SHOW_RINKEY != 0)
                {
                    Interop.NativeMethods.PostMessage(Interop.NativeMethods.HWND_BROADCAST, WM_SHOW_RINKEY, IntPtr.Zero, IntPtr.Zero);
                    Shutdown();
                    return;
                }

                MessageBox.Show(
                    "RinKey đang chạy dưới khay hệ thống (biểu tượng chữ V xanh / E đỏ).\nNháy đúp biểu tượng đó để mở cài đặt!",
                    "RinKey", MessageBoxButton.OK, MessageBoxImage.Information);
                Shutdown();
                return;
            }

            StartSingleInstanceListener();

            Settings = SettingsService.Load();
            bool startMinimized = e.Args.Contains("--minimized", StringComparer.OrdinalIgnoreCase);

            // Auto-elevate ONLY on manual interactive launch (NEVER self-kill at Windows boot if UAC is blocked!)
            if (Settings.RunAsAdmin && !SystemService.IsRunningAsAdministrator() &&
                !startMinimized && !e.Args.Contains("--restarted", StringComparer.OrdinalIgnoreCase))
            {
                ReleaseMutexSafe();
                if (SystemService.RestartApplication(asAdmin: true))
                    return;

                // User clicked No on UAC -> re-acquire mutex and continue cleanly in User mode!
                try { _singleInstanceMutex = new Mutex(true, SingleInstanceMutexName, out _); } catch { }
            }

            ApplyTheme();
            SystemEvents.UserPreferenceChanged += SystemEvents_UserPreferenceChanged;
            SystemEvents.PowerModeChanged += SystemEvents_PowerModeChanged;
            SystemEvents.SessionSwitch += SystemEvents_SessionSwitch;

            HookService = new KeyboardHookService(Settings);
            HookService.VietnameseStateChanged += OnVietnameseStateChanged;
            HookService.MechanismChanged += mech => Dispatcher.BeginInvoke(() =>
            {
                SaveAndRefreshAll();
                ShowBalloon("RinKey", $"Đã chuyển cơ chế gõ sang: {mech}");
            });
            HookService.QuickEncodingChanged += enc => Dispatcher.BeginInvoke(() =>
            {
                Settings.Encoding = enc;
                SaveAndRefreshAll();
                ShowBalloon("RinKey", $"Đã chuyển bảng mã sang: {EncodingConverter.GetEncodingDisplayName(enc)}");
            });
            HookService.ActiveAppChanged += OnActiveAppChanged;
            HookService.CadStatusChanged += OnCadStatusChanged;
            HookService.ImeCompositionUpdated += (t, x, y, v) => ImeOverlay?.UpdateComposition(t, x, y, v);
            HookService.OpenSettingsTabRequested += tab => Dispatcher.BeginInvoke(() => ShowMainWindow(tab));
            HookService.ClipboardConvertRequested += () => Dispatcher.BeginInvoke(RunClipboardConversion);
            HookService.MacroToggleRequested += () => Dispatcher.BeginInvoke(() =>
            {
                Settings.MacroEnabled = !Settings.MacroEnabled;
                SaveAndRefreshAll();
                ShowBalloon("RinKey", Settings.MacroEnabled ? "Đã BẬT tính năng Gõ tắt" : "Đã TẮT tính năng Gõ tắt");
            });
            HookService.SpecialAppsToggleRequested += () => Dispatcher.BeginInvoke(() =>
            {
                Settings.SpecialAppRulesEnabled = !Settings.SpecialAppRulesEnabled;
                SaveAndRefreshAll();
                ShowBalloon("RinKey", Settings.SpecialAppRulesEnabled ? "Đã BẬT Trường hợp đặc biệt" : "Đã TẮT Trường hợp đặc biệt");
            });
            HookService.EngineResetCompleted += () => Dispatcher.BeginInvoke(() =>
            {
                UpdateTrayIcon();
                if (MainSettingsWindow?.IsVisible == true) MainSettingsWindow.RefreshDynamicVisuals();
                ShowBalloon("RinKey", "Đã Reset bộ gõ & làm mới bố cục bàn phím thành công!");
            });

            PhraseDictionaryEngine.EnsureLoaded();
            MacroEngine.SyncFromExternalFileIfPresent(Settings);
            HookService.SpellOverlayUpdated += (hint, isPhrase, x, y, show) => { if (show) SpellOverlay?.ShowMark(hint, isPhrase, x, y); else SpellOverlay?.HideMark(); };
            HookService.SentenceRestoreRequested += (raw, restored, enc) => Dispatcher.BeginInvoke(() => ShowSentenceRestoreDialog(raw, restored, enc));
            HookService.SelectionConvertRequested += () => Dispatcher.BeginInvoke(RunInPlaceSelectionConversionAsync);
            HookService.RemoteShortcutRequested += () => Dispatcher.BeginInvoke(ShowRemoteShortcutDialog);

            ImeOverlay = new CompositionWindow();
            SpellOverlay = new SpellOverlayWindow();
            TrayPopup = new TrayPopupWindow(this);
            MainSettingsWindow = new MainWindow(this);
            // Crucial: Ensure Win32 HWND exists even when launched silently (--minimized) so UIPI messages
            // WM_SHOW_RINKEY and WM_EXIT_RINKEY are ALWAYS received without needing MainWindow.Show()!
            try { new System.Windows.Interop.WindowInteropHelper(MainSettingsWindow).EnsureHandle(); } catch { }

            SetupTrayIcon();
            HookService.Start();

            // Background Startup Self-Healing: NEVER blocks boot/UI, NEVER turns off StartWithWindows after reboot!
            _ = SystemService.RefreshAndHealStartupAsync(Settings.StartWithWindows, Settings.RunAsAdmin)
                .ContinueWith(t =>
                {
                    if (t.IsCompletedSuccessfully)
                    {
                        Dispatcher.BeginInvoke(() =>
                        {
                            MainSettingsWindow?.UpdateStartupStatusDisplay(t.Result.IsEnabled, t.Result.StatusText);
                            if (TrayPopup?.IsVisible == true) TrayPopup.RefreshState();
                        });
                    }
                });

            if (Settings.ShowWindowOnStartup && !startMinimized)
            {
                ShowMainWindow();
            }
            // Chạy âm thầm dưới khay hệ thống khi khởi động cùng Windows (--minimized), không hiện thông báo mini.
        }
        catch (Exception ex)
        {
            string logPath = LogError("OnStartup", ex);
            MessageBox.Show(
                $"RinKey gặp lỗi khi khởi động:\n\n{ex.Message}\n\nChi tiết đã được lưu tại:\n{logPath}",
                "RinKey - Lỗi khởi động",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    private bool TryAcquireSingleInstanceMutex()
    {
        ReleaseMutexSafe();
        try
        {
            _singleInstanceMutex = new Mutex(true, SingleInstanceMutexName, out bool createdNew);
            if (!createdNew)
            {
                _singleInstanceMutex.Dispose();
                _singleInstanceMutex = null;
            }
            return createdNew;
        }
        catch (UnauthorizedAccessException)
        {
            _singleInstanceMutex = null;
            return false;
        }
        catch
        {
            _singleInstanceMutex = null;
            return false;
        }
    }

    private void StartSingleInstanceListener()
    {
        try
        {
            _showWindowEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowWindowEventName);
            _ipcCts = new CancellationTokenSource();
            var token = _ipcCts.Token;

            Task.Run(() =>
            {
                while (!token.IsCancellationRequested)
                {
                    if (_showWindowEvent.WaitOne(500))
                    {
                        if (!IsExiting)
                            Dispatcher.BeginInvoke(() => ShowMainWindow());
                    }
                }
            }, token);
        }
        catch { }
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        LogError("DispatcherUnhandledException", e.Exception);
        e.Handled = true;
    }

    private void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception ex) LogError("DomainUnhandledException", ex);
    }

    public static string LogError(string context, Exception ex)
    {
        string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RinKey");
        string logPath = Path.Combine(folder, "crash.log");
        try
        {
            Directory.CreateDirectory(folder);
            var fi = new FileInfo(logPath);
            if (fi.Exists && fi.Length > 512 * 1024)
            {
                try { File.Copy(logPath, logPath + ".old", overwrite: true); File.Delete(logPath); } catch { }
            }
            File.AppendAllText(logPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{context}]\n{ex}\n\n");
        }
        catch { }
        return logPath;
    }

    private long _lastLeftClickTick;
    private bool _preLeftClickVietnamese;

    private void SetupTrayIcon()
    {
        _trayIcon = new Forms.NotifyIcon
        {
            Visible = true,
            Text = "RinKey - Bộ gõ Tiếng Việt"
        };

        _trayIcon.MouseClick += (_, args) =>
        {
            Dispatcher.BeginInvoke(() =>
            {
                if (args.Button == Forms.MouseButtons.Left)
                {
                    long now = Environment.TickCount64;
                    int dblTime = Forms.SystemInformation.DoubleClickTime;
                    if (now - _lastLeftClickTick > dblTime)
                    {
                        _preLeftClickVietnamese = HookService.IsEffectiveVietnamese;
                    }
                    _lastLeftClickTick = now;
                    HookService.SetVietnameseEnabled(!HookService.IsEffectiveVietnamese);
                }
                else if (args.Button == Forms.MouseButtons.Right)
                {
                    ShowTrayPopup();
                }
            });
        };

        _trayIcon.DoubleClick += (_, _) => Dispatcher.BeginInvoke(() =>
        {
            // Restore the original V/E state before the first click of the double-click so opening Settings never flips V/E!
            if (HookService.IsEffectiveVietnamese != _preLeftClickVietnamese)
            {
                HookService.SetVietnameseEnabled(_preLeftClickVietnamese, playSound: false);
            }
            ShowMainWindow();
        });
        RebuildCachedIcons();
        UpdateTrayIcon();
    }

    public void RebuildCachedIcons()
    {
        try
        {
            string cv = GetPresetVietnameseHex();
            string ce = GetPresetEnglishHex();

            if (_cachedIconV == null || _cachedColorV != cv)
            {
                var oldV = _cachedIconV;
                _cachedIconV = IconGeneratorService.CreateStatusTrayIcon(true, cv);
                _cachedColorV = cv;
                oldV?.Dispose();
            }
            if (_cachedIconE == null || _cachedColorE != ce)
            {
                var oldE = _cachedIconE;
                _cachedIconE = IconGeneratorService.CreateStatusTrayIcon(false, ce);
                _cachedColorE = ce;
                oldE?.Dispose();
            }
        }
        catch (Exception ex)
        {
            LogError("RebuildCachedIcons", ex);
        }
    }

    public void UpdateTrayIcon()
    {
        if (_trayIcon == null) return;
        bool isV = HookService.IsEffectiveVietnamese;

        if (_cachedIconV == null || _cachedIconE == null ||
            _cachedColorV != GetPresetVietnameseHex() ||
            _cachedColorE != GetPresetEnglishHex())
        {
            RebuildCachedIcons();
        }

        _trayIcon.Icon = (isV ? _cachedIconV : _cachedIconE) ?? Drawing.SystemIcons.Application;

        string tip = isV
            ? (HookService.IsActiveWindowCad
                ? $"RinKey [V·CAD] · {EncodingConverter.GetEncodingDisplayName(HookService.EffectiveEncoding)}"
                : $"RinKey [V] · {Settings.InputMethod} · {HookService.EffectiveMechanism}")
            : "RinKey [E - Tiếng Anh]";
        _trayIcon.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
    }

    public void ApplyTheme()
    {
        try
        {
            bool useDark = SystemService.ResolveShouldUseDarkTheme(Settings.ThemeMode);
            string themeUri = useDark
                ? "pack://application:,,,/UI/Themes/DarkTheme.xaml"
                : "pack://application:,,,/UI/Themes/LightTheme.xaml";

            var merged = Resources.MergedDictionaries;
            if (merged.Count > 0)
                merged[0] = new ResourceDictionary { Source = new Uri(themeUri, UriKind.Absolute) };

            MainSettingsWindow?.ApplyWindowDarkTitlebar();
        }
        catch (Exception ex)
        {
            LogError("ApplyTheme", ex);
        }
    }

    private void SystemEvents_UserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category == UserPreferenceCategory.General && Settings.ThemeMode == AppThemeMode.System)
            Dispatcher.BeginInvoke(ApplyTheme);
    }

    private void SystemEvents_PowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        // Prevent silent Windows hook drop after Sleep / Modern Standby resume!
        if (e.Mode == PowerModes.Resume && !IsExiting)
        {
            Task.Delay(1200).ContinueWith(_ =>
            {
                if (!IsExiting)
                {
                    HookService?.ResetEngineAndHook();
                    Dispatcher.BeginInvoke(UpdateTrayIcon);
                }
            });
        }
    }

    private void SystemEvents_SessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        if (e.Reason == SessionSwitchReason.SessionUnlock && !IsExiting)
        {
            Dispatcher.BeginInvoke(() =>
            {
                if (_trayIcon != null) _trayIcon.Visible = true;
                UpdateTrayIcon();
            });
        }
    }

    private void OnVietnameseStateChanged(bool isVietnamese)
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Send, () =>
        {
            UpdateTrayIcon();
            if (MainSettingsWindow?.IsVisible == true) MainSettingsWindow.RefreshDynamicVisuals();
            if (TrayPopup?.IsVisible == true) TrayPopup.RefreshState();
        });
    }

    private void OnActiveAppChanged(string proc, bool isV, CharacterEncodingType enc, EngineMechanism mech)
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            UpdateTrayIcon();
            if (MainSettingsWindow?.IsVisible == true) MainSettingsWindow.RefreshDynamicVisuals();
        });
    }

    private void OnCadStatusChanged(string statusSummary, bool isCad)
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            if (MainSettingsWindow?.IsVisible == true) MainSettingsWindow.UpdateCadLiveStatus(statusSummary, isCad);
        });
    }

    public void ShowMainWindow(int? tabIndex = null)
    {
        if (MainSettingsWindow == null) return;
        if (tabIndex.HasValue) MainSettingsWindow.SelectTab(tabIndex.Value);
        MainSettingsWindow.LoadSettingsIntoUi();
        MainSettingsWindow.Show();
        MainSettingsWindow.WindowState = WindowState.Normal;
        MainSettingsWindow.Activate();
    }

    public void ShowTrayPopup() => TrayPopup?.ShowNearTray();

    public void SaveAndRefreshAll(bool reloadCollections = false)
    {
        SettingsService.SaveDebounced(Settings);
        HookService.SyncFromSettings();
        UpdateTrayIcon();
        if (MainSettingsWindow?.IsVisible == true)
        {
            if (reloadCollections) MainSettingsWindow.LoadSettingsIntoUi();
            else MainSettingsWindow.RefreshDynamicVisuals();
        }
        if (TrayPopup?.IsVisible == true) TrayPopup.RefreshState();
    }

    public string GetPresetVietnameseHex() => Settings.TrayIconPreset switch
    {
        TrayColorPreset.Blue => "#0284C7",
        TrayColorPreset.Red => "#DC2626",
        _ => "#16A34A"
    };

    public string GetPresetEnglishHex() => Settings.TrayIconPreset == TrayColorPreset.Red ? "#475569" : "#DC2626";

    private void ShowSentenceRestoreDialog(string raw, string restored, CharacterEncodingType enc)
    {
        try
        {
            var dlg = new RestoreConfirmWindow(raw, restored);
            if (dlg.ShowDialog() == true)
                Task.Delay(60).ContinueWith(_ => HookService.ApplyConfirmedSentenceRestore(raw, restored, enc));
        }
        catch { }
    }

    private void ShowRemoteShortcutDialog()
    {
        try
        {
            var dlg = new RemoteShortcutWindow(Settings);
            if (dlg.ShowDialog() == true && !string.IsNullOrEmpty(dlg.TextToSend))
            {
                string txt = dlg.TextToSend;
                bool useClip = dlg.UseClipboard;
                Task.Delay(80).ContinueWith(_ => HookService.InjectRemoteText(txt, useClip));
            }
        }
        catch { }
    }

    private async void RunInPlaceSelectionConversionAsync()
    {
        try
        {
            string? backup = Clipboard.ContainsText() ? Clipboard.GetText() : null;
            Interop.NativeMethods.SendCleanCtrlC();
            await Task.Delay(90);

            bool ok = Settings.ConvertAutoDetectSource
                ? EncodingConverter.ConvertClipboardAuto(Settings.ConvertTargetEncoding, Settings.PreserveWordRtfFormatting)
                : EncodingConverter.ConvertClipboard(Settings.ConvertSourceEncoding, Settings.ConvertTargetEncoding, Settings.PreserveWordRtfFormatting);

            if (ok)
            {
                await Task.Delay(35);
                Interop.NativeMethods.SendCtrlV();
                ShowBalloon("RinKey — Đã chuyển mã vùng chọn", $"Đã chuyển sang {EncodingConverter.GetEncodingDisplayName(Settings.ConvertTargetEncoding)}!");
            }
            if (backup != null)
            {
                await Task.Delay(120);
                try { Clipboard.SetText(backup); } catch { }
            }
        }
        catch { }
    }

    public void RunClipboardConversion()
    {
        bool ok = Settings.ConvertAutoDetectSource
            ? EncodingConverter.ConvertClipboardAuto(Settings.ConvertTargetEncoding, Settings.PreserveWordRtfFormatting)
            : EncodingConverter.ConvertClipboard(
                Settings.ConvertSourceEncoding,
                Settings.ConvertTargetEncoding,
                Settings.PreserveWordRtfFormatting);

        ShowBalloon("RinKey - Chuyển mã Clipboard",
            ok ? $"Đã chuyển mã từ {EncodingConverter.GetEncodingDisplayName(Settings.ConvertSourceEncoding)} sang {EncodingConverter.GetEncodingDisplayName(Settings.ConvertTargetEncoding)}!"
               : "Clipboard không có văn bản để chuyển mã.");
    }

    public void ShowBalloon(string title, string message)
    {
        try { _trayIcon?.ShowBalloonTip(1800, title, message, Forms.ToolTipIcon.Info); }
        catch { }
    }

    private void ReleaseMutexSafe()
    {
        try { _singleInstanceMutex?.ReleaseMutex(); } catch { }
        try { _singleInstanceMutex?.Dispose(); } catch { }
        _singleInstanceMutex = null;
    }

    public void ExitApplication()
    {
        IsExiting = true;
        SettingsService.FlushPending();
        try { _ipcCts?.Cancel(); } catch { }
        try { _showWindowEvent?.Dispose(); } catch { }
        SystemEvents.UserPreferenceChanged -= SystemEvents_UserPreferenceChanged;
        SystemEvents.PowerModeChanged -= SystemEvents_PowerModeChanged;
        SystemEvents.SessionSwitch -= SystemEvents_SessionSwitch;
        try { SpellOverlay?.Close(); } catch { }
        try { ImeOverlay?.Close(); } catch { }
        HookService?.Dispose();
        if (_trayIcon != null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
        }
        _cachedIconV?.Dispose();
        _cachedIconE?.Dispose();
        ReleaseMutexSafe();
        Shutdown();
    }
}
