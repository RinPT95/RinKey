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
using RinKey.Interop;
using RinKey.Models;
using RinKey.Services;
using RinKey.UI;

namespace RinKey;

public partial class App : Application
{
    private const string SingleInstanceMutexName = @"Local\RinKey_SingleInstance_Mutex_v2";
    private const string ShowWindowEventName = @"Local\RinKey_ShowWindow_Event_v2";

    public static readonly uint WM_SHOW_RINKEY = NativeMethods.RegisterWindowMessage("RINKEY_ACTIVATE_WINDOW_V2");
    public static readonly uint WM_EXIT_RINKEY = NativeMethods.RegisterWindowMessage("RINKEY_EXIT_FOR_UPDATE_V2");
    private Mutex? _singleInstanceMutex;
    private EventWaitHandle? _showWindowEvent;
    private CancellationTokenSource? _ipcCts;

    private Win32TrayIcon? _trayIcon;
    private IntPtr _cachedIconV;
    private IntPtr _cachedIconE;
    private string _cachedColorV = string.Empty;
    private string _cachedColorE = string.Empty;

    public AppSettings Settings { get; private set; } = new();
    public KeyboardHookService HookService { get; private set; } = null!;
    public MainWindow? MainSettingsWindow { get; private set; }
    public TrayPopupWindow? TrayPopup { get; private set; }
    public TrayContextMenuWindow? TrayContextMenu { get; private set; }
    public CompositionWindow? ImeOverlay { get; private set; }
    public SpellOverlayWindow? SpellOverlay { get; private set; }
    private CadFontPromptWindow? _activeCadPromptWindow;
    private readonly System.Collections.Generic.HashSet<string> _promptedCadDrawings = new(StringComparer.OrdinalIgnoreCase);
    private int _cadDrawingScanBusy;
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
            try { _activeCadPromptWindow?.Close(); } catch { }
            try { TrayContextMenu?.Close(); } catch { }
            try { TrayPopup?.Close(); } catch { }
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
                try { Console.WriteLine(report); } catch { }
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
            HookService.CadWindowDetected += OnCadWindowDetected;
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
            TrayContextMenu = new TrayContextMenuWindow(this);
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

            // Silent background cleanup of stale %TEMP%\.net\RinKey\<old_hash> single-file bundles (0ms startup impact)
            _ = Task.Run(async () =>
            {
                await Task.Delay(5000).ConfigureAwait(false);
                SystemService.CleanStaleTempCache(silentAutoRun: true);
            });

            int snapIdx = Array.FindIndex(e.Args, a => a.Equals("--ui-snapshot", StringComparison.OrdinalIgnoreCase));
            if (snapIdx >= 0 && snapIdx + 1 < e.Args.Length)
            {
                System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
                ShowMainWindow();
                _ = RunUiSnapshotSuiteAsync(e.Args[snapIdx + 1]);
                return;
            }

            if (Settings.ShowWindowOnStartup && !startMinimized)
            {
                ShowMainWindow();
            }
            // Chạy âm thầm dưới khay hệ thống khi khởi động cùng Windows (--minimized), không hiện thông báo mini.
        }
        catch (Exception ex)
        {
            string logPath = LogError("OnStartup", ex);
            if (!e.Args.Contains("--silent", StringComparer.OrdinalIgnoreCase))
            {
                MessageBox.Show(
                    $"RinKey gặp lỗi khi khởi động:\n\n{ex.Message}\n\nChi tiết đã được lưu tại:\n{logPath}",
                    "RinKey - Lỗi khởi động",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            else
            {
                try { Console.Error.WriteLine(ex); } catch { }
            }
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
            var evt = _showWindowEvent;
            var handles = new WaitHandle[] { evt, token.WaitHandle };

            Task.Run(() =>
            {
                try
                {
                    while (!token.IsCancellationRequested)
                    {
                        int signaled = WaitHandle.WaitAny(handles, 500);
                        if (signaled == 1) break;
                        if (signaled == 0 && !IsExiting)
                        {
                            Dispatcher.BeginInvoke(() => ShowMainWindow());
                        }
                    }
                }
                catch (ObjectDisposedException) { }
                catch (OperationCanceledException) { }
                catch { }
            });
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
        _trayIcon = new Win32TrayIcon
        {
            Text = "RinKey - Bộ gõ Tiếng Việt"
        };

        _trayIcon.LeftClick += () =>
        {
            if (IsExiting) return;
            Dispatcher.BeginInvoke(() =>
            {
                if (IsExiting) return;
                if (Settings.LeftClickTrayOpensFlyout)
                {
                    TrayContextMenu?.HideMenu();
                    if (TrayPopup?.IsVisible == true)
                        TrayPopup.HidePopup(animated: true);
                    else
                        ShowTrayPopup();
                }
                else
                {
                    long now = Environment.TickCount64;
                    uint dblTime = NativeMethods.GetDoubleClickTime();
                    if (dblTime == 0) dblTime = 500;
                    if (now - _lastLeftClickTick > dblTime)
                    {
                        _preLeftClickVietnamese = HookService.IsEffectiveVietnamese;
                    }
                    _lastLeftClickTick = now;
                    HookService.SetVietnameseEnabled(!HookService.IsEffectiveVietnamese);
                }
            });
        };

        _trayIcon.MiddleClick += () =>
        {
            if (IsExiting) return;
            Dispatcher.BeginInvoke(() =>
            {
                if (!IsExiting)
                    HookService.SetVietnameseEnabled(!HookService.IsEffectiveVietnamese);
            });
        };

        _trayIcon.RightClick += () =>
        {
            if (IsExiting) return;
            Dispatcher.BeginInvoke(() =>
            {
                if (IsExiting) return;
                TrayPopup?.HidePopup();
                ShowTrayContextMenu();
            });
        };

        _trayIcon.DoubleClick += () => Dispatcher.BeginInvoke(() =>
        {
            if (IsExiting) return;
            TrayPopup?.HidePopup();
            TrayContextMenu?.HideMenu();
            if (!Settings.LeftClickTrayOpensFlyout && HookService.IsEffectiveVietnamese != _preLeftClickVietnamese)
            {
                HookService.SetVietnameseEnabled(_preLeftClickVietnamese, playSound: false);
            }
            ShowMainWindow();
        });

        RebuildCachedIcons();
        UpdateTrayIcon();
        _trayIcon.Visible = true;
    }

    public void RebuildCachedIcons()
    {
        try
        {
            string cv = GetPresetVietnameseHex();
            string ce = GetPresetEnglishHex();

            if (_cachedIconV == IntPtr.Zero || _cachedColorV != cv)
            {
                IntPtr oldV = _cachedIconV;
                _cachedIconV = IconGeneratorService.CreateStatusTrayIconHandle(true, cv);
                _cachedColorV = cv;
                if (_trayIcon != null && HookService.IsEffectiveVietnamese)
                    _trayIcon.IconHandle = _cachedIconV;
                if (oldV != IntPtr.Zero && oldV != _cachedIconV)
                    NativeMethods.DestroyIcon(oldV);
            }
            if (_cachedIconE == IntPtr.Zero || _cachedColorE != ce)
            {
                IntPtr oldE = _cachedIconE;
                _cachedIconE = IconGeneratorService.CreateStatusTrayIconHandle(false, ce);
                _cachedColorE = ce;
                if (_trayIcon != null && !HookService.IsEffectiveVietnamese)
                    _trayIcon.IconHandle = _cachedIconE;
                if (oldE != IntPtr.Zero && oldE != _cachedIconE)
                    NativeMethods.DestroyIcon(oldE);
            }
        }
        catch (Exception ex)
        {
            LogError("RebuildCachedIcons", ex);
        }
    }

    public void UpdateTrayIcon()
    {
        if (_trayIcon == null || IsExiting) return;
        bool isV = HookService.IsEffectiveVietnamese;

        if (_cachedIconV == IntPtr.Zero || _cachedIconE == IntPtr.Zero ||
            _cachedColorV != GetPresetVietnameseHex() ||
            _cachedColorE != GetPresetEnglishHex())
        {
            RebuildCachedIcons();
        }

        _trayIcon.IconHandle = isV ? _cachedIconV : _cachedIconE;

        string tip = isV
            ? (HookService.IsActiveWindowCad
                ? $"RinKey [Vie·CAD] · {EncodingConverter.GetEncodingDisplayName(HookService.EffectiveEncoding)}"
                : $"RinKey [Vie] · {Settings.InputMethod} · {HookService.EffectiveMechanism}")
            : "RinKey [Eng]";
        _trayIcon.Text = tip.Length > 127 ? tip.Substring(0, 127) : tip;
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
        if (!IsExiting && e.Category == UserPreferenceCategory.General && Settings.ThemeMode == AppThemeMode.System)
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
        if (!IsExiting && e.Reason is SessionSwitchReason.SessionUnlock
            or SessionSwitchReason.SessionLogon
            or SessionSwitchReason.ConsoleConnect
            or SessionSwitchReason.RemoteConnect)
        {
            HookService?.RequestHookRefresh();
            Dispatcher.BeginInvoke(() =>
            {
                if (IsExiting) return;
                if (_trayIcon != null) _trayIcon.Visible = true;
                UpdateTrayIcon();
            });
        }
    }

    private void OnVietnameseStateChanged(bool isVietnamese)
    {
        if (IsExiting) return;
        Dispatcher.BeginInvoke(DispatcherPriority.Send, () =>
        {
            if (IsExiting) return;
            UpdateTrayIcon();
            if (MainSettingsWindow?.IsVisible == true) MainSettingsWindow.RefreshDynamicVisuals();
            if (TrayPopup?.IsVisible == true) TrayPopup.RefreshState();
            if (TrayContextMenu?.IsVisible == true) TrayContextMenu.RefreshMenuState();
        });
    }

    private void OnActiveAppChanged(string proc, bool isV, CharacterEncodingType enc, EngineMechanism mech)
    {
        if (IsExiting) return;
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            if (IsExiting) return;
            UpdateTrayIcon();
            if (MainSettingsWindow?.IsVisible == true) MainSettingsWindow.RefreshDynamicVisuals();
        });
    }

    private void OnCadStatusChanged(string statusSummary, bool isCad)
    {
        if (IsExiting) return;
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            if (IsExiting) return;
            if (MainSettingsWindow?.IsVisible == true) MainSettingsWindow.UpdateCadLiveStatus(statusSummary, isCad);
        });
    }

    private sealed record PendingCadScanReq(IntPtr Hwnd, string Proc, string Title);
    private PendingCadScanReq? _pendingCadScan;

    private void OnCadWindowDetected(IntPtr hwnd, string proc, string title)
    {
        if (IsExiting || !Settings.Cad.Enabled) return;
        Interlocked.Exchange(ref _pendingCadScan, new PendingCadScanReq(hwnd, proc, title));
        TryDrainPendingCadScan();
    }

    private void TryDrainPendingCadScan()
    {
        if (Interlocked.CompareExchange(ref _cadDrawingScanBusy, 1, 0) != 0) return;

        Task.Run(() =>
        {
            try
            {
                while (!IsExiting && Settings.Cad.Enabled)
                {
                    var req = Interlocked.Exchange(ref _pendingCadScan, null);
                    if (req == null) break;

                    var scan = CadDrawingFontScanner.InspectActiveCadWindow(req.Hwnd, req.Proc, Settings.Cad);
                    if (scan == null || IsExiting) continue;

                    // Synchronize live CAD encoding immediately without re-firing CadWindowDetected!
                    if (Settings.Cad.AutoSyncDrawingEncoding && scan.DominantEncoding.HasValue)
                    {
                        HookService.RefreshActiveCadEncoding();
                    }

                    var captured = scan;
                    Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
                    {
                        if (IsExiting) return;
                        MainSettingsWindow?.ApplyCadDrawingScanResult(captured);
                        if (captured.HasMissingFonts && Settings.Cad.AutoPromptMissingFonts)
                        {
                            ShowCadMissingFontProposal(captured, forcePrompt: false);
                        }
                    });
                }
            }
            catch { }
            finally
            {
                Interlocked.Exchange(ref _cadDrawingScanBusy, 0);
                // Re-acquire if a newer MDI tab switch arrived in the small window after _pendingCadScan was drained
                if (Volatile.Read(ref _pendingCadScan) != null && !IsExiting)
                {
                    TryDrainPendingCadScan();
                }
            }
        });
    }

    public CadDrawingScanResult? ScanCurrentlyRunningCadDrawing()
    {
        if (HookService.IsActiveWindowCad && HookService.ActiveWindowHandle != IntPtr.Zero)
        {
            return CadDrawingFontScanner.InspectActiveCadWindow(
                HookService.ActiveWindowHandle, HookService.ActiveProcessName, Settings.Cad);
        }

        try
        {
            var procs = Process.GetProcesses();
            try
            {
                foreach (var p in procs)
                {
                    try
                    {
                        string exeName = p.ProcessName + ".exe";
                        if (p.MainWindowHandle != IntPtr.Zero && CadFontEngine.IsCadProcess(exeName, Settings.Cad))
                        {
                            var res = CadDrawingFontScanner.InspectActiveCadWindow(p.MainWindowHandle, exeName, Settings.Cad);
                            if (res != null) return res;
                        }
                    }
                    catch { }
                }
            }
            finally
            {
                foreach (var p in procs)
                {
                    try { p.Dispose(); } catch { }
                }
            }
        }
        catch { }

        return null;
    }

    public void ShowCadMissingFontProposal(CadDrawingScanResult scan, bool forcePrompt)
    {
        if (IsExiting || !scan.HasMissingFonts) return;

        string promptKey = !string.IsNullOrWhiteSpace(scan.DrawingPath)
            ? scan.DrawingPath
            : scan.DrawingDisplayName;

        if (!forcePrompt && !string.IsNullOrWhiteSpace(promptKey) && !_promptedCadDrawings.Add(promptKey))
            return;
        if (!string.IsNullOrWhiteSpace(promptKey))
            _promptedCadDrawings.Add(promptKey);

        try
        {
            if (_activeCadPromptWindow != null && _activeCadPromptWindow.IsLoaded)
            {
                _activeCadPromptWindow.BindScanResult(scan);
                _activeCadPromptWindow.Activate();
                return;
            }

            bool isDark = SystemService.ResolveShouldUseDarkTheme(Settings.ThemeMode);
            var win = new CadFontPromptWindow(scan, isDark, onInstalledCallback: activeScan =>
            {
                Dispatcher.BeginInvoke(() =>
                {
                    MainSettingsWindow?.RefreshInstalledFontsListIfLoaded();
                    if (!string.IsNullOrWhiteSpace(activeScan.DrawingPath) && File.Exists(activeScan.DrawingPath))
                    {
                        var refreshed = CadDrawingFontScanner.ScanDrawingFile(
                            activeScan.DrawingPath, Settings.Cad, activeScan.RunningCadExePath);
                        MainSettingsWindow?.ApplyCadDrawingScanResult(refreshed);
                    }
                    HookService.RefreshActiveCadEncoding();
                });
            });
            win.Closed += (_, _) =>
            {
                if (ReferenceEquals(_activeCadPromptWindow, win))
                    _activeCadPromptWindow = null;
            };
            _activeCadPromptWindow = win;
            win.Show();
        }
        catch (Exception ex)
        {
            LogError("ShowCadMissingFontProposal", ex);
        }
    }

    public void ShowMainWindow(int? tabIndex = null)
    {
        if (MainSettingsWindow == null || IsExiting) return;
        TrayPopup?.HidePopup();
        TrayContextMenu?.HideMenu();
        if (tabIndex.HasValue) MainSettingsWindow.SelectTab(tabIndex.Value);
        MainSettingsWindow.LoadSettingsIntoUi();
        MainSettingsWindow.CancelPendingCloseAnimation();
        MainSettingsWindow.Show();
        MainSettingsWindow.WindowState = WindowState.Normal;
        MainSettingsWindow.Activate();
    }

    public void ShowTrayPopup()
    {
        if (IsExiting) return;
        TrayContextMenu?.HideMenu();
        TrayPopup?.ShowNearTray();
    }

    public void ShowTrayContextMenu()
    {
        if (IsExiting) return;
        TrayPopup?.HidePopup();
        TrayContextMenu?.ShowAtCursor();
    }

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
        if (TrayContextMenu?.IsVisible == true) TrayContextMenu.RefreshMenuState();
    }

    public string GetPresetVietnameseHex() => Settings.TrayIconPreset switch
    {
        TrayColorPreset.Blue => "#0EA5E9",
        TrayColorPreset.Red => "#EF4444",
        _ => "#10B981"
    };

    public string GetPresetEnglishHex() => Settings.TrayIconPreset == TrayColorPreset.Red ? "#475569" : "#EF4444";

    private int _selectionConvBusy;

    private IntPtr CaptureExternalTargetWindow()
    {
        IntPtr fg = Interop.NativeMethods.GetForegroundWindow();
        if (fg != IntPtr.Zero)
        {
            Interop.NativeMethods.GetWindowThreadProcessId(fg, out uint pid);
            if (pid != (uint)Environment.ProcessId) return fg;
        }
        return IntPtr.Zero;
    }

    private void ShowSentenceRestoreDialog(string raw, string restored, CharacterEncodingType enc)
    {
        try
        {
            IntPtr targetHwnd = CaptureExternalTargetWindow();
            var dlg = new RestoreConfirmWindow(raw, restored);
            if (dlg.ShowDialog() == true && !string.IsNullOrEmpty(dlg.EditedText))
            {
                string finalText = dlg.EditedText;
                if (targetHwnd != IntPtr.Zero) Interop.NativeMethods.SetForegroundWindow(targetHwnd);
                Task.Delay(65).ContinueWith(_ =>
                {
                    if (targetHwnd != IntPtr.Zero) Interop.NativeMethods.SetForegroundWindow(targetHwnd);
                    HookService.ApplyConfirmedSentenceRestore(raw, finalText, enc);
                });
            }
            else if (targetHwnd != IntPtr.Zero)
            {
                Interop.NativeMethods.SetForegroundWindow(targetHwnd);
            }
        }
        catch { }
    }

    public void ShowPhraseDictionaryDialog(Window? owner = null)
    {
        try
        {
            var dlg = new PhraseDictionaryWindow();
            if (owner != null && owner.IsVisible) dlg.Owner = owner;
            else dlg.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            dlg.ShowDialog();
        }
        catch (Exception ex)
        {
            LogError("ShowPhraseDictionaryDialog", ex);
        }
    }

    public void ShowRemoteShortcutDialog()
    {
        try
        {
            IntPtr targetHwnd = CaptureExternalTargetWindow();
            var dlg = new RemoteShortcutWindow(Settings);
            if (dlg.ShowDialog() == true && !string.IsNullOrEmpty(dlg.TextToSend))
            {
                string txt = dlg.TextToSend;
                bool useClip = dlg.UseClipboard;
                if (targetHwnd != IntPtr.Zero) Interop.NativeMethods.SetForegroundWindow(targetHwnd);
                Task.Delay(85).ContinueWith(_ =>
                {
                    if (targetHwnd != IntPtr.Zero) Interop.NativeMethods.SetForegroundWindow(targetHwnd);
                    HookService.InjectRemoteText(txt, useClip);
                });
            }
            else if (targetHwnd != IntPtr.Zero)
            {
                Interop.NativeMethods.SetForegroundWindow(targetHwnd);
            }
        }
        catch { }
    }

    private async void RunInPlaceSelectionConversionAsync()
    {
        if (Interlocked.CompareExchange(ref _selectionConvBusy, 1, 0) != 0) return;
        try
        {
            string? backupText = Clipboard.ContainsText() ? Clipboard.GetText() : null;
            string? backupRtf = Clipboard.ContainsData(DataFormats.Rtf) ? Clipboard.GetData(DataFormats.Rtf) as string : null;

            uint seqBefore = Interop.NativeMethods.GetClipboardSequenceNumber();
            Interop.NativeMethods.SendCleanCtrlC();

            bool copied = false;
            for (int elapsed = 0; elapsed < 240; elapsed += 15)
            {
                await Task.Delay(15);
                if (Interop.NativeMethods.GetClipboardSequenceNumber() != seqBefore)
                {
                    copied = true;
                    break;
                }
            }
            if (!copied) return;

            bool ok = Settings.ConvertAutoDetectSource
                ? EncodingConverter.ConvertClipboardAuto(
                    Settings.ConvertTargetEncoding,
                    Settings.PreserveWordRtfFormatting,
                    Settings.ConvertRenameFonts,
                    Settings.ConvertRemoveDiacritics)
                : EncodingConverter.ConvertClipboard(
                    Settings.ConvertSourceEncoding,
                    Settings.ConvertTargetEncoding,
                    Settings.PreserveWordRtfFormatting,
                    Settings.ConvertRemoveDiacritics,
                    caseMode: null,
                    renameFonts: Settings.ConvertRenameFonts);

            if (ok)
            {
                await Task.Delay(35);
                Interop.NativeMethods.SendCtrlV();
                ShowBalloon("RinKey — Đã chuyển mã vùng chọn",
                    $"Đã chuyển sang {EncodingConverter.GetEncodingDisplayName(Settings.ConvertTargetEncoding)}!");
            }

            if (backupText != null || backupRtf != null)
            {
                await Task.Delay(140);
                try
                {
                    var restoreObj = new DataObject();
                    if (backupText != null)
                    {
                        restoreObj.SetData(DataFormats.UnicodeText, backupText);
                        restoreObj.SetData(DataFormats.Text, backupText);
                    }
                    if (!string.IsNullOrEmpty(backupRtf))
                    {
                        restoreObj.SetData(DataFormats.Rtf, backupRtf);
                    }
                    Clipboard.SetDataObject(restoreObj, true);
                }
                catch { }
            }
        }
        catch { }
        finally
        {
            Interlocked.Exchange(ref _selectionConvBusy, 0);
        }
    }

    public void RunClipboardConversion()
    {
        bool ok = Settings.ConvertAutoDetectSource
            ? EncodingConverter.ConvertClipboardAuto(
                Settings.ConvertTargetEncoding,
                Settings.PreserveWordRtfFormatting,
                Settings.ConvertRenameFonts,
                Settings.ConvertRemoveDiacritics)
            : EncodingConverter.ConvertClipboard(
                Settings.ConvertSourceEncoding,
                Settings.ConvertTargetEncoding,
                Settings.PreserveWordRtfFormatting,
                Settings.ConvertRemoveDiacritics,
                caseMode: null,
                renameFonts: Settings.ConvertRenameFonts);

        string srcLabel = Settings.ConvertAutoDetectSource
            ? "Tự động (Đa bảng mã)"
            : EncodingConverter.GetEncodingDisplayName(Settings.ConvertSourceEncoding);
        ShowBalloon("RinKey - Chuyển mã Clipboard",
            ok ? $"Đã chuyển mã từ {srcLabel} sang {EncodingConverter.GetEncodingDisplayName(Settings.ConvertTargetEncoding)}!"
               : "Clipboard không có văn bản để chuyển mã.");
    }

    public void ShowBalloon(string title, string message)
    {
        try { _trayIcon?.ShowBalloonTip(1800, title, message); }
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
        if (IsExiting) return;
        IsExiting = true;
        SettingsService.FlushPending();
        try { _ipcCts?.Cancel(); } catch { }
        try { _showWindowEvent?.Dispose(); _showWindowEvent = null; } catch { }
        try { _ipcCts?.Dispose(); _ipcCts = null; } catch { }
        SystemEvents.UserPreferenceChanged -= SystemEvents_UserPreferenceChanged;
        SystemEvents.PowerModeChanged -= SystemEvents_PowerModeChanged;
        SystemEvents.SessionSwitch -= SystemEvents_SessionSwitch;
        try { _activeCadPromptWindow?.Close(); } catch { }
        try { TrayContextMenu?.Close(); } catch { }
        try { TrayPopup?.Close(); } catch { }
        try { SpellOverlay?.Close(); } catch { }
        try { ImeOverlay?.Close(); } catch { }
        try { MainSettingsWindow?.Close(); } catch { }
        HookService?.Dispose();
        if (_trayIcon != null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _trayIcon = null;
        }
        if (_cachedIconV != IntPtr.Zero) { NativeMethods.DestroyIcon(_cachedIconV); _cachedIconV = IntPtr.Zero; }
        if (_cachedIconE != IntPtr.Zero) { NativeMethods.DestroyIcon(_cachedIconE); _cachedIconE = IntPtr.Zero; }
        ReleaseMutexSafe();
        Shutdown();
    }

    private static void SaveWindowPng(Window win, string outPath, double dpiScale = 1.5)
    {
        win.UpdateLayout();
        int dpi = (int)Math.Round(96.0 * dpiScale);
        int w = Math.Max(320, (int)Math.Ceiling(win.ActualWidth * dpiScale));
        int h = Math.Max(240, (int)Math.Ceiling(win.ActualHeight * dpiScale));
        var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(w, h, dpi, dpi, System.Windows.Media.PixelFormats.Pbgra32);
        rtb.Render(win);
        var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
        enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        using var fs = new FileStream(outPath, FileMode.Create, FileAccess.Write);
        enc.Save(fs);
    }

    private static void SaveTrayFlyoutPng(TrayPopupWindow tray, int groupIndex, bool darkBackdrop, string outPath)
    {
        tray.Show();
        tray.OpenFlyoutForSnapshot(groupIndex);
        tray.UpdateLayout();

        var flyoutBd = tray.GetActiveFlyoutBorder(groupIndex);
        flyoutBd?.Measure(new Size(440, 400));
        flyoutBd?.Arrange(new Rect(0, 0, flyoutBd.DesiredSize.Width, flyoutBd.DesiredSize.Height));
        flyoutBd?.UpdateLayout();

        double trayW = Math.Max(350, tray.ActualWidth);
        double trayH = Math.Max(420, tray.ActualHeight);
        double flyW = flyoutBd?.ActualWidth > 10 ? flyoutBd.ActualWidth : 300;
        double flyH = flyoutBd?.ActualHeight > 10 ? flyoutBd.ActualHeight : 195;
        double canvasW = flyW + trayW + 34;
        double canvasH = Math.Max(trayH + 24, 460);

        var dv = new System.Windows.Media.DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            var bgColor = darkBackdrop
                ? System.Windows.Media.Color.FromRgb(0x0B, 0x0F, 0x17)
                : System.Windows.Media.Color.FromRgb(0xE7, 0xEE, 0xF8);
            var bgBrush = new System.Windows.Media.SolidColorBrush(bgColor);
            bgBrush.Freeze();
            dc.DrawRectangle(bgBrush, null, new Rect(0, 0, canvasW, canvasH));
            if (flyoutBd != null)
            {
                double flyY = Math.Clamp(trayH - flyH - 54, 16, canvasH - flyH - 12);
                dc.DrawRectangle(new System.Windows.Media.VisualBrush(flyoutBd) { Stretch = System.Windows.Media.Stretch.None },
                    null, new Rect(14, flyY, flyW, flyH));
            }
            dc.DrawRectangle(new System.Windows.Media.VisualBrush(tray) { Stretch = System.Windows.Media.Stretch.None },
                null, new Rect(14 + flyW + 6, 12, trayW, trayH));
        }

        int pxW = (int)Math.Ceiling(canvasW * 1.5);
        int pxH = (int)Math.Ceiling(canvasH * 1.5);
        var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(pxW, pxH, 144, 144, System.Windows.Media.PixelFormats.Pbgra32);
        rtb.Render(dv);
        var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
        enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        using var fs = new FileStream(outPath, FileMode.Create, FileAccess.Write);
        enc.Save(fs);
        tray.HidePopup();
    }

    private static void SaveTrayContextMenuPng(TrayContextMenuWindow ctx, int subIndex, bool darkBackdrop, string outPath)
    {
        ctx.Show();
        ctx.OpenSubmenuForSnapshot(subIndex);
        ctx.UpdateLayout();

        var subBd = ctx.GetActiveSubmenuBorder(subIndex);
        subBd?.Measure(new Size(320, 360));
        subBd?.Arrange(new Rect(0, 0, subBd.DesiredSize.Width, subBd.DesiredSize.Height));
        subBd?.UpdateLayout();

        double menuW = Math.Max(268, ctx.ActualWidth);
        double menuH = Math.Max(320, ctx.ActualHeight);
        double subW = subBd?.ActualWidth > 10 ? subBd.ActualWidth : 215;
        double subH = subBd?.ActualHeight > 10 ? subBd.ActualHeight : 200;
        double canvasW = subW + menuW + 34;
        double canvasH = Math.Max(menuH + 28, subH + 80);

        var dv = new System.Windows.Media.DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            var bgColor = darkBackdrop
                ? System.Windows.Media.Color.FromRgb(0x0B, 0x0F, 0x17)
                : System.Windows.Media.Color.FromRgb(0xE7, 0xEE, 0xF8);
            var bgBrush = new System.Windows.Media.SolidColorBrush(bgColor);
            bgBrush.Freeze();
            dc.DrawRectangle(bgBrush, null, new Rect(0, 0, canvasW, canvasH));
            if (subBd != null)
            {
                // Render submenu flipped cleanly to the LEFT (near right screen edge verification!)
                double subY = Math.Clamp(118, 16, canvasH - subH - 12);
                dc.DrawRectangle(new System.Windows.Media.VisualBrush(subBd) { Stretch = System.Windows.Media.Stretch.None },
                    null, new Rect(14, subY, subW, subH));
            }
            dc.DrawRectangle(new System.Windows.Media.VisualBrush(ctx) { Stretch = System.Windows.Media.Stretch.None },
                null, new Rect(14 + subW + 4, 14, menuW, menuH));
        }

        int pxW = (int)Math.Ceiling(canvasW * 1.5);
        int pxH = (int)Math.Ceiling(canvasH * 1.5);
        var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(pxW, pxH, 144, 144, System.Windows.Media.PixelFormats.Pbgra32);
        rtb.Render(dv);
        var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
        enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        using var fs = new FileStream(outPath, FileMode.Create, FileAccess.Write);
        enc.Save(fs);
        ctx.HideMenu();
    }

    private async Task RunUiSnapshotSuiteAsync(string outDir)
    {
        var origTheme = Settings.ThemeMode;
        // Deterministic, pixel-stable captures: no open/close zoom transitions while snapshotting.
        UI.WindowZoomAnimator.Disabled = true;
        try
        {
            Directory.CreateDirectory(outDir);
            await Task.Delay(320);
            if (MainSettingsWindow == null) { ExitApplication(); return; }

            // Force clean dark baseline first
            Settings.ThemeMode = AppThemeMode.Dark;
            Settings.UseModernGui = true;
            ApplyTheme();
            MainSettingsWindow.Width = 930;
            MainSettingsWindow.Height = 685;
            MainSettingsWindow.LoadSettingsIntoUi();

            // State 1: Full Expanded Dashboard — Dark Mode Bento Layout (Tab 0 Gõ phím)
            MainSettingsWindow.SetSnapshotState(0, scrollBottom: false, showCustomKeys: false);
            await Task.Delay(150);
            SaveWindowPng(MainSettingsWindow, Path.Combine(outDir, "01_dashboard_dark_bento.png"));

            // State 2: Compact Min-Size Responsive Scaling (780x550 at 150% DPI = 144 DPI) — proves 'Ứng dụng: RinKey' is NEVER clipped!
            MainSettingsWindow.Width = 780;
            MainSettingsWindow.Height = 550;
            MainSettingsWindow.UpdateLayout();
            await Task.Delay(140);
            SaveWindowPng(MainSettingsWindow, Path.Combine(outDir, "02_dashboard_compact_minsize.png"));

            // Restore standard 930x685 for remaining tabs
            MainSettingsWindow.Width = 930;
            MainSettingsWindow.Height = 685;
            MainSettingsWindow.UpdateLayout();

            // State 3A: System Tab Top (verifies image_3.png removed '--minimized' on Startup card)
            MainSettingsWindow.SetSnapshotState(6, scrollBottom: false, showCustomKeys: false);
            await Task.Delay(150);
            SaveWindowPng(MainSettingsWindow, Path.Combine(outDir, "03_dashboard_system_startup.png"));

            // State 3B: System Tab Bottom (verifies image_2.png 'Cập nhật phần mềm' unclipped + Vie/Eng + clean card wrapping)
            MainSettingsWindow.SetSnapshotState(6, scrollBottom: true, showCustomKeys: false);
            await Task.Delay(150);
            SaveWindowPng(MainSettingsWindow, Path.Combine(outDir, "03b_dashboard_system_update.png"));

            // State 3C: Font Manager Tab (verifies image_4.png & image_5.png clean Google Fonts & subtitle without parentheses / SHA-256 text)
            MainSettingsWindow.SetSnapshotState(8, scrollBottom: false, showCustomKeys: false);
            await Task.Delay(220);
            SaveWindowPng(MainSettingsWindow, Path.Combine(outDir, "04_dashboard_fonts_clean.png"));

            // State 3C-2 (v2.8.5): CAD / MicroStation Tab + Missing CAD Font Proposal Dialog
            var sampleCadScan = new CadDrawingScanResult
            {
                DrawingPath = @"D:\DuAn_GiaoThong\BinhDo_TuyenChinh_TCVN3.dwg",
                DrawingDisplayName = "BinhDo_TuyenChinh_TCVN3.dwg",
                CadVersionTag = "DWG AC1032 (AutoCAD 2018–2026)",
                ActiveStyleFont = ".VnTimeH",
                DominantEncoding = CharacterEncodingType.Tcvn3Abc,
                Fonts = new System.Collections.Generic.List<CadDetectedFontInfo>
                {
                    new() { RawReference = "vhtime.ttf", NormalizedName = ".VnTimeH", IsShxOrRsc = false, DetectedEncoding = CharacterEncodingType.Tcvn3Abc, IsMissing = true, AvailableInAutoPack = true },
                    new() { RawReference = "vnsimli.shx", NormalizedName = "vnsimli.shx", IsShxOrRsc = true, DetectedEncoding = CharacterEncodingType.Tcvn3Abc, IsMissing = true, AvailableInAutoPack = true },
                    new() { RawReference = "vtimesn.ttf", NormalizedName = "VNI-Times", IsShxOrRsc = false, DetectedEncoding = CharacterEncodingType.VniWindows, IsMissing = true, AvailableInAutoPack = true },
                    new() { RawReference = "romans.shx", NormalizedName = "romans.shx", IsShxOrRsc = true, DetectedEncoding = null, IsMissing = false, AvailableInAutoPack = false }
                }
            };
            MainSettingsWindow.Height = 830;
            MainSettingsWindow.ApplyCadDrawingScanResult(sampleCadScan);
            MainSettingsWindow.UpdateCadLiveStatus("✓ AutoCAD 2025 (acad.exe) · Font [.VnTimeH] → TCVN3 (ABC)", true);
            MainSettingsWindow.SetSnapshotState(4, scrollBottom: false, showCustomKeys: false);
            MainSettingsWindow.UpdateLayout();
            await Task.Delay(180);
            SaveWindowPng(MainSettingsWindow, Path.Combine(outDir, "04b_dashboard_cad_fonts.png"));
            MainSettingsWindow.Height = 685;
            MainSettingsWindow.UpdateLayout();

            var cadPromptWin = new CadFontPromptWindow(sampleCadScan, isDarkTheme: true);
            cadPromptWin.WindowStartupLocation = WindowStartupLocation.Manual;
            cadPromptWin.Left = 180;
            cadPromptWin.Top = 140;
            cadPromptWin.Show();
            cadPromptWin.UpdateLayout();
            await Task.Delay(160);
            SaveWindowPng(cadPromptWin, Path.Combine(outDir, "11_cad_missing_font_prompt.png"));
            cadPromptWin.Close();

            // State 3D: About Tab Full View (verifies new RV 3D Glassmorphism Logo, Copyright/Donate intact, and Concise Version History v1.0->v2.8.4)
            MainSettingsWindow.Height = 895;
            MainSettingsWindow.UpdateLayout();
            MainSettingsWindow.SetSnapshotState(7, scrollBottom: false, showCustomKeys: false);
            await Task.Delay(160);
            SaveWindowPng(MainSettingsWindow, Path.Combine(outDir, "05_dashboard_about_concise.png"));
            MainSettingsWindow.Height = 685;
            MainSettingsWindow.UpdateLayout();

            // State 3E (v2.8.4): Maximized — verifies WM_GETMINMAXINFO work-area fit, centered sidebar card & aligned title bar
            MainSettingsWindow.SetSnapshotState(0, scrollBottom: false, showCustomKeys: false);
            MainSettingsWindow.WindowState = WindowState.Maximized;
            MainSettingsWindow.UpdateLayout();
            await Task.Delay(260);
            SaveWindowPng(MainSettingsWindow, Path.Combine(outDir, "09_dashboard_maximized.png"));
            MainSettingsWindow.WindowState = WindowState.Normal;
            MainSettingsWindow.Width = 930;
            MainSettingsWindow.Height = 685;
            MainSettingsWindow.UpdateLayout();
            await Task.Delay(160);

            // State 3F (v2.8.4): Zoom open/close transition captured at a deterministic mid-frame (scale 0.95, opacity 0.55)
            UI.WindowZoomAnimator.ApplyFrame(MainSettingsWindow.RootWindowBorder, 0.95, 0.55);
            MainSettingsWindow.UpdateLayout();
            await Task.Delay(60);
            SaveWindowPng(MainSettingsWindow, Path.Combine(outDir, "10_zoom_transition_midframe.png"));
            UI.WindowZoomAnimator.Reset(MainSettingsWindow.RootWindowBorder);
            MainSettingsWindow.UpdateLayout();

            // State 4: System Tray Mini Flyout (TrayPopupWindow) in Dark Mode with cascading submenu
            if (TrayPopup != null)
            {
                await Task.Delay(120);
                SaveTrayFlyoutPng(TrayPopup, groupIndex: 2, darkBackdrop: true, Path.Combine(outDir, "06_tray_mini_flyout_dark.png"));
            }

            // State 5: Custom Frameless Glassmorphic Tray Context Menu (TrayContextMenuWindow) with submenu flipped near right screen edge
            if (TrayContextMenu != null)
            {
                await Task.Delay(120);
                SaveTrayContextMenuPng(TrayContextMenu, subIndex: 0, darkBackdrop: true, Path.Combine(outDir, "07_tray_context_menu_dark.png"));
            }

            // State 6: Adaptive Light Mode Dashboard (WCAG 2.1 AA Daylight Hierarchy)
            Settings.ThemeMode = AppThemeMode.Light;
            ApplyTheme();
            MainSettingsWindow.SetSnapshotState(0, scrollBottom: false, showCustomKeys: false);
            MainSettingsWindow.RefreshDynamicVisuals();
            await Task.Delay(150);
            SaveWindowPng(MainSettingsWindow, Path.Combine(outDir, "08_dashboard_light_adaptive.png"));
        }
        catch (Exception ex)
        {
            LogError("RunUiSnapshotSuiteAsync", ex);
        }
        finally
        {
            Settings.ThemeMode = origTheme;
            ExitApplication();
        }
    }
}
