using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using RinKey.Interop;
using RinKey.Models;
using RinKey.Services;

namespace RinKey.Core;

public sealed class KeyboardHookService : IDisposable
{
    private readonly AppSettings _settings;
    private readonly VietnameseEngine _engine = new();
    private readonly object _engineLock = new();
    private readonly object _lifecycleLock = new();

    private readonly byte[] _keyStateBuf = new byte[256];
    private readonly StringBuilder _unicodeScratch = new(8);

    // Serialized Clipboard Engine (prevents overlapping paste / lost user clipboard in CAD mode!)
    private readonly SemaphoreSlim _clipboardSemaphore = new(1, 1);
    private int _pendingClipboardOps;
    private string? _savedUserClipboard;

    // Sentence Word History Stack (enables instant Backspace back into previous words in ANY app)
    private readonly List<HistoryWord> _wordHistory = new(20);
    private struct HistoryWord
    {
        public string UnicodeWord;
        public int TrailingSpaces;
    }

    private sealed record PendingCaretProbe(long Gen, string Word, IntPtr RootHwnd, IntPtr FocusHwnd);
    private long _caretProbeGen;
    private PendingCaretProbe? _pendingProbe;
    private long _windowRefreshGen;
    private long _titleRefreshGen;

    // Dedicated Highest-Priority Win32 Hook Thread (completely isolated from WPF UI!)
    private Thread? _hookThread;
    private uint _hookThreadId;
    private ManualResetEventSlim? _hookReadyEvent;
    private volatile bool _isRunning;
    private volatile bool _usingRawMouseInput;

    // Strong delegate references so GC NEVER collects hook callbacks
    private NativeMethods.LowLevelHookProc? _kbdProc;
    private NativeMethods.LowLevelHookProc? _mouseProc;
    private NativeMethods.WinEventDelegate? _winEventProc;

    private IntPtr _kbdHookId = IntPtr.Zero;
    private IntPtr _mouseHookId = IntPtr.Zero;
    private IntPtr _winEventHookId = IntPtr.Zero;
    private IntPtr _winEventMinimizeHookId = IntPtr.Zero;
    private IntPtr _rawInputSinkHwnd = IntPtr.Zero;
    private readonly object _windowSyncLock = new();

    private const uint WM_RINKEY_REHOOK = 0x8052;

    private Timer? _cadFontPollTimer;
    private volatile bool _isActiveWindowCad;
    private volatile bool _cadTimerActive;
    private IntPtr _activeHwnd = IntPtr.Zero;
    private long _activeHwndSinceTick;

    private volatile string _activeProcessName = string.Empty;
    private volatile string _lastUserAppProcessName = string.Empty;
    private volatile string _activeWindowTitle = string.Empty;
    private volatile string _activeWindowClass = string.Empty;
    private IntPtr _cachedHkl = IntPtr.Zero;
    private volatile bool _cachedIsStandardLatinLayout = true;
    private volatile bool _cachedAllowAutocompleteClear;
    private volatile InjectionStrategy _cachedStrategy = InjectionStrategy.FastDiffUnicode;
    private volatile bool _isBrowserWindow;
    private volatile bool _browserOmniboxLikely;
    private IntPtr _omniboxActiveBrowserHwnd = IntPtr.Zero;
    private volatile bool _hasTitleFilteredAppRules;
    private volatile bool _cadPreferClipboard;
    private volatile string _cadStatusSummary = "Đang chờ tiến trình AutoCAD / MicroStation...";

    private volatile CharacterEncodingType _effectiveEncoding;
    private volatile EngineMechanism _effectiveMechanism;
    private volatile bool _effectiveVietnamese;
    private volatile bool _isCurrentAppExcluded;
    private volatile bool _isCurrentAppForcedRule;

    private bool _chordInProgress;
    private bool _chordInvalidatedByNonModifier;
    private bool _peakCtrl, _peakShift, _peakAlt, _peakWin;
    private long _lastHotkeyTick;

    public volatile bool IsCapturingHotkey;
    private bool _imeComposing;

    public event Action<bool>? VietnameseStateChanged;
    public event Action<EngineMechanism>? MechanismChanged;
    public event Action<CharacterEncodingType>? QuickEncodingChanged;
    public event Action<string, bool, CharacterEncodingType, EngineMechanism>? ActiveAppChanged;
    public event Action<string, bool>? CadStatusChanged;
    public event Action<IntPtr, string, string>? CadWindowDetected;
    public event Action<string, int, int, bool>? ImeCompositionUpdated;
    public event Action<int>? OpenSettingsTabRequested;
    public event Action? ClipboardConvertRequested;
    public event Action? MacroToggleRequested;
    public event Action? SpecialAppsToggleRequested;
    public event Action? EngineResetCompleted;
    public event Action<string, bool, int, int, bool>? SpellOverlayUpdated;
    public event Action<string, string, CharacterEncodingType>? SentenceRestoreRequested;
    public event Action? SelectionConvertRequested;
    public event Action? RemoteShortcutRequested;

    private IntPtr _cachedPwdHwnd = IntPtr.Zero;
    private bool _cachedIsPassword;
    private long _lastPwdCheckTick;
    private volatile bool _isActiveWindowOffice;
    private volatile bool _isFullscreenGameActive;
    private volatile bool _appForceClipboard;
    private volatile bool _spellOverlayVisible;
    private long _lastKbdEventTick = Environment.TickCount64;
    private long _lastRehookTick = Environment.TickCount64;
    private long _lastFullscreenCheckTick;
    private long _lastBrowserTitleSyncTick;
    private readonly bool[] _physKeyDown = new bool[256];
    private readonly uint[] _physKeyTick = new uint[256];
    private readonly StringBuilder _englishBuffer = new(160);
    private readonly StringBuilder _recentTypedBuffer = new(140);
    private readonly StringBuilder _macroTokenRaw = new(64);
    private readonly StringBuilder _macroTokenScreen = new(64);
    private PhraseMatchResult? _activePhraseMatch;
    private int _spellProbeGen;

    public bool IsHookActive => _kbdHookId != IntPtr.Zero && _isRunning;
    public bool IsUsingRawMouseInput => _usingRawMouseInput;
    public bool IsEffectiveVietnamese => _effectiveVietnamese;
    public CharacterEncodingType EffectiveEncoding => _effectiveEncoding;
    public EngineMechanism EffectiveMechanism => _effectiveMechanism;
    public string ActiveProcessName => _activeProcessName;
    public IntPtr ActiveWindowHandle => _activeHwnd;
    public string ActiveWindowTitle => _activeWindowTitle;
    public bool IsActiveWindowCad => _isActiveWindowCad;
    public bool IsBrowserOmniboxLikely => _browserOmniboxLikely;
    public string CadStatusSummary => _cadStatusSummary;

    // v2.11.0: Non-blocking snapshots so WH_KEYBOARD_LL / app-switch never stalls when SettingsService.Save() holds StateSyncRoot
    private volatile AppRule[] _appRulesSnapshot = Array.Empty<AppRule>();
    private readonly ConcurrentDictionary<string, bool> _appStateMirror = new(StringComparer.OrdinalIgnoreCase);

    public KeyboardHookService(AppSettings settings)
    {
        _settings = settings;
        _effectiveVietnamese = settings.VietnameseEnabled;
        _effectiveEncoding = settings.Encoding;
        _effectiveMechanism = settings.Mechanism;
        RefreshSettingsMirrorNonBlocking();
        MacroEngine.InvalidateCache(settings);
    }

    private void RefreshSettingsMirrorNonBlocking()
    {
        if (!Monitor.TryEnter(SettingsService.StateSyncRoot)) return;
        try
        {
            _appRulesSnapshot = _settings.AppRules.Count == 0 ? Array.Empty<AppRule>() : _settings.AppRules.ToArray();
            _appStateMirror.Clear();
            foreach (var kv in _settings.RememberedAppStates)
            {
                _appStateMirror[kv.Key] = kv.Value;
            }
        }
        finally
        {
            Monitor.Exit(SettingsService.StateSyncRoot);
        }
    }

    public void Start()
    {
        lock (_lifecycleLock)
        {
            if (_isRunning) return;
            _isRunning = true;
            Volatile.Write(ref _lastKbdEventTick, Environment.TickCount64);
            Volatile.Write(ref _lastRehookTick, Environment.TickCount64);
            _hookReadyEvent = new ManualResetEventSlim(false);

            _hookThread = new Thread(HookThreadMain)
            {
                Name = "RinKey_NativeHookPump",
                IsBackground = true,
                Priority = ThreadPriority.Highest
            };
            _hookThread.SetApartmentState(ApartmentState.STA);
            _hookThread.Start();

            _hookReadyEvent.Wait(2000);
            // Dormant by default (0.00% idle CPU!) — wakes ONLY while an AutoCAD / MicroStation / Office window is active!
            _cadTimerActive = false;
            _cadFontPollTimer = new Timer(_ => PollActiveCadFontBackground(), null, Timeout.Infinite, Timeout.Infinite);
            SyncForegroundWindowFast(NativeMethods.GetForegroundWindow(), forceRefresh: true);
        }
    }

    public void RequestHookRefresh()
    {
        uint tid = _hookThreadId;
        if (_isRunning && tid != 0)
        {
            NativeMethods.PostThreadMessage(tid, WM_RINKEY_REHOOK, IntPtr.Zero, IntPtr.Zero);
        }
    }

    private void ReinstallKeyboardHookInPlace(IntPtr hMod)
    {
        if (!_isRunning || _kbdProc == null || _chordInProgress || _imeComposing)
            return;

        long now = Environment.TickCount64;
        if (now - Volatile.Read(ref _lastRehookTick) < 1500)
            return;

        Volatile.Write(ref _lastRehookTick, now);
        if (hMod == IntPtr.Zero) hMod = NativeMethods.GetModuleHandle(null);
        IntPtr newHook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _kbdProc, hMod, 0);
        if (newHook != IntPtr.Zero)
        {
            IntPtr oldHook = _kbdHookId;
            _kbdHookId = newHook;
            if (oldHook != IntPtr.Zero)
                NativeMethods.UnhookWindowsHookEx(oldHook);
        }
    }

    private void UpdateCadPollTimerState(bool shouldPoll)
    {
        var timer = _cadFontPollTimer;
        if (timer == null) return;
        if (shouldPoll && !_cadTimerActive)
        {
            _cadTimerActive = true;
            try { timer.Change(450, 450); } catch { }
        }
        else if (!shouldPoll && _cadTimerActive)
        {
            _cadTimerActive = false;
            try { timer.Change(Timeout.Infinite, Timeout.Infinite); } catch { }
        }
    }

    private void HookThreadMain()
    {
        _hookThreadId = NativeMethods.GetCurrentThreadId();
        IntPtr hMod = NativeMethods.GetModuleHandle(null);

        _kbdProc = KeyboardHookCallback;
        _mouseProc = MouseHookCallback;
        _winEventProc = ForegroundWindowChangedCallback;

        // v2.8.4: warm up (JIT + static init) every hot path BEFORE the low-level hook goes live.
        // Root cause of "the first fast keystrokes after launch are not converted": the very first
        // key paid the cold JIT/static-constructor cost inside the hook callback, exceeding
        // LowLevelHooksTimeout so Windows silently skipped the hook for those keys.
        WarmUpHotPaths();

        _kbdHookId = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _kbdProc, hMod, 0);
        _winEventHookId = NativeMethods.SetWinEventHook(
            NativeMethods.EVENT_SYSTEM_FOREGROUND,
            NativeMethods.EVENT_SYSTEM_FOREGROUND,
            IntPtr.Zero,
            _winEventProc,
            0, 0,
            NativeMethods.WINEVENT_OUTOFCONTEXT);
        _winEventMinimizeHookId = NativeMethods.SetWinEventHook(
            NativeMethods.EVENT_SYSTEM_MINIMIZEEND,
            NativeMethods.EVENT_SYSTEM_MINIMIZEEND,
            IntPtr.Zero,
            _winEventProc,
            0, 0,
            NativeMethods.WINEVENT_OUTOFCONTEXT);

        // Register Asynchronous Raw Input Sink (WM_INPUT) instead of blocking WH_MOUSE_LL!
        _usingRawMouseInput = TryRegisterRawMouseSink(hMod);
        if (!_usingRawMouseInput)
        {
            _mouseHookId = NativeMethods.SetWindowsHookEx(NativeMethods.WH_MOUSE_LL, _mouseProc, hMod, 0);
        }

        _hookReadyEvent?.Set();

        while (NativeMethods.GetMessage(out var msg, IntPtr.Zero, 0, 0) > 0)
        {
            if (msg.message == WM_RINKEY_REHOOK)
            {
                ReinstallKeyboardHookInPlace(hMod);
                continue;
            }
            if (msg.message == NativeMethods.WM_INPUT)
            {
                HandleRawMouseInput(msg.lParam);
                continue;
            }
            NativeMethods.TranslateMessage(ref msg);
            NativeMethods.DispatchMessage(ref msg);
        }

        if (_kbdHookId != IntPtr.Zero) { NativeMethods.UnhookWindowsHookEx(_kbdHookId); _kbdHookId = IntPtr.Zero; }
        if (_mouseHookId != IntPtr.Zero) { NativeMethods.UnhookWindowsHookEx(_mouseHookId); _mouseHookId = IntPtr.Zero; }
        if (_winEventHookId != IntPtr.Zero) { NativeMethods.UnhookWinEvent(_winEventHookId); _winEventHookId = IntPtr.Zero; }
        if (_winEventMinimizeHookId != IntPtr.Zero) { NativeMethods.UnhookWinEvent(_winEventMinimizeHookId); _winEventMinimizeHookId = IntPtr.Zero; }
        if (_rawInputSinkHwnd != IntPtr.Zero)
        {
            NativeMethods.DestroyWindow(_rawInputSinkHwnd);
            _rawInputSinkHwnd = IntPtr.Zero;
        }
        _usingRawMouseInput = false;
    }

    private void WarmUpHotPaths()
    {
        try
        {
            var scratch = new VietnameseEngine();
            foreach (var im in new[] { InputMethodType.Telex, InputMethodType.Vni })
            {
                var opt = new EngineOptions(im, CharacterEncodingType.Unicode,
                    _settings.ModernTonePlacement, _settings.FreeTonePlacement, _settings.SpellCheck,
                    false, _settings.CustomKeys, _settings.EnableBracketShortcut);
                string sample = im == InputMethodType.Telex ? "Vieetj QDD dduowngf" : "Vie65t QD9 du7o7ng2";
                foreach (char ch in sample)
                {
                    if (ch == ' ') { scratch.IsCurrentWordValidVietnamese(); scratch.ResetWord(); continue; }
                    scratch.ProcessChar(ch, in opt);
                }
                scratch.ProcessBackspace();
                scratch.RestoreCurrentWordToRaw(CharacterEncodingType.Unicode);
                scratch.ResetWord(resetAutoCap: true);
                VietnameseEngine.IsModifierSymbolForOptions('s', in opt);
            }
            _ = EncodingConverter.FromUnicode("Việt Nam", _effectiveEncoding);
            _ = EncodingConverter.FromUnicode("Việt Nam", CharacterEncodingType.VniWindows);
            _ = EncodingConverter.ToUnicode("Vieät", CharacterEncodingType.VniWindows);
            _ = PhraseDictionaryEngine.TryFindAtEnd("xin chao ", out _);
            _ = MacroEngine.TryMatch("rinkeywarmup", _settings, out _);
            _ = CompatibilityEngine.ResolveStrategy("chrome", string.Empty, "Chrome_WidgetWin_1", _settings);
            _ = CompatibilityEngine.ResolveStrategy("notepad", string.Empty, "Notepad", _settings);
            _ = CompatibilityEngine.IsBrowserWindow("msedge", "Chrome_WidgetWin_1");
            _ = CompatibilityEngine.ShouldSkipCrossProcessUiaCaretProbe("Zalo.exe", "Chrome_WidgetWin_1");
            _ = CompatibilityEngine.IsLikelyBrowserNewTabTitle("New Tab");
            _ = CaretWordReader.ExtractTrailingWord("xin chao");

            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.Static |
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public |
                System.Reflection.BindingFlags.DeclaredOnly;
            foreach (var m in typeof(KeyboardHookService).GetMethods(flags))
            {
                if (m.IsAbstract || m.ContainsGenericParameters) continue;
                try { System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(m.MethodHandle); } catch { }
            }
            foreach (var m in typeof(NativeMethods).GetMethods(System.Reflection.BindingFlags.Static |
                         System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic |
                         System.Reflection.BindingFlags.DeclaredOnly))
            {
                if (m.ContainsGenericParameters) continue;
                if ((m.Attributes & System.Reflection.MethodAttributes.PinvokeImpl) != 0)
                {
                    // Binds the native entry point + builds the marshalling stub without calling it (per method,
                    // so one missing export on an older OS never stops the rest from being prelinked).
                    try { System.Runtime.InteropServices.Marshal.Prelink(m); } catch { }
                    continue;
                }
                try { System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(m.MethodHandle); } catch { }
            }
        }
        catch
        {
            // Warm-up is best effort only — never block hook installation.
        }
    }

    private bool TryRegisterRawMouseSink(IntPtr hMod)
    {
        try
        {
            _rawInputSinkHwnd = NativeMethods.CreateWindowEx(
                0, "STATIC", "RinKeyMouseSink", 0, 0, 0, 0, 0,
                NativeMethods.HWND_MESSAGE, IntPtr.Zero, hMod, IntPtr.Zero);

            if (_rawInputSinkHwnd == IntPtr.Zero) return false;

            var rid = new[]
            {
                new NativeMethods.RAWINPUTDEVICE
                {
                    usUsagePage = 0x01,
                    usUsage = 0x02,
                    dwFlags = NativeMethods.RIDEV_INPUTSINK,
                    hwndTarget = _rawInputSinkHwnd
                }
            };

            if (NativeMethods.RegisterRawInputDevices(rid, 1, (uint)Marshal.SizeOf<NativeMethods.RAWINPUTDEVICE>()))
            {
                return true;
            }

            NativeMethods.DestroyWindow(_rawInputSinkHwnd);
            _rawInputSinkHwnd = IntPtr.Zero;
            return false;
        }
        catch
        {
            return false;
        }
    }

    private const ushort AllMouseDownFlags =
        NativeMethods.RI_MOUSE_LEFT_BUTTON_DOWN |
        NativeMethods.RI_MOUSE_RIGHT_BUTTON_DOWN |
        NativeMethods.RI_MOUSE_MIDDLE_BUTTON_DOWN |
        NativeMethods.RI_MOUSE_BUTTON_4_DOWN |
        NativeMethods.RI_MOUSE_BUTTON_5_DOWN;

    private IntPtr ResolveActivatableClickedWindow()
    {
        if (NativeMethods.GetCursorPos(out var pt))
        {
            IntPtr hit = NativeMethods.WindowFromPoint(pt);
            if (hit != IntPtr.Zero)
            {
                IntPtr root = NativeMethods.GetAncestor(hit, NativeMethods.GA_ROOTOWNER);
                if (root == IntPtr.Zero) root = NativeMethods.GetAncestor(hit, NativeMethods.GA_ROOT);
                if (root == IntPtr.Zero) root = hit;

                // v2.11.0: Same-window click fast-path (skips Win32 class/style/process queries on 98%+ of clicks)
                IntPtr curActive = _activeHwnd;
                if (root == curActive && curActive != IntPtr.Zero &&
                    !IsShellTrayOrSelfWindow(_activeProcessName, _activeWindowClass))
                {
                    return root;
                }

                int exStyle = NativeMethods.GetWindowLong(root, NativeMethods.GWL_EXSTYLE);
                int style = NativeMethods.GetWindowLong(root, NativeMethods.GWL_STYLE);
                if ((exStyle & NativeMethods.WS_EX_NOACTIVATE) == 0 && (style & NativeMethods.WS_DISABLED) == 0)
                {
                    string cls = NativeMethods.GetWindowClass(root);
                    if (!string.Equals(cls, "tooltips_class32", StringComparison.OrdinalIgnoreCase) &&
                        !string.Equals(cls, "#32768", StringComparison.OrdinalIgnoreCase) &&
                        !IsShellTrayOrSelfWindow(NativeMethods.GetProcessNameFromWindow(root), cls))
                    {
                        return root;
                    }
                }
            }
        }
        return NativeMethods.GetForegroundWindow();
    }

    private void HandleRawMouseInput(IntPtr hRawInput)
    {
        if (!NativeMethods.TryReadRawMouseButtonFlags(hRawInput, out ushort btnFlags) || btnFlags == 0)
            return;

        if ((btnFlags & AllMouseDownFlags) != 0)
        {
            lock (_engineLock)
            {
                if (_imeComposing) CommitImeCompositionIfNeeded();
                if (_engine.HasActiveWord) _engine.ResetWord(resetAutoCap: true);
                ClearHistoryAndPendingProbe();
            }
            if ((btnFlags & NativeMethods.RI_MOUSE_LEFT_BUTTON_DOWN) != 0)
            {
                // Preemptively sync activatable window under cursor on left click-down (before activation finishes!)
                IntPtr targetWin = ResolveActivatableClickedWindow();
                if (targetWin != IntPtr.Zero && targetWin != _activeHwnd)
                {
                    SyncForegroundWindowFast(targetWin);
                }
                HandleActiveWindowClickContext(targetWin != IntPtr.Zero ? targetWin : _activeHwnd);
            }
            else
            {
                IntPtr curFg = NativeMethods.GetForegroundWindow();
                if (curFg != IntPtr.Zero && curFg != _activeHwnd)
                {
                    SyncForegroundWindowFast(curFg);
                }
                if ((btnFlags & (NativeMethods.RI_MOUSE_MIDDLE_BUTTON_DOWN |
                                 NativeMethods.RI_MOUSE_BUTTON_4_DOWN |
                                 NativeMethods.RI_MOUSE_BUTTON_5_DOWN)) != 0 && _isBrowserWindow)
                {
                    _lastBrowserTitleSyncTick = 0;
                    ScheduleSameWindowTitleRefresh(_activeHwnd, 45, updateOmniboxFromTitle: true);
                }
            }
        }
        else if ((btnFlags & NativeMethods.RI_MOUSE_LEFT_BUTTON_UP) != 0)
        {
            IntPtr curFg = NativeMethods.GetForegroundWindow();
            if (curFg != IntPtr.Zero && curFg != _activeHwnd)
            {
                SyncForegroundWindowFast(curFg);
                if (_isBrowserWindow)
                {
                    HandleActiveWindowClickContext(curFg);
                }
            }
            if (_settings.RetroactiveAccenting && _effectiveVietnamese)
            {
                ScheduleCaretWordProbe(delayMs: 55);
            }
        }
    }

    public void Stop()
    {
        lock (_lifecycleLock)
        {
            if (!_isRunning) return;
            _isRunning = false;

            lock (_engineLock)
            {
                CommitImeCompositionIfNeeded();
            }
            _cadTimerActive = false;
            _cadFontPollTimer?.Dispose();
            _cadFontPollTimer = null;

            uint tid = _hookThreadId;
            if (tid != 0)
            {
                NativeMethods.PostThreadMessage(tid, NativeMethods.WM_QUIT, IntPtr.Zero, IntPtr.Zero);
            }

            try { _hookThread?.Join(800); } catch { }
            _hookThread = null;
            _hookThreadId = 0;
            _hookReadyEvent?.Dispose();
            _hookReadyEvent = null;
        }
    }

    public static bool IsShellTrayOrSelfWindow(string? proc, string? windowClass)
    {
        if (string.IsNullOrEmpty(proc)) return false;
        if (proc.Equals("RinKey.exe", StringComparison.OrdinalIgnoreCase))
            return true;

        if (!string.IsNullOrEmpty(windowClass) &&
            (windowClass.Equals("Shell_TrayWnd", StringComparison.OrdinalIgnoreCase) ||
             windowClass.Equals("Shell_SecondaryTrayWnd", StringComparison.OrdinalIgnoreCase) ||
             windowClass.Equals("NotifyIconOverflowWindow", StringComparison.OrdinalIgnoreCase) ||
             windowClass.Contains("OverflowXamlIsland", StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        return false;
    }

    public void ResetEngineAndHook()
    {
        Task.Run(() =>
        {
            lock (_lifecycleLock)
            {
                lock (_engineLock)
                {
                    _imeComposing = false;
                    HideImeOverlay();
                    _engine.ResetWord(resetAutoCap: true);
                    ClearHistoryAndPendingProbe();
                    ResetChordState();
                }
                Stop();
                Start();
            }
            EngineResetCompleted?.Invoke();
        });
    }

    public void SetVietnameseEnabled(bool enabled, bool playSound = true, bool rememberForApp = true)
    {
        lock (_engineLock)
        {
            CommitImeCompositionIfNeeded();
            _engine.ResetWord();
            ClearHistoryAndPendingProbe();
        }

        bool changed = _effectiveVietnamese != enabled || _settings.VietnameseEnabled != enabled;
        _settings.VietnameseEnabled = enabled;
        _effectiveVietnamese = enabled;

        // When toggled via Tray Icon click (Shell_TrayWnd), TrayPopupWindow, or MainWindow (RinKey.exe),
        // save per-app state under the user's active external application so switching back NEVER reverts V/E!
        string curProc = _activeProcessName;
        string curCls = _activeWindowClass;
        string proc = IsShellTrayOrSelfWindow(curProc, curCls) ? _lastUserAppProcessName : curProc;

        bool rememberNow = rememberForApp && _settings.AutoRememberPerAppState && !string.IsNullOrEmpty(proc);
        bool savedToDictInline = false;
        if (rememberNow)
        {
            _appStateMirror[proc] = enabled;
            if (Monitor.TryEnter(SettingsService.StateSyncRoot))
            {
                try
                {
                    _settings.RememberedAppStates[proc] = enabled;
                    savedToDictInline = true;
                }
                finally
                {
                    Monitor.Exit(SettingsService.StateSyncRoot);
                }
            }
        }

        // Offload lock acquisition (when contended), disk save, sound playback, and UI event dispatch off the hook thread!
        ThreadPool.UnsafeQueueUserWorkItem(_ =>
        {
            if (rememberNow)
            {
                if (!savedToDictInline)
                {
                    lock (SettingsService.StateSyncRoot)
                    {
                        _settings.RememberedAppStates[proc] = _appStateMirror.TryGetValue(proc, out bool latest) ? latest : enabled;
                    }
                }
                SettingsService.SaveDebounced(_settings);
            }
            else if (changed)
            {
                SettingsService.SaveDebounced(_settings);
            }

            if (changed)
            {
                if (playSound && _settings.PlaySwitchSound)
                    SystemService.PlaySwitchTone(enabled);
                VietnameseStateChanged?.Invoke(enabled);
            }
        }, null);
    }

    public void ToggleMechanism()
    {
        lock (_engineLock)
        {
            CommitImeCompositionIfNeeded();
            _engine.ResetWord();
            ClearHistoryAndPendingProbe();
        }
        var next = _settings.Mechanism == EngineMechanism.Hook ? EngineMechanism.Ime : EngineMechanism.Hook;
        _settings.Mechanism = next;
        _effectiveMechanism = next;

        ThreadPool.UnsafeQueueUserWorkItem(_ =>
        {
            SettingsService.SaveDebounced(_settings);
            MechanismChanged?.Invoke(next);
        }, null);
    }

    public void SyncFromSettings()
    {
        _effectiveEncoding = _settings.Encoding;
        _effectiveMechanism = _settings.Mechanism;
        RefreshSettingsMirrorNonBlocking();
        MacroEngine.InvalidateCache(_settings);
        IntPtr fg = NativeMethods.GetForegroundWindow();
        if (fg != IntPtr.Zero)
        {
            SyncForegroundWindowFast(fg, forceRefresh: true);
        }
        else if (!_isCurrentAppExcluded && !_isCurrentAppForcedRule && !_settings.AutoRememberPerAppState)
        {
            _effectiveVietnamese = _settings.VietnameseEnabled;
        }
    }

    public void RefreshActiveCadEncoding()
    {
        if (!_isActiveWindowCad || !_settings.Cad.Enabled || _activeHwnd == IntPtr.Zero) return;
        ThreadPool.UnsafeQueueUserWorkItem(_ => PollActiveCadFontBackground(suppressWindowDetected: true), null);
    }

    private int _cadPollBusy;

    private void InvalidatePasswordCache()
    {
        _lastPwdCheckTick = 0;
        _cachedPwdHwnd = IntPtr.Zero;
        _cachedIsPassword = false;
    }

    private void HideSpellOverlayOffThreadIfVisible()
    {
        if (!_spellOverlayVisible) return;
        _spellOverlayVisible = false;
        ThreadPool.UnsafeQueueUserWorkItem(_ => SpellOverlayUpdated?.Invoke(string.Empty, false, 0, 0, false), null);
    }

    private void ClearHistoryAndPendingProbe()
    {
        _wordHistory.Clear();
        _englishBuffer.Clear();
        _recentTypedBuffer.Clear();
        _macroTokenRaw.Clear();
        _macroTokenScreen.Clear();
        _activePhraseMatch = null;
        InvalidatePasswordCache();
        HideSpellOverlayOffThreadIfVisible();
        Interlocked.Increment(ref _caretProbeGen);
        Interlocked.Exchange(ref _pendingProbe, null);
    }

    private void ScheduleCaretWordProbe(int delayMs)
    {
        if (!_settings.RetroactiveAccenting || !_effectiveVietnamese) return;
        if (_effectiveMechanism == EngineMechanism.Ime) return;
        if (_cachedStrategy == InjectionStrategy.GameModeSafe) return;

        long gen = Interlocked.Increment(ref _caretProbeGen);
        Interlocked.Exchange(ref _pendingProbe, null);

        // v2.8.5: NEVER run cross-process UIA caret probing on Zalo, Messenger, Browsers, UWP, or Electron/WebView2 apps!
        // Prevents DOM UIA TextPatternRange from walking out of an empty chat composer into the contact header above it
        // (contact name jumping into chat box) AND eliminates 100-500ms Chromium renderer stalls on tab/chat switch.
        if (CompatibilityEngine.ShouldSkipCrossProcessUiaCaretProbe(_activeProcessName, _activeWindowClass))
            return;

        IntPtr targetHwnd = _activeHwnd != IntPtr.Zero ? _activeHwnd : NativeMethods.GetForegroundWindow();
        if (targetHwnd == IntPtr.Zero) return;
        CharacterEncodingType activeEnc = _effectiveEncoding;

        Task.Run(async () =>
        {
            if (delayMs > 0) await Task.Delay(delayMs);
            if (Interlocked.Read(ref _caretProbeGen) != gen) return;
            if (NativeMethods.GetForegroundWindow() != targetHwnd) return;

            IntPtr focusBefore = NativeMethods.GetFocusedChildOrRootHwnd(targetHwnd);
            string? rawWord = CaretWordReader.ReadWordImmediatelyBeforeCaret(targetHwnd, allowUia: true);
            if (string.IsNullOrEmpty(rawWord)) return;
            if (Interlocked.Read(ref _caretProbeGen) != gen) return;
            if (NativeMethods.GetForegroundWindow() != targetHwnd) return;
            if (NativeMethods.GetFocusedChildOrRootHwnd(targetHwnd) != focusBefore) return;

            string uniWord = activeEnc == CharacterEncodingType.Unicode
                ? rawWord
                : EncodingConverter.ToUnicode(rawWord, activeEnc);

            if (string.IsNullOrEmpty(uniWord)) return;
            if (Interlocked.Read(ref _caretProbeGen) != gen) return;

            Interlocked.Exchange(ref _pendingProbe, new PendingCaretProbe(gen, uniWord, targetHwnd, focusBefore));
        });
    }

    private bool TryConsumePendingRehydratedWord()
    {
        if (!_settings.RetroactiveAccenting || _effectiveMechanism == EngineMechanism.Ime || _engine.HasActiveWord)
            return false;

        var pending = Interlocked.Exchange(ref _pendingProbe, null);
        if (pending == null || string.IsNullOrEmpty(pending.Word))
            return false;

        if (pending.Gen != Interlocked.Read(ref _caretProbeGen))
            return false;

        if (_activeHwnd != IntPtr.Zero && pending.RootHwnd != IntPtr.Zero && _activeHwnd != pending.RootHwnd)
            return false;
        if (_activeHwnd != IntPtr.Zero && pending.FocusHwnd != IntPtr.Zero &&
            NativeMethods.GetFocusedChildOrRootHwnd(_activeHwnd) != pending.FocusHwnd)
            return false;

        _engine.LoadExistingWord(pending.Word);
        return true;
    }

    private void SetBrowserOmniboxLikely(bool likely, IntPtr hwnd)
    {
        _browserOmniboxLikely = likely;
        if (likely && hwnd != IntPtr.Zero)
            _omniboxActiveBrowserHwnd = hwnd;
        else if (!likely && (_omniboxActiveBrowserHwnd == hwnd || hwnd == IntPtr.Zero))
            _omniboxActiveBrowserHwnd = IntPtr.Zero;
    }

    public void SetBrowserOmniboxStateForTest(bool likely) => _browserOmniboxLikely = likely;

    private void HandleActiveWindowClickContext(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;
        if (_isBrowserWindow)
        {
            if (NativeMethods.GetCursorPos(out var pt) && NativeMethods.TryGetWindowRect(hwnd, out var rc))
            {
                if (pt.X < rc.Left || pt.X > rc.Right || pt.Y < rc.Top || pt.Y > rc.Bottom)
                    return;
                int dpi = NativeMethods.GetWindowDpiSafe(hwnd);
                int topFrame = NativeMethods.IsZoomed(hwnd) ? (8 * dpi / 96) : 0;
                int relY = pt.Y - (rc.Top + topFrame);
                int tabStripBottom = 36 * dpi / 96;
                int omniboxBottom = 78 * dpi / 96;
                int bookmarksBottom = 114 * dpi / 96;

                if (relY >= tabStripBottom && relY <= omniboxBottom)
                {
                    SetBrowserOmniboxLikely(true, hwnd);
                }
                else if (relY > omniboxBottom && relY <= bookmarksBottom)
                {
                    // Bookmarks bar band: navigates to a web page (NOT typing in Omnibox)
                    SetBrowserOmniboxLikely(false, hwnd);
                    _lastBrowserTitleSyncTick = 0;
                    ScheduleSameWindowTitleRefresh(hwnd, 120, updateOmniboxFromTitle: false);
                }
                else if (relY > bookmarksBottom)
                {
                    SetBrowserOmniboxLikely(false, hwnd);
                    RefreshSameWindowTitleAndStrategyFast(hwnd, updateOmniboxFromTitle: false);
                }
                else if (relY >= 0)
                {
                    // User clicked a browser Tab in the top tab strip — refresh title & strategy immediately!
                    _lastBrowserTitleSyncTick = 0;
                    ScheduleSameWindowTitleRefresh(hwnd, 35, updateOmniboxFromTitle: true);
                }
            }
        }
        else if (_hasTitleFilteredAppRules || _isActiveWindowCad)
        {
            ScheduleSameWindowTitleRefresh(hwnd, 45, updateOmniboxFromTitle: false);
        }
    }

    private void ScheduleSameWindowTitleRefresh(IntPtr hwnd, int delayMs, bool updateOmniboxFromTitle)
    {
        if (hwnd == IntPtr.Zero) return;
        long gen = Interlocked.Increment(ref _titleRefreshGen);
        Task.Run(async () =>
        {
            if (delayMs > 0) await Task.Delay(delayMs);
            if (Interlocked.Read(ref _titleRefreshGen) != gen) return;
            if (_activeHwnd != hwnd) return;
            RefreshSameWindowTitleAndStrategyFast(hwnd, updateOmniboxFromTitle);
        });
    }

    private void RefreshSameWindowTitleAndStrategyFast(IntPtr hwnd, bool updateOmniboxFromTitle)
    {
        if (hwnd == IntPtr.Zero || hwnd != _activeHwnd) return;
        try
        {
            string newTitle = NativeMethods.GetWindowTitle(hwnd);
            if (updateOmniboxFromTitle && _isBrowserWindow)
            {
                SetBrowserOmniboxLikely(CompatibilityEngine.IsLikelyBrowserNewTabTitle(newTitle), hwnd);
            }

            if (string.Equals(newTitle, _activeWindowTitle, StringComparison.Ordinal))
                return;

            if (_hasTitleFilteredAppRules)
            {
                SyncForegroundWindowFast(hwnd, forceRefresh: true);
                return;
            }

            _activeWindowTitle = newTitle;
            if (_isBrowserWindow && !_cadPreferClipboard && !_appForceClipboard && !_settings.Cad.AlwaysUseClipboardAllApps)
            {
                var nextStrategy = CompatibilityEngine.ResolveStrategy(_activeProcessName, newTitle, _activeWindowClass, _settings);
                _cachedStrategy = nextStrategy;
                _cachedAllowAutocompleteClear =
                    nextStrategy is InjectionStrategy.BrowserAddressBarSafe or InjectionStrategy.SpreadsheetCellSafe;
            }

            if (_isActiveWindowCad && _settings.Cad.Enabled &&
                (hwnd != _lastCadNotifiedHwnd || !string.Equals(newTitle, _lastCadNotifiedTitle, StringComparison.Ordinal)))
            {
                _lastCadNotifiedHwnd = hwnd;
                _lastCadNotifiedTitle = newTitle;
                string proc = _activeProcessName;
                ThreadPool.UnsafeQueueUserWorkItem(_ => CadWindowDetected?.Invoke(hwnd, proc, newTitle), null);
            }
        }
        catch { }
    }

    private string _lastCadNotifiedTitle = string.Empty;
    private IntPtr _lastCadNotifiedHwnd = IntPtr.Zero;

    private void PollActiveCadFontBackground(bool suppressWindowDetected = false)
    {
        bool checkCad = _isActiveWindowCad && _settings.Cad.Enabled;
        bool checkOffice = _isActiveWindowOffice && _settings.AutoDetectOfficeFont;
        if ((!checkCad && !checkOffice) || _activeHwnd == IntPtr.Zero)
        {
            UpdateCadPollTimerState(false);
            return;
        }

        if (Interlocked.CompareExchange(ref _cadPollBusy, 1, 0) != 0) return;

        try
        {
            IntPtr curHwnd = _activeHwnd;
            string curProc = _activeProcessName;
            if (!suppressWindowDetected && checkCad && curHwnd != IntPtr.Zero)
            {
                string liveTitle = NativeMethods.GetWindowTitle(curHwnd);
                if (!string.IsNullOrEmpty(liveTitle) &&
                    (!string.Equals(liveTitle, _lastCadNotifiedTitle, StringComparison.Ordinal) || curHwnd != _lastCadNotifiedHwnd))
                {
                    _lastCadNotifiedTitle = liveTitle;
                    _lastCadNotifiedHwnd = curHwnd;
                    _activeWindowTitle = liveTitle;
                    CadWindowDetected?.Invoke(curHwnd, curProc, liveTitle);
                }
            }

            var det = checkCad
                ? CadFontEngine.DetectForWindow(curHwnd, curProc, _settings.Cad)
                : CadFontEngine.DetectOfficeFont(curProc, _settings.Cad, _settings.Encoding);
            if (!det.IsCadProcess) return;

            // v2.10.1: slow CAD/Office detection result is applied ONLY if the same window is still active
            // (prevents stale TCVN3/clipboard state leaking into Word after a fast CAD -> Word switch).
            if (ApplyCadDetectionIfStillActive(curHwnd, curProc, det))
            {
                CadStatusChanged?.Invoke(_cadStatusSummary, _isActiveWindowCad);
                ActiveAppChanged?.Invoke(curProc, _effectiveVietnamese, _effectiveEncoding, _effectiveMechanism);
            }
        }
        catch { }
        finally
        {
            Interlocked.Exchange(ref _cadPollBusy, 0);
        }
    }

    /// <summary>
    /// v2.10.1: Atomically applies a (slow, off-thread) CAD/Office detection result ONLY while the window it was
    /// computed for is still the active one. Returns true when state actually changed (caller raises events).
    /// </summary>
    private bool ApplyCadDetectionIfStillActive(IntPtr hwnd, string proc, CadDetectionResult det)
    {
        lock (_windowSyncLock)
        {
            if (hwnd != _activeHwnd || !string.Equals(proc, _activeProcessName, StringComparison.OrdinalIgnoreCase))
                return false;

            bool changed = det.ResolvedEncoding != _effectiveEncoding ||
                           det.PreferClipboardPaste != _cadPreferClipboard ||
                           det.StatusSummary != _cadStatusSummary;
            if (!changed) return false;

            _effectiveEncoding = det.ResolvedEncoding;
            _cadPreferClipboard = det.PreferClipboardPaste;
            _cadStatusSummary = det.StatusSummary;
            _cachedStrategy = (_cadPreferClipboard || _appForceClipboard || _settings.Cad.AlwaysUseClipboardAllApps)
                ? InjectionStrategy.ClipboardAtomic
                : CompatibilityEngine.ResolveStrategy(proc, _activeWindowTitle, _activeWindowClass, _settings);
            return true;
        }
    }

    /// <summary>Deterministic test entry point for the stale CAD-detection guard (v2.10.1).</summary>
    public bool ApplyCadDetectionForTest(IntPtr hwnd, string proc, CadDetectionResult det)
        => ApplyCadDetectionIfStillActive(hwnd, proc, det);

    /// <summary>v2.10.1 test hook: simulate focus of a specific (fake) window handle.</summary>
    public void SimulateWindowFocusForTest(IntPtr hwnd, string proc, string title, string cls)
    {
        lock (_windowSyncLock)
        {
            _activeHwnd = hwnd;
            ApplyWindowProfileFast(hwnd, proc, title, cls, runBackgroundProbes: false);
        }
    }

    /// <summary>v2.10.1 test hook: background-probe generation counter.</summary>
    public long WindowRefreshGenerationForTest => Interlocked.Read(ref _windowRefreshGen);

    private void ForegroundWindowChangedCallback(IntPtr hWinEventHook, uint eventType, IntPtr hwnd,
        int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
    {
        IntPtr target = hwnd != IntPtr.Zero ? hwnd : NativeMethods.GetForegroundWindow();
        if (target == IntPtr.Zero) return;

        // v2.8.5: If KeyboardHookCallback or HandleRawMouseInput ALREADY switched synchronously to `target`
        // milliseconds before this async WINEVENT_OUTOFCONTEXT arrived, NEVER reset `_engine` or wipe the
        // user's first fast keystroke!
        if (target == _activeHwnd)
        {
            RefreshSameWindowTitleAndStrategyFast(target, updateOmniboxFromTitle: false);
            return;
        }

        lock (_engineLock)
        {
            if (_imeComposing) CommitImeCompositionIfNeeded();
            if (_engine.HasActiveWord) _engine.ResetWord(resetAutoCap: true);
            ClearHistoryAndPendingProbe();
        }
        SyncForegroundWindowFast(target, forceRefresh: true);
    }

    /// <summary>
    /// Deterministic test entry point for verifying multi-application Vie/Eng state synchronization &amp; Chrome strategy resolution.
    /// </summary>
    public void SimulateWindowFocusForTest(string proc, string title, string cls)
    {
        lock (_windowSyncLock)
        {
            ApplyWindowProfileFast(IntPtr.Zero, proc, title, cls, runBackgroundProbes: false);
        }
    }

    /// <summary>
    /// O(1) synchronous foreground window sync (&lt;0.01ms): resolves process, window class, keyboard layout,
    /// Chrome/Browser autocomplete strategy, and Vie/Eng state BEFORE the very first keystroke is processed!
    /// Heavy CAD/Office child-window &amp; COM font queries run strictly off-thread so WH_KEYBOARD_LL never blocks.
    /// </summary>
    private void SyncForegroundWindowFast(IntPtr hwnd, bool forceRefresh = false)
    {
        if (hwnd == IntPtr.Zero) return;

        try
        {
            lock (_windowSyncLock)
            {
                if (hwnd == _activeHwnd && !forceRefresh &&
                    !string.IsNullOrEmpty(_activeProcessName) &&
                    !_activeProcessName.Equals("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase))
                {
                    if (!_isCurrentAppExcluded && !_isCurrentAppForcedRule && !_settings.AutoRememberPerAppState)
                    {
                        _effectiveVietnamese = _settings.VietnameseEnabled;
                    }
                    return;
                }

                if (hwnd != _activeHwnd) _activeHwndSinceTick = Environment.TickCount64;
                _activeHwnd = hwnd;

                uint tid = NativeMethods.GetWindowThreadProcessId(hwnd, out _);
                _cachedHkl = NativeMethods.GetKeyboardLayout(tid);
                int langId = (int)((long)_cachedHkl & 0xFFFF);
                // Treat langId == 0 (uninitialized / cross-process HKL on Chrome startup) as standard Latin QWERTY!
                _cachedIsStandardLatinLayout = langId == 0 || (langId & 0x03FF) == 0x09 || langId == 0x042A;

                string proc = NativeMethods.GetProcessNameFromWindow(hwnd);
                string title = NativeMethods.GetWindowTitle(hwnd);
                string cls = NativeMethods.GetWindowClass(hwnd);

                // If hwnd is an inner child widget (e.g. Chrome_RenderWidgetHostHWND), inspect root window class as well!
                if (!cls.Contains("Chrome_WidgetWin", StringComparison.OrdinalIgnoreCase))
                {
                    IntPtr root = NativeMethods.GetAncestor(hwnd, NativeMethods.GA_ROOT);
                    if (root != IntPtr.Zero && root != hwnd)
                    {
                        string rootCls = NativeMethods.GetWindowClass(root);
                        if (!string.IsNullOrEmpty(rootCls)) cls = rootCls;
                        if (string.IsNullOrEmpty(title)) title = NativeMethods.GetWindowTitle(root);
                    }
                }

                ApplyWindowProfileFast(hwnd, proc, title, cls, runBackgroundProbes: true);
            }
        }
        catch { }
    }

    private void ApplyWindowProfileFast(IntPtr hwnd, string proc, string title, string cls, bool runBackgroundProbes)
    {
        // Critical fix: NEVER leave _effectiveVietnamese stuck at a previous excluded/game state when proc is empty!
        if (string.IsNullOrEmpty(proc))
        {
            _activeProcessName = string.Empty;
            _activeWindowTitle = title;
            _activeWindowClass = cls;
            _isCurrentAppExcluded = false;
            _isCurrentAppForcedRule = false;
            _isFullscreenGameActive = false;
            _isActiveWindowCad = false;
            _isActiveWindowOffice = false;
            _appForceClipboard = false;
            _cadPreferClipboard = false;
            _hasTitleFilteredAppRules = false;
            _isBrowserWindow = CompatibilityEngine.IsBrowserWindow(string.Empty, cls);
            _browserOmniboxLikely = _isBrowserWindow &&
                ((hwnd != IntPtr.Zero && hwnd == _omniboxActiveBrowserHwnd) || CompatibilityEngine.IsLikelyBrowserNewTabTitle(title));
            _effectiveEncoding = _settings.Encoding;
            _effectiveMechanism = _settings.Mechanism;

            var fallbackStrategy = _settings.Cad.AlwaysUseClipboardAllApps
                ? InjectionStrategy.ClipboardAtomic
                : CompatibilityEngine.ResolveStrategy(string.Empty, title, cls, _settings);
            _cachedStrategy = fallbackStrategy;
            _cachedAllowAutocompleteClear =
                (fallbackStrategy is InjectionStrategy.BrowserAddressBarSafe or InjectionStrategy.SpreadsheetCellSafe) &&
                (cls.Contains("Chrome_WidgetWin", StringComparison.OrdinalIgnoreCase) ||
                 cls.Contains("MozillaWindowClass", StringComparison.OrdinalIgnoreCase) ||
                 cls.StartsWith("XLMAIN", StringComparison.OrdinalIgnoreCase) ||
                 cls.StartsWith("EXCEL", StringComparison.OrdinalIgnoreCase));

            bool globalV = _settings.VietnameseEnabled;
            if (_effectiveVietnamese != globalV)
            {
                _effectiveVietnamese = globalV;
                if (runBackgroundProbes)
                    ThreadPool.UnsafeQueueUserWorkItem(_ => VietnameseStateChanged?.Invoke(globalV), null);
            }
            UpdateCadPollTimerState(false);
            // v2.10.1: invalidate in-flight CAD/Office background probes of the previous window
            Interlocked.Increment(ref _windowRefreshGen);
            return;
        }

        _activeProcessName = proc;
        _activeWindowTitle = title;
        _activeWindowClass = cls;
        _isCurrentAppExcluded = false;
        _isCurrentAppForcedRule = false;
        _appForceClipboard = false;
        _isBrowserWindow = CompatibilityEngine.IsBrowserWindow(proc, cls);
        _browserOmniboxLikely = _isBrowserWindow &&
            ((hwnd != IntPtr.Zero && hwnd == _omniboxActiveBrowserHwnd) || CompatibilityEngine.IsLikelyBrowserNewTabTitle(title));

        Array.Clear(_physKeyDown, 0, _physKeyDown.Length);
        lock (_engineLock)
        {
            _macroTokenRaw.Clear();
            _macroTokenScreen.Clear();
        }

        bool isTrayOrSelf = IsShellTrayOrSelfWindow(proc, cls);
        if (!isTrayOrSelf)
        {
            _lastUserAppProcessName = proc;
        }

        var newEncoding = _settings.Encoding;
        var newMechanism = _settings.Mechanism;
        bool desiredV = isTrayOrSelf ? _effectiveVietnamese : _settings.VietnameseEnabled;

        if (_settings.UseImeForMetroApps && CompatibilityEngine.IsMetroApp(proc, cls))
            newMechanism = EngineMechanism.Ime;
        if (_settings.UseImeForBrowsers && CompatibilityEngine.IsBrowser(proc))
            newMechanism = EngineMechanism.Ime;

        bool likelyCad = !isTrayOrSelf && _settings.Cad.Enabled && CadFontEngine.IsCadProcess(proc, _settings.Cad);
        if (!likelyCad)
        {
            _isActiveWindowCad = false;
            _cadPreferClipboard = false;
        }

        bool hasTitleRuleForProc = false;
        if (!isTrayOrSelf && _settings.SpecialAppRulesEnabled)
        {
            AppRule[] rulesSnapshot;
            if (Monitor.TryEnter(SettingsService.StateSyncRoot))
            {
                try
                {
                    rulesSnapshot = _settings.AppRules.Count == 0 ? Array.Empty<AppRule>() : _settings.AppRules.ToArray();
                    _appRulesSnapshot = rulesSnapshot;
                }
                finally
                {
                    Monitor.Exit(SettingsService.StateSyncRoot);
                }
            }
            else
            {
                rulesSnapshot = _appRulesSnapshot;
            }
            for (int i = 0; i < rulesSnapshot.Length; i++)
            {
                var rule = rulesSnapshot[i];
                if (!rule.Enabled) continue;
                if (!rule.ProcessName.Equals(proc, StringComparison.OrdinalIgnoreCase)) continue;
                if (!string.IsNullOrWhiteSpace(rule.WindowTitleFilter))
                {
                    hasTitleRuleForProc = true;
                    if (!title.Contains(rule.WindowTitleFilter, StringComparison.OrdinalIgnoreCase)) continue;
                }

                switch (rule.Action)
                {
                    case AppRuleAction.ExcludeVietnamese:
                        _isCurrentAppExcluded = true;
                        _isCurrentAppForcedRule = true;
                        desiredV = false;
                        break;
                    case AppRuleAction.ForceEnglish:
                        _isCurrentAppForcedRule = true;
                        desiredV = false;
                        break;
                    case AppRuleAction.ForceVietnamese:
                        _isCurrentAppForcedRule = true;
                        desiredV = true;
                        break;
                    case AppRuleAction.UseCustomEncoding:
                        if (_settings.AutoSwitchEncodingPerApp && rule.CustomEncoding.HasValue)
                            newEncoding = rule.CustomEncoding.Value;
                        break;
                    case AppRuleAction.UseImeMode:
                        newMechanism = EngineMechanism.Ime;
                        break;
                    case AppRuleAction.UseHookMode:
                        newMechanism = EngineMechanism.Hook;
                        break;
                    case AppRuleAction.UseClipboardMode:
                        _appForceClipboard = true;
                        break;
                }
            }
        }
        _hasTitleFilteredAppRules = hasTitleRuleForProc;

        if (!isTrayOrSelf && !_isCurrentAppExcluded && !_isCurrentAppForcedRule && _settings.AutoRememberPerAppState)
        {
            bool found;
            bool rememberedV;
            if (Monitor.TryEnter(SettingsService.StateSyncRoot))
            {
                try
                {
                    found = _settings.RememberedAppStates.TryGetValue(proc, out rememberedV);
                    if (!found)
                    {
                        _settings.RememberedAppStates[proc] = desiredV;
                    }
                }
                finally
                {
                    Monitor.Exit(SettingsService.StateSyncRoot);
                }
                _appStateMirror[proc] = found ? rememberedV : desiredV;
            }
            else
            {
                found = _appStateMirror.TryGetValue(proc, out rememberedV);
                if (!found)
                {
                    _appStateMirror[proc] = desiredV;
                    string capturedProc = proc;
                    bool capturedDesired = desiredV;
                    ThreadPool.UnsafeQueueUserWorkItem(_ =>
                    {
                        lock (SettingsService.StateSyncRoot)
                        {
                            _settings.RememberedAppStates.TryAdd(capturedProc, capturedDesired);
                        }
                    }, null);
                }
            }
            if (found) desiredV = rememberedV;
        }

        if (isTrayOrSelf)
        {
            newEncoding = CharacterEncodingType.Unicode;
            newMechanism = EngineMechanism.Hook;
            _isCurrentAppExcluded = false;
            _isCurrentAppForcedRule = false;
            _isActiveWindowCad = false;
            _isActiveWindowOffice = false;
            _cadPreferClipboard = false;
            _appForceClipboard = false;
            _isFullscreenGameActive = false;
        }
        else if (CompatibilityEngine.IsNonGameProductivityOrRemoteApp(proc, cls, _settings) || likelyCad)
        {
            _isFullscreenGameActive = false;
        }

        _effectiveEncoding = newEncoding;
        _effectiveMechanism = newMechanism;

        var resolvedStrategy = (_cadPreferClipboard || _appForceClipboard || _settings.Cad.AlwaysUseClipboardAllApps)
            ? InjectionStrategy.ClipboardAtomic
            : CompatibilityEngine.ResolveStrategy(proc, title, cls, _settings);

        _cachedStrategy = resolvedStrategy;
        _cachedAllowAutocompleteClear =
            (resolvedStrategy is InjectionStrategy.BrowserAddressBarSafe or InjectionStrategy.SpreadsheetCellSafe) &&
            (cls.Contains("Chrome_WidgetWin", StringComparison.OrdinalIgnoreCase) ||
             cls.Contains("MozillaWindowClass", StringComparison.OrdinalIgnoreCase) ||
             cls.StartsWith("XLMAIN", StringComparison.OrdinalIgnoreCase) ||
             cls.StartsWith("EXCEL", StringComparison.OrdinalIgnoreCase));

        bool vChanged = _effectiveVietnamese != desiredV;
        _effectiveVietnamese = desiredV;

        if (!runBackgroundProbes) return;

        long gen = Interlocked.Increment(ref _windowRefreshGen);
        bool finalV = desiredV;
        ThreadPool.UnsafeQueueUserWorkItem(_ =>
        {
            try
            {
                if (vChanged) VietnameseStateChanged?.Invoke(finalV);
                if (Interlocked.Read(ref _windowRefreshGen) != gen) return;

                if (!isTrayOrSelf)
                {
                    if (likelyCad && hwnd != IntPtr.Zero)
                    {
                        var cadDet = CadFontEngine.DetectForWindow(hwnd, proc, _settings.Cad);
                        // v2.10.1: re-check generation INSIDE _windowSyncLock so a newer window switch can never be overwritten.
                        lock (_windowSyncLock)
                        {
                            if (Interlocked.Read(ref _windowRefreshGen) != gen) return;
                            _isActiveWindowCad = cadDet.IsCadProcess;
                            _cadPreferClipboard = cadDet.PreferClipboardPaste;
                            _cadStatusSummary = cadDet.StatusSummary;
                            if (cadDet.IsCadProcess)
                            {
                                newEncoding = cadDet.ResolvedEncoding;
                                newMechanism = EngineMechanism.Hook;
                                _effectiveEncoding = newEncoding;
                                _effectiveMechanism = newMechanism;
                                _cachedStrategy = (_cadPreferClipboard || _appForceClipboard || _settings.Cad.AlwaysUseClipboardAllApps)
                                    ? InjectionStrategy.ClipboardAtomic
                                    : CompatibilityEngine.ResolveStrategy(proc, title, cls, _settings);
                            }
                        }
                        if (cadDet.IsCadProcess)
                        {
                            if (hwnd != _lastCadNotifiedHwnd || !string.Equals(title, _lastCadNotifiedTitle, StringComparison.Ordinal))
                            {
                                _lastCadNotifiedHwnd = hwnd;
                                _lastCadNotifiedTitle = title;
                                CadWindowDetected?.Invoke(hwnd, proc, title);
                            }
                        }
                    }

                    _isActiveWindowOffice = _settings.AutoDetectOfficeFont && CadFontEngine.IsOfficeProcess(proc);
                    if (_isActiveWindowOffice && !_isActiveWindowCad)
                    {
                        var offDet = CadFontEngine.DetectOfficeFont(proc, _settings.Cad, newEncoding);
                        if (offDet.IsCadProcess)
                        {
                            lock (_windowSyncLock)
                            {
                                if (Interlocked.Read(ref _windowRefreshGen) == gen)
                                {
                                    newEncoding = offDet.ResolvedEncoding;
                                    _effectiveEncoding = newEncoding;
                                }
                            }
                        }
                    }

                    bool isNonGame = _isActiveWindowCad ||
                                     CompatibilityEngine.IsNonGameProductivityOrRemoteApp(proc, cls, _settings);
                    if (!isNonGame && hwnd != IntPtr.Zero)
                    {
                        bool fgIsBorderlessFullscreen = NativeMethods.IsWindowBorderlessFullscreen(hwnd);
                        _isFullscreenGameActive = CompatibilityEngine.IsGame(proc)
                            ? fgIsBorderlessFullscreen || NativeMethods.IsFullscreenGameRunning()
                            : fgIsBorderlessFullscreen && NativeMethods.IsFullscreenGameRunning();
                    }
                }

                UpdateCadPollTimerState((_isActiveWindowCad && _settings.Cad.Enabled) || _isActiveWindowOffice);
                CadStatusChanged?.Invoke(_cadStatusSummary, _isActiveWindowCad);
                ActiveAppChanged?.Invoke(proc, _effectiveVietnamese, _effectiveEncoding, _effectiveMechanism);
            }
            catch { }
        }, null);
    }

    private IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            int msg = unchecked((int)(long)wParam);
            if (msg is NativeMethods.WM_LBUTTONDOWN or NativeMethods.WM_RBUTTONDOWN or NativeMethods.WM_MBUTTONDOWN or NativeMethods.WM_XBUTTONDOWN)
            {
                lock (_engineLock)
                {
                    if (_imeComposing) CommitImeCompositionIfNeeded();
                    if (_engine.HasActiveWord) _engine.ResetWord(resetAutoCap: true);
                    ClearHistoryAndPendingProbe();
                }
                if (msg == NativeMethods.WM_LBUTTONDOWN)
                {
                    IntPtr targetWin = ResolveActivatableClickedWindow();
                    if (targetWin != IntPtr.Zero && targetWin != _activeHwnd)
                    {
                        SyncForegroundWindowFast(targetWin);
                    }
                    HandleActiveWindowClickContext(targetWin != IntPtr.Zero ? targetWin : _activeHwnd);
                }
                else
                {
                    IntPtr curFg = NativeMethods.GetForegroundWindow();
                    if (curFg != IntPtr.Zero && curFg != _activeHwnd)
                    {
                        SyncForegroundWindowFast(curFg);
                    }
                    if (msg is NativeMethods.WM_MBUTTONDOWN or NativeMethods.WM_XBUTTONDOWN && _isBrowserWindow)
                    {
                        _lastBrowserTitleSyncTick = 0;
                        ScheduleSameWindowTitleRefresh(_activeHwnd, 45, updateOmniboxFromTitle: true);
                    }
                }
            }
            else if (msg == NativeMethods.WM_LBUTTONUP)
            {
                IntPtr curFg = NativeMethods.GetForegroundWindow();
                if (curFg != IntPtr.Zero && curFg != _activeHwnd)
                {
                    SyncForegroundWindowFast(curFg);
                    if (_isBrowserWindow)
                    {
                        HandleActiveWindowClickContext(curFg);
                    }
                }
                if (_settings.RetroactiveAccenting && _effectiveVietnamese)
                {
                    ScheduleCaretWordProbe(delayMs: 55);
                }
            }
        }
        return NativeMethods.CallNextHookEx(_mouseHookId, nCode, wParam, lParam);
    }

    private IntPtr KeyboardHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode < 0 || IsCapturingHotkey)
            return NativeMethods.CallNextHookEx(_kbdHookId, nCode, wParam, lParam);

        try
        {
            IntPtr extraInfo = Marshal.ReadIntPtr(lParam, 16);
            if (extraInfo == NativeMethods.RINKEY_INJECTED_SIGNATURE)
                return NativeMethods.CallNextHookEx(_kbdHookId, nCode, wParam, lParam);

            long nowTick = Environment.TickCount64;
            Volatile.Write(ref _lastKbdEventTick, nowTick);

            int msg = unchecked((int)(long)wParam);
            bool isKeyDown = msg == NativeMethods.WM_KEYDOWN || msg == NativeMethods.WM_SYSKEYDOWN;
            bool isKeyUp = msg == NativeMethods.WM_KEYUP || msg == NativeMethods.WM_SYSKEYUP;

            uint vkCode = (uint)Marshal.ReadInt32(lParam, 0);
            uint evTime = (uint)Marshal.ReadInt32(lParam, 12);
            int vk = (int)vkCode;
            bool isModifierKey = vk is 0x10 or 0x11 or 0x12 or 0xA0 or 0xA1 or 0xA2 or 0xA3 or 0xA4 or 0xA5 or 0x5B or 0x5C;

            // v2.8.5: Zero-lag 0ms foreground window & Vie/Eng sync on EVERY key-down (eliminates 80ms throttle & Alt+Tab race)!
            if (isKeyDown)
            {
                IntPtr curFg = NativeMethods.GetForegroundWindow();
                if (curFg != IntPtr.Zero && curFg != _activeHwnd)
                {
                    lock (_engineLock)
                    {
                        if (_imeComposing) CommitImeCompositionIfNeeded();
                        if (_engine.HasActiveWord) _engine.ResetWord(resetAutoCap: true);
                        ClearHistoryAndPendingProbe();
                    }
                    SyncForegroundWindowFast(curFg);
                }
                else
                {
                    if (curFg != IntPtr.Zero &&
                        (string.IsNullOrEmpty(_activeProcessName) ||
                         _activeProcessName.Equals("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase)))
                    {
                        SyncForegroundWindowFast(curFg);
                    }
                    else if (!_isCurrentAppExcluded && !_isCurrentAppForcedRule && !_settings.AutoRememberPerAppState &&
                             _effectiveVietnamese != _settings.VietnameseEnabled)
                    {
                        _effectiveVietnamese = _settings.VietnameseEnabled;
                    }

                    if (_isBrowserWindow && !_engine.HasActiveWord && (nowTick - _lastBrowserTitleSyncTick) >= 250)
                    {
                        _lastBrowserTitleSyncTick = nowTick;
                        RefreshSameWindowTitleAndStrategyFast(curFg != IntPtr.Zero ? curFg : _activeHwnd, updateOmniboxFromTitle: false);
                    }

                    if (_isFullscreenGameActive && (nowTick - _lastFullscreenCheckTick) >= 1000)
                    {
                        _lastFullscreenCheckTick = nowTick;
                        if (!CompatibilityEngine.IsGame(_activeProcessName) &&
                            !NativeMethods.IsWindowBorderlessFullscreen(curFg != IntPtr.Zero ? curFg : _activeHwnd))
                        {
                            _isFullscreenGameActive = false;
                        }
                    }
                }
            }

            // Fullscreen Game Mode (~5ns fast bypass for all movement / WASD / Shift-sprint keys when Ctrl/Alt/Win are NOT held):
            if (_settings.GameModeEnabled && _isFullscreenGameActive && !isModifierKey)
            {
                if ((NativeMethods.GetAsyncKeyState(0x11) & 0x8000) == 0 &&
                    (NativeMethods.GetAsyncKeyState(0x12) & 0x8000) == 0 &&
                    (NativeMethods.GetAsyncKeyState(0x5B) & 0x8000) == 0 &&
                    (NativeMethods.GetAsyncKeyState(0x5C) & 0x8000) == 0)
                {
                    return NativeMethods.CallNextHookEx(_kbdHookId, nCode, wParam, lParam);
                }
            }

            // Track key-repeat strictly for modifier-based hotkeys (e.g. holding Alt+Z) — NEVER block normal typing!
            bool isHotkeyAutoRepeat = false;
            if ((uint)vk < 256u && !isModifierKey)
            {
                if (isKeyDown)
                {
                    if (_physKeyDown[vk] && unchecked(evTime - _physKeyTick[vk]) < 450u)
                    {
                        isHotkeyAutoRepeat = true;
                        _physKeyTick[vk] = evTime;
                    }
                    else
                    {
                        _physKeyDown[vk] = true;
                        _physKeyTick[vk] = evTime;
                    }
                }
                else if (isKeyUp)
                {
                    _physKeyDown[vk] = false;
                }
            }

            // ULTRA-FAST EXIT (~5ns, ZERO syscalls): Ignore key-up of all normal non-modifier keys immediately!
            if (!isKeyDown && !isModifierKey)
                return NativeMethods.CallNextHookEx(_kbdHookId, nCode, wParam, lParam);

            bool ctrl = (NativeMethods.GetAsyncKeyState(0x11) & 0x8000) != 0 || (isKeyDown && vk is 0x11 or 0xA2 or 0xA3);
            bool shift = (NativeMethods.GetAsyncKeyState(0x10) & 0x8000) != 0 || (isKeyDown && vk is 0x10 or 0xA0 or 0xA1);
            bool alt = (NativeMethods.GetAsyncKeyState(0x12) & 0x8000) != 0 || (isKeyDown && vk is 0x12 or 0xA4 or 0xA5);
            bool win = (NativeMethods.GetAsyncKeyState(0x5B) & 0x8000) != 0 ||
                       (NativeMethods.GetAsyncKeyState(0x5C) & 0x8000) != 0 ||
                       (isKeyDown && vk is 0x5B or 0x5C);

            // 1. Peak Modifier-Only Chord Tracker (Ctrl+Shift Vie/Eng toggle + Shift+Alt Hook/IME toggle)
            if (isKeyDown)
            {
                if (isModifierKey)
                {
                    if (_settings.GameModeEnabled && _isFullscreenGameActive)
                        return NativeMethods.CallNextHookEx(_kbdHookId, nCode, wParam, lParam);
                    if (!_chordInProgress)
                    {
                        _chordInProgress = true;
                        _chordInvalidatedByNonModifier = false;
                        _peakCtrl = _peakShift = _peakAlt = _peakWin = false;
                    }
                    if (ctrl) _peakCtrl = true;
                    if (shift) _peakShift = true;
                    if (alt) _peakAlt = true;
                    if (win) _peakWin = true;
                    return NativeMethods.CallNextHookEx(_kbdHookId, nCode, wParam, lParam);
                }
                if (_chordInProgress) _chordInvalidatedByNonModifier = true;
            }
            else if (isKeyUp && isModifierKey && _chordInProgress)
            {
                bool remCtrl = ctrl && vk is not (0x11 or 0xA2 or 0xA3);
                bool remShift = shift && vk is not (0x10 or 0xA0 or 0xA1);
                bool remAlt = alt && vk is not (0x12 or 0xA4 or 0xA5);
                bool remWin = ((NativeMethods.GetAsyncKeyState(0x5B) & 0x8000) != 0 && vk != 0x5B) ||
                              ((NativeMethods.GetAsyncKeyState(0x5C) & 0x8000) != 0 && vk != 0x5C);

                if (!remCtrl && !remShift && !remAlt && !remWin)
                {
                    if (!_chordInvalidatedByNonModifier && !_isCurrentAppExcluded &&
                        !(_settings.GameModeEnabled && _isFullscreenGameActive) && CanFireHotkey())
                    {
                        if ((_settings.ToggleEvHotkey.VirtualKey == 0 && _settings.ToggleEvHotkey.HasAnyModifier &&
                             MatchesPeakModifiers(_settings.ToggleEvHotkey)) ||
                            (_settings.EvRestoreHotkey.VirtualKey == 0 && _settings.EvRestoreHotkey.HasAnyModifier &&
                             MatchesPeakModifiers(_settings.EvRestoreHotkey)))
                        {
                            ToggleVietnameseWithEvRestore();
                        }
                        else if (_settings.ToggleMechanismHotkey.VirtualKey == 0 && _settings.ToggleMechanismHotkey.HasAnyModifier &&
                                 MatchesPeakModifiers(_settings.ToggleMechanismHotkey))
                        {
                            ToggleMechanism();
                        }
                    }
                    ResetChordState();
                }
                return NativeMethods.CallNextHookEx(_kbdHookId, nCode, wParam, lParam);
            }

            if (!isKeyDown)
                return NativeMethods.CallNextHookEx(_kbdHookId, nCode, wParam, lParam);

            // 2. Fast-path for Explicit Modifier Shortcuts (Alt+Z, Ctrl+Space, Ctrl+Shift+F9, Ctrl+Shift+M, F1..F12)
            if (ctrl || alt || win)
            {
                if (!isHotkeyAutoRepeat)
                {
                    if (ctrl && shift && alt && win)
                    {
                        if (vk == 0x70) { if (alt) NativeMethods.SendVkTap(0x11); if (CanFireHotkey()) SetVietnameseEnabled(true); return (IntPtr)1; }
                        if (vk == 0x71) { if (alt) NativeMethods.SendVkTap(0x11); if (CanFireHotkey()) SetVietnameseEnabled(false); return (IntPtr)1; }
                    }

                    bool matchToggleEv = _settings.ToggleEvHotkey.VirtualKey == vk &&
                                         MatchesModifiers(_settings.ToggleEvHotkey, ctrl, shift, alt, win);
                    bool matchEvRestore = _settings.EvRestoreHotkey.VirtualKey == vk &&
                                          MatchesModifiers(_settings.EvRestoreHotkey, ctrl, shift, alt, win);

                    if (!_isCurrentAppExcluded && (matchToggleEv || matchEvRestore))
                    {
                        if (alt) NativeMethods.SendVkTap(0x11);
                        if (CanFireHotkey()) ToggleVietnameseWithEvRestore();
                        return (IntPtr)1;
                    }
                    if (_settings.ToggleMechanismHotkey.VirtualKey == vk && MatchesModifiers(_settings.ToggleMechanismHotkey, ctrl, shift, alt, win))
                    {
                        if (alt) NativeMethods.SendVkTap(0x11);
                        if (CanFireHotkey()) ToggleMechanism();
                        return (IntPtr)1;
                    }
                    if (_settings.PhraseCheckEnabled && _settings.PhraseFixHotkey.VirtualKey == vk &&
                        MatchesModifiers(_settings.PhraseFixHotkey, ctrl, shift, alt, win))
                    {
                        if (TryApplyActivePhraseFix())
                        {
                            if (alt) NativeMethods.SendVkTap(0x11);
                            return (IntPtr)1;
                        }
                    }

                    if (_settings.ConvertSelectionHotkey.VirtualKey == vk &&
                        MatchesModifiers(_settings.ConvertSelectionHotkey, ctrl, shift, alt, win))
                    {
                        if (alt) NativeMethods.SendVkTap(0x11);
                        if (CanFireHotkey()) SelectionConvertRequested?.Invoke();
                        return (IntPtr)1;
                    }

                    if (_settings.RemoteShortcutEnabled && _settings.RemoteShortcutHotkey.VirtualKey == vk &&
                        MatchesModifiers(_settings.RemoteShortcutHotkey, ctrl, shift, alt, win))
                    {
                        if (alt) NativeMethods.SendVkTap(0x11);
                        if (CanFireHotkey()) RemoteShortcutRequested?.Invoke();
                        return (IntPtr)1;
                    }

                    if (_settings.RestoreWordHotkey.VirtualKey == vk && MatchesModifiers(_settings.RestoreWordHotkey, ctrl, shift, alt, win))
                    {
                        lock (_engineLock)
                        {
                            if (_engine.HasActiveWord && CanFireHotkey())
                            {
                                if (alt) NativeMethods.SendVkTap(0x11);
                                if (_imeComposing)
                                {
                                    _imeComposing = false;
                                    HideImeOverlay();
                                    NativeMethods.SendUnicodeText(_engine.CurrentRawWord);
                                    _engine.ResetWord();
                                }
                                else
                                {
                                    var restore = _engine.RestoreCurrentWordToRaw(_effectiveEncoding);
                                    if (restore.Handled) InjectReplacement(restore.BackspaceCount, restore.ReplacementText);
                                }
                                return (IntPtr)1;
                            }
                        }
                    }

                    if ((vk >= 0x70 && vk <= 0x7B) || vk == 0x20)
                    {
                        if (TryHandleFunctionHotkey(ctrl, shift, alt, win, vk))
                        {
                            if (alt) NativeMethods.SendVkTap(0x11);
                            return (IntPtr)1;
                        }
                    }
                }

                if (_isBrowserWindow)
                {
                    if (ctrl && !alt && !win)
                    {
                        if (!shift && vk is 0x4C or 0x4B or 0x45) // Ctrl+L, Ctrl+K, Ctrl+E (focus Omnibox)
                        {
                            SetBrowserOmniboxLikely(true, _activeHwnd);
                        }
                        else if ((!shift && vk is 0x54 or 0x4E) || (shift && vk == 0x4E)) // Ctrl+T, Ctrl+N, Ctrl+Shift+N
                        {
                            SetBrowserOmniboxLikely(true, _activeHwnd);
                            _lastBrowserTitleSyncTick = 0;
                            ScheduleSameWindowTitleRefresh(_activeHwnd, 45, updateOmniboxFromTitle: true);
                        }
                        else if (vk is 0x09 or 0x21 or 0x22 or 0x57 or 0x73 || (vk >= 0x31 && vk <= 0x39)) // Ctrl+Tab, PgUp/PgDn, W, F4, 1..9
                        {
                            _lastBrowserTitleSyncTick = 0;
                            ScheduleSameWindowTitleRefresh(_activeHwnd, 35, updateOmniboxFromTitle: true);
                        }
                    }
                    else if (alt && !ctrl && !shift && !win && vk == 0x44) // Alt+D
                    {
                        SetBrowserOmniboxLikely(true, _activeHwnd);
                    }
                }
                else if (_isActiveWindowCad && ctrl && vk is 0x09 or 0x73 or 0x75) // Ctrl+Tab / Ctrl+F4 / Ctrl+F6 MDI drawing switch in AutoCAD
                {
                    ScheduleSameWindowTitleRefresh(_activeHwnd, 45, updateOmniboxFromTitle: false);
                }

                lock (_engineLock)
                {
                    if (_imeComposing) CommitImeCompositionIfNeeded();
                    if (_engine.HasActiveWord) _engine.ResetWord(resetAutoCap: true);
                    ClearHistoryAndPendingProbe();
                }
                return NativeMethods.CallNextHookEx(_kbdHookId, nCode, wParam, lParam);
            }

            if (_settings.GameModeEnabled && _isFullscreenGameActive)
                return NativeMethods.CallNextHookEx(_kbdHookId, nCode, wParam, lParam);

            // 2b. Numpad digits/operators (0x60..0x6F): ALWAYS literal numbers (never trigger VNI tones!)
            if (vk >= 0x60 && vk <= 0x6F)
            {
                uint npScan = (uint)Marshal.ReadInt32(lParam, 4);
                bool hasNpChar = TryTranslateKeyFast(vkCode, npScan, shift, out char npCh);
                lock (_engineLock)
                {
                    if (_imeComposing) CommitImeCompositionIfNeeded();
                    if (_engine.HasActiveWord) _engine.ResetWord(resetAutoCap: false);
                    if (hasNpChar)
                    {
                        AppendMacroTokens(npCh, npCh.ToString());
                        if (!_effectiveVietnamese && _settings.RestoreOnEvSwitch) AppendToEnglishBuffer(npCh);
                        AppendToRecentTyped(npCh.ToString());
                    }
                    else
                    {
                        _macroTokenRaw.Clear();
                        _macroTokenScreen.Clear();
                    }
                    ClearHistoryAndPendingProbe();
                }
                return NativeMethods.CallNextHookEx(_kbdHookId, nCode, wParam, lParam);
            }

            // 3. Navigation keys & Browser F6 pane toggle
            if (vk is 0x25 or 0x26 or 0x27 or 0x28 or 0x23 or 0x24 or 0x21 or 0x22 or 0x1B or 0x2E ||
                (_isBrowserWindow && vk == 0x75))
            {
                lock (_engineLock)
                {
                    if (_imeComposing) CommitImeCompositionIfNeeded();
                    if (_engine.HasActiveWord) _engine.ResetWord(resetAutoCap: true);
                    _macroTokenRaw.Clear();
                    _macroTokenScreen.Clear();
                    ClearHistoryAndPendingProbe();
                }
                if (_isBrowserWindow && vk == 0x75)
                {
                    SetBrowserOmniboxLikely(!_browserOmniboxLikely, _activeHwnd);
                }
                else if (_isBrowserWindow && vk == 0x1B && _browserOmniboxLikely)
                {
                    SetBrowserOmniboxLikely(false, _activeHwnd);
                }
                else if (vk is 0x25 or 0x26 or 0x27 or 0x28 or 0x23 or 0x24 or 0x2E)
                {
                    ScheduleCaretWordProbe(delayMs: 55);
                }
                return NativeMethods.CallNextHookEx(_kbdHookId, nCode, wParam, lParam);
            }

            // 4. Backspace
            if (vk == 0x08)
            {
                lock (_engineLock)
                {
                    if (_imeComposing)
                    {
                        _engine.ProcessBackspace();
                        UpdateImeOverlay();
                        return (IntPtr)1;
                    }

                    TryConsumePendingRehydratedWord();
                    Interlocked.Increment(ref _caretProbeGen);

                    if (_engine.HasActiveWord)
                    {
                        _engine.ProcessBackspace();
                    }
                    else if (_settings.RetroactiveAccenting && _effectiveMechanism != EngineMechanism.Ime && _wordHistory.Count > 0)
                    {
                        int last = _wordHistory.Count - 1;
                        var hw = _wordHistory[last];
                        if (hw.TrailingSpaces > 0)
                        {
                            hw.TrailingSpaces--;
                            if (hw.TrailingSpaces == 0)
                            {
                                _wordHistory.RemoveAt(last);
                                _engine.LoadExistingWord(hw.UnicodeWord);
                            }
                            else
                            {
                                _wordHistory[last] = hw;
                            }
                        }
                        else
                        {
                            _wordHistory.RemoveAt(last);
                            _engine.LoadExistingWord(hw.UnicodeWord);
                            _engine.ProcessBackspace();
                        }
                    }
                    if (_englishBuffer.Length > 0) _englishBuffer.Length--;
                    if (_recentTypedBuffer.Length > 0) _recentTypedBuffer.Length--;
                    if (_macroTokenRaw.Length > 0) _macroTokenRaw.Length--;
                    if (_macroTokenScreen.Length > 0) _macroTokenScreen.Length--;
                    EvaluatePhraseSuggestionLocked();
                }
                return NativeMethods.CallNextHookEx(_kbdHookId, nCode, wParam, lParam);
            }

            if (_settings.DisableInPasswordFields && IsPasswordFieldFocusedCached())
            {
                lock (_engineLock)
                {
                    if (_engine.HasActiveWord) _engine.ResetWord(resetAutoCap: true);
                    _englishBuffer.Clear();
                    _macroTokenRaw.Clear();
                    _macroTokenScreen.Clear();
                }
                if (vk == 0x09)
                {
                    InvalidatePasswordCache();
                    if (_isBrowserWindow && _browserOmniboxLikely) SetBrowserOmniboxLikely(false, _activeHwnd);
                }
                return NativeMethods.CallNextHookEx(_kbdHookId, nCode, wParam, lParam);
            }

            bool allowMacrosHere = _settings.MacroEnabled &&
                                   (_effectiveVietnamese || _settings.AllowMacroWhenVietnameseOff);

            if (!_effectiveVietnamese && !allowMacrosHere && !_settings.RestoreOnEvSwitch)
            {
                if (vk == 0x09)
                {
                    InvalidatePasswordCache();
                    if (_isBrowserWindow && _browserOmniboxLikely) SetBrowserOmniboxLikely(false, _activeHwnd);
                }
                return NativeMethods.CallNextHookEx(_kbdHookId, nCode, wParam, lParam);
            }

            // 5. Word boundaries: Space, Tab, Enter
            if (vk is 0x20 or 0x09 or 0x0D)
            {
                bool handledBoundary;
                lock (_engineLock)
                {
                    Interlocked.Increment(ref _caretProbeGen);
                    Interlocked.Exchange(ref _pendingProbe, null);
                    // Remember the real boundary key's scan code / extended flag / Shift so a swallowed key is
                    // re-emitted identically (Shift+Enter, Numpad Enter, KeyboardEvent.code in browsers).
                    _boundaryScan = (ushort)Marshal.ReadInt32(lParam, 4);
                    _boundaryExtended = (Marshal.ReadInt32(lParam, 8) & 0x01) != 0;
                    _boundaryShift = shift;
                    handledBoundary = HandleWordBoundary(vk, allowMacrosHere);
                }
                if (vk == 0x09)
                {
                    InvalidatePasswordCache();
                    if (_isBrowserWindow && _browserOmniboxLikely) SetBrowserOmniboxLikely(false, _activeHwnd);
                }
                if (vk == 0x0D && _isBrowserWindow && _browserOmniboxLikely)
                {
                    SetBrowserOmniboxLikely(false, _activeHwnd);
                    _lastBrowserTitleSyncTick = 0;
                    ScheduleSameWindowTitleRefresh(_activeHwnd, 120, updateOmniboxFromTitle: false);
                }
                return handledBoundary ? (IntPtr)1 : NativeMethods.CallNextHookEx(_kbdHookId, nCode, wParam, lParam);
            }

            uint scanCode = (uint)Marshal.ReadInt32(lParam, 4);
            if (!TryTranslateKeyFast(vkCode, scanCode, shift, out char ch))
                return NativeMethods.CallNextHookEx(_kbdHookId, nCode, wParam, lParam);

            lock (_engineLock)
            {
                if (!char.IsLetterOrDigit(ch) && !IsActiveModifierSymbol(ch))
                {
                    Interlocked.Increment(ref _caretProbeGen);
                    Interlocked.Exchange(ref _pendingProbe, null);
                    bool punctEmitted = false;
                    if (allowMacrosHere && _engine.HasActiveWord && ch is '?' or '.' or '!' or ',' or ':' or ';')
                        punctEmitted = TryExpandMacroOnPunctuation(ch);

                    // Auto-restore invalid non-Vietnamese words/URLs before boundary punctuation (e.g. windows.com, teams.microsoft.com, user@gmail.com, dead,)
                    // while leaving 100% of valid Vietnamese syllables (chào, được. QĐ. sê-ri) untouched!
                    if (!punctEmitted && _effectiveVietnamese && _engine.HasActiveWord &&
                        _settings.SpellCheck && _settings.RestoreWrongSpelling && !_engine.IsRehydratedUnmodified &&
                        ch is '.' or ',' or '?' or '!' or ';' or ':' or '/' or '@' or '-' or '_' &&
                        !_engine.IsCurrentWordValidVietnamese() &&
                        !VietnameseEngine.IsInRestoreExceptions(_engine.CurrentRawWord, _settings.RestoreExceptions))
                    {
                        string rawW = _engine.CurrentRawWord;
                        string oldUni = _engine.CurrentUnicodeWord;
                        if (_imeComposing)
                        {
                            _imeComposing = false;
                            HideImeOverlay();
                            NativeMethods.SendUnicodeText(rawW + ch);
                            punctEmitted = true;
                        }
                        else
                        {
                            var restore = _engine.RestoreCurrentWordToRaw(_effectiveEncoding);
                            if (restore.Handled)
                            {
                                InjectReplacement(restore.BackspaceCount, restore.ReplacementText + ch);
                                punctEmitted = true;
                            }
                        }
                        ReplaceMacroScreenSuffix(oldUni, rawW + ch, ch);
                        AppendToRecentTyped(rawW);
                        AppendToRecentTyped(ch.ToString());
                        _engine.ResetWord();
                        _wordHistory.Clear();
                        _engine.NotifySentenceBoundary(ch);
                        EvaluatePhraseSuggestionLocked();
                        if (punctEmitted) return (IntPtr)1;
                        return NativeMethods.CallNextHookEx(_kbdHookId, nCode, wParam, lParam);
                    }

                    if (_imeComposing) CommitImeCompositionIfNeeded();
                    if (!_effectiveVietnamese && _settings.RestoreOnEvSwitch) AppendToEnglishBuffer(ch);
                    AppendMacroTokens(ch, ch.ToString());
                    if (_effectiveVietnamese && _engine.HasActiveWord)
                    {
                        AppendToRecentTyped(_engine.CurrentUnicodeWord);
                        AppendToRecentTyped(ch.ToString());
                    }
                    else
                    {
                        AppendToRecentTyped(ch.ToString());
                    }
                    if (_engine.HasActiveWord) _engine.ResetWord();
                    _wordHistory.Clear();
                    _engine.NotifySentenceBoundary(ch);
                    EvaluatePhraseSuggestionLocked();
                    if (punctEmitted) return (IntPtr)1;
                    return NativeMethods.CallNextHookEx(_kbdHookId, nCode, wParam, lParam);
                }

                if (!_effectiveVietnamese)
                {
                    Interlocked.Increment(ref _caretProbeGen);
                    if (_settings.RestoreOnEvSwitch) AppendToEnglishBuffer(ch);
                    if (allowMacrosHere) _engine.AppendRawForMacro(ch);
                    AppendMacroTokens(ch, ch.ToString());
                    AppendToRecentTyped(ch.ToString());
                    EvaluatePhraseSuggestionLocked();
                    return NativeMethods.CallNextHookEx(_kbdHookId, nCode, wParam, lParam);
                }

                // 6. Retroactive Rehydration + Zero-Allocation Vietnamese Engine
                TryConsumePendingRehydratedWord();
                Interlocked.Increment(ref _caretProbeGen);

                string prevUniWord = _engine.CurrentUnicodeWord;
                var opt = new EngineOptions(
                    _settings.InputMethod,
                    _effectiveEncoding,
                    _settings.ModernTonePlacement,
                    _settings.FreeTonePlacement,
                    _settings.SpellCheck,
                    _settings.AutoCapitalizeSentence,
                    _settings.CustomKeys,
                    _settings.EnableBracketShortcut);

                var res = _engine.ProcessChar(ch, in opt);

                if (res.Handled)
                {
                    ReplaceMacroScreenSuffix(prevUniWord, _engine.CurrentUnicodeWord, ch);
                }
                else
                {
                    AppendMacroTokens(ch, ch.ToString());
                }

                EvaluatePhraseSuggestionLocked();

                if (_effectiveMechanism == EngineMechanism.Ime)
                {
                    _imeComposing = _engine.HasActiveWord;
                    UpdateImeOverlay();
                    return (IntPtr)1;
                }

                if (res.Handled)
                {
                    InjectReplacement(res.BackspaceCount, res.ReplacementText);
                    return (IntPtr)1;
                }
            }
        }
        catch
        {
            // Fail-safe: NEVER block or freeze user's keyboard!
        }

        return NativeMethods.CallNextHookEx(_kbdHookId, nCode, wParam, lParam);
    }

    private void PushWordToHistory(string word, int trailingSpaces)
    {
        if (!_settings.RetroactiveAccenting || string.IsNullOrEmpty(word)) return;
        if (_wordHistory.Count >= 16) _wordHistory.RemoveAt(0);
        _wordHistory.Add(new HistoryWord { UnicodeWord = word, TrailingSpaces = trailingSpaces });
    }

    private bool TryHandleFunctionHotkey(bool ctrl, bool shift, bool alt, bool win, int vk)
    {
        var fh = _settings.FunctionHotkeys;
        if (ctrl != fh.ModCtrl || shift != fh.ModShift || alt != fh.ModAlt || win != fh.ModWin)
            return false;

        switch (vk)
        {
            case 0x70 when fh.EnableF1Vietnamese:
                if (CanFireHotkey()) SetVietnameseEnabled(true);
                return true;
            case 0x71 when fh.EnableF2English:
                if (CanFireHotkey()) SetVietnameseEnabled(false);
                return true;
            case 0x72 when fh.EnableF3Unicode:
                if (CanFireHotkey())
                    ThreadPool.UnsafeQueueUserWorkItem(_ => QuickEncodingChanged?.Invoke(CharacterEncodingType.Unicode), null);
                return true;
            case 0x73 when fh.EnableF4QuickEncoding:
                if (CanFireHotkey())
                {
                    var f4Enc = fh.F4Encoding;
                    ThreadPool.UnsafeQueueUserWorkItem(_ => QuickEncodingChanged?.Invoke(f4Enc), null);
                }
                return true;
            case 0x74 when fh.EnableF5Settings:
                if (CanFireHotkey())
                    ThreadPool.UnsafeQueueUserWorkItem(_ => OpenSettingsTabRequested?.Invoke(6), null);
                return true;
            case 0x75 when fh.EnableF6ConverterTool:
                if (CanFireHotkey())
                    ThreadPool.UnsafeQueueUserWorkItem(_ => OpenSettingsTabRequested?.Invoke(5), null);
                return true;
            case 0x76 when fh.EnableF7ConvertClipboard:
                if (CanFireHotkey())
                    ThreadPool.UnsafeQueueUserWorkItem(_ => ClipboardConvertRequested?.Invoke(), null);
                return true;
            case 0x77 when fh.EnableF8MacroTable:
                if (CanFireHotkey())
                    ThreadPool.UnsafeQueueUserWorkItem(_ => OpenSettingsTabRequested?.Invoke(2), null);
                return true;
            case 0x78 when fh.EnableF9ToggleMacro:
                if (CanFireHotkey())
                    ThreadPool.UnsafeQueueUserWorkItem(_ => MacroToggleRequested?.Invoke(), null);
                return true;
            case 0x7A when fh.EnableF11ToggleSpecialApps:
                if (CanFireHotkey())
                    ThreadPool.UnsafeQueueUserWorkItem(_ => SpecialAppsToggleRequested?.Invoke(), null);
                return true;
            case (0x7B or 0x20) when fh.EnableF12SpaceReset:
                if (CanFireHotkey()) ResetEngineAndHook();
                return true;
            default:
                return false;
        }
    }

    private bool HandleWordBoundary(int vk, bool allowMacrosHere)
    {
        bool triggerMacro = allowMacrosHere &&
                            (vk == 0x20 ||
                             (vk == 0x09 && _settings.MacroTriggerOnTab) ||
                             (vk == 0x0D && _settings.MacroTriggerOnEnter));

        if (triggerMacro && TryLookupSmartMacroLocked(out string macroText, out string screenToken))
        {
            string encodedMacro = _effectiveEncoding == CharacterEncodingType.Unicode
                ? macroText
                : EncodingConverter.FromUnicode(macroText, _effectiveEncoding);
            string suffix = vk == 0x20 ? " " : string.Empty;
            bool wasComposing = _imeComposing;

            if (_imeComposing)
            {
                _imeComposing = false;
                HideImeOverlay();
                NativeMethods.SendUnicodeText(encodedMacro + suffix);
            }
            else
            {
                string currentlyTyped = _effectiveVietnamese && _effectiveEncoding != CharacterEncodingType.Unicode
                    ? EncodingConverter.FromUnicode(screenToken, _effectiveEncoding)
                    : screenToken;
                ushort trailing = vk == 0x20 ? (ushort)0 : (ushort)vk;
                InjectReplacement(currentlyTyped.Length, encodedMacro + suffix, trailing);
            }

            _wordHistory.Clear();
            _engine.ResetWord();
            _macroTokenRaw.Clear();
            _macroTokenScreen.Clear();
            if (vk == 0x20)
            {
                AppendToRecentTyped(macroText);
                AppendToRecentTyped(" ");
                EvaluatePhraseSuggestionLocked();
            }
            else
            {
                _recentTypedBuffer.Clear();
                _activePhraseMatch = null;
                HideSpellOverlayOffThreadIfVisible();
            }
            if (vk == 0x0D) _engine.NotifySentenceBoundary('\n');
            // Space is embedded in the replacement; Tab/Enter are re-emitted atomically (non-IME path).
            return vk == 0x20 || !wasComposing;
        }

        _macroTokenRaw.Clear();
        _macroTokenScreen.Clear();

        if (!_engine.HasActiveWord)
        {
            if (!_effectiveVietnamese && _settings.RestoreOnEvSwitch)
            {
                if (vk == 0x20) AppendToEnglishBuffer(' ');
                else _englishBuffer.Clear();
            }
            if (vk == 0x20 && _wordHistory.Count > 0)
            {
                int last = _wordHistory.Count - 1;
                var hw = _wordHistory[last];
                hw.TrailingSpaces++;
                _wordHistory[last] = hw;
            }
            else if (vk is 0x0D or 0x09)
            {
                _wordHistory.Clear();
            }
            if (vk == 0x20)
            {
                AppendToRecentTyped(" ");
                EvaluatePhraseSuggestionLocked();
            }
            if (vk == 0x0D) _engine.NotifySentenceBoundary('\n');
            return false;
        }

        string rawWord = _engine.CurrentRawWord;
        string uniWord = _engine.CurrentUnicodeWord;

        bool checkRestore = _effectiveVietnamese && _settings.SpellCheck && _settings.RestoreWrongSpelling &&
                            !_engine.IsRehydratedUnmodified &&
                            (vk == 0x20 || vk == 0x09 || (vk == 0x0D && _settings.RestoreOnEnter));

        if (checkRestore && !_engine.IsCurrentWordValidVietnamese() && !VietnameseEngine.IsInRestoreExceptions(rawWord, _settings.RestoreExceptions))
        {
            if (_imeComposing)
            {
                _imeComposing = false;
                HideImeOverlay();
                NativeMethods.SendUnicodeText(rawWord);
                if (vk == 0x20) PushWordToHistory(rawWord, 1); else _wordHistory.Clear();
                _engine.ResetWord();
                if (vk == 0x0D) _engine.NotifySentenceBoundary('\n');
                return false;
            }

            var restore = _engine.RestoreCurrentWordToRaw(_effectiveEncoding);
            bool swallowBoundary = false;
            if (restore.Handled)
            {
                // v2.8.4: the real boundary key used to pass through BEFORE our injected backspaces were
                // processed (SendInput from inside a LL hook is queued after the current event), so with fast
                // typing the restore could eat the space / previous letter. Re-emit the key atomically instead.
                InjectReplacement(restore.BackspaceCount, restore.ReplacementText, (ushort)vk);
                swallowBoundary = true;
            }
            if (vk == 0x20) PushWordToHistory(rawWord, 1); else _wordHistory.Clear();
            _engine.ResetWord();
            if (vk == 0x0D) _engine.NotifySentenceBoundary('\n');
            return swallowBoundary;
        }

        if (_imeComposing)
        {
            CommitImeCompositionIfNeeded();
            if (vk == 0x20) PushWordToHistory(uniWord, 1); else _wordHistory.Clear();
            _engine.ResetWord();
            if (vk == 0x0D) _engine.NotifySentenceBoundary('\n');
            return false;
        }

        if (!_effectiveVietnamese && _settings.RestoreOnEvSwitch)
        {
            if (vk == 0x20) AppendToEnglishBuffer(' ');
            else _englishBuffer.Clear();
        }
        if (vk == 0x20)
        {
            PushWordToHistory(uniWord, 1);
            if (_effectiveVietnamese)
            {
                AppendToRecentTyped(uniWord);
                AppendToRecentTyped(" ");
                EvaluatePhraseSuggestionLocked();
            }
        }
        else
        {
            _wordHistory.Clear();
            _recentTypedBuffer.Clear();
            _activePhraseMatch = null;
            HideSpellOverlayOffThreadIfVisible();
        }
        _engine.ResetWord();
        if (vk == 0x0D) _engine.NotifySentenceBoundary('\n');
        return false;
    }

    private bool TryExpandMacroOnPunctuation(char punct)
    {
        if (punct is '?' or '.' or '!' or ',' or ':' or ';')
        {
            string raw = _engine.CurrentRawWord;
            string uni = _engine.CurrentUnicodeWord;
            if (MacroEngine.TryMatch(raw, _settings, out string rep) ||
                MacroEngine.TryMatch(uni, _settings, out rep))
            {
                string encoded = _effectiveEncoding == CharacterEncodingType.Unicode
                    ? rep
                    : EncodingConverter.FromUnicode(rep, _effectiveEncoding);
                if (_imeComposing)
                {
                    _imeComposing = false;
                    HideImeOverlay();
                    NativeMethods.SendUnicodeText(encoded + punct);
                    return true;
                }

                string typed = _effectiveVietnamese
                    ? (_effectiveEncoding == CharacterEncodingType.Unicode ? uni : EncodingConverter.FromUnicode(uni, _effectiveEncoding))
                    : raw;
                // v2.8.4: emit the punctuation inside the same atomic batch (no reordering on fast typing).
                InjectReplacement(typed.Length, encoded + punct);
                return true;
            }
        }
        return false;
    }

    // Real boundary key details captured in the hook callback (hook thread, under _engineLock).
    private ushort _boundaryScan;
    private bool _boundaryExtended;
    private bool _boundaryShift;

    private void InjectReplacement(int backspaces, string replacementText, ushort trailingVk = 0)
    {
        ushort tScan = trailingVk != 0 ? _boundaryScan : (ushort)0;
        bool tExt = trailingVk != 0 && _boundaryExtended;
        bool tShift = trailingVk != 0 && _boundaryShift;

        var strategy = _cachedStrategy;
        if (strategy == InjectionStrategy.ClipboardAtomic)
        {
            SendViaClipboardSerialized(backspaces, replacementText, trailingVk, tScan, tExt, tShift);
            return;
        }

        bool useScanCode = strategy == InjectionStrategy.GameModeSafe;
        bool clearAutocomplete = _cachedAllowAutocompleteClear && backspaces > 0 &&
                                 (strategy == InjectionStrategy.SpreadsheetCellSafe || _browserOmniboxLikely);
        NativeMethods.SendAtomicReplacement(backspaces, replacementText, useScanCode, clearAutocomplete,
            trailingVk, tScan, tExt, tShift);
    }

    /// <summary>
    /// Flicker-free Serialized Clipboard Paste Engine: prepares Clipboard text FIRST (with retry),
    /// then sends Backspaces + Ctrl+V in ONE atomic SendInput batch (never double-backspaces on clipboard lock!).
    /// </summary>
    private bool _hasSavedUserClipboard;

    private void SendViaClipboardSerialized(int backspaces, string text, ushort trailingVk = 0,
        ushort trailingScan = 0, bool trailingExtended = false, bool trailingShift = false)
    {
        int delayMs = Math.Clamp(_settings.Cad.ClipboardPasteDelayMs, 0, 120);
        Interlocked.Increment(ref _pendingClipboardOps);

        Application.Current?.Dispatcher.BeginInvoke(async () =>
        {
            await _clipboardSemaphore.WaitAsync();
            try
            {
                if (!_hasSavedUserClipboard)
                {
                    try { _savedUserClipboard = Clipboard.ContainsText() ? Clipboard.GetText() : null; } catch { _savedUserClipboard = null; }
                    _hasSavedUserClipboard = true;
                }

                if (string.IsNullOrEmpty(text))
                {
                    if (backspaces > 0 || trailingVk != 0)
                        NativeMethods.SendAtomicReplacement(backspaces, null, false, false, trailingVk, trailingScan, trailingExtended, trailingShift);
                }
                else
                {
                    bool setOk = false;
                    for (int attempt = 0; attempt < 4; attempt++)
                    {
                        try
                        {
                            Clipboard.SetText(text);
                            setOk = true;
                            break;
                        }
                        catch
                        {
                            await Task.Delay(12);
                        }
                    }

                    if (!setOk)
                    {
                        NativeMethods.SendAtomicReplacement(backspaces, text, false, false, trailingVk, trailingScan, trailingExtended, trailingShift);
                    }
                    else
                    {
                        if (delayMs > 0) await Task.Delay(delayMs);
                        NativeMethods.SendAtomicBackspaceAndCtrlV(backspaces, includeCtrlV: true, trailingVk, trailingScan, trailingExtended, trailingShift);
                    }
                }
            }
            finally
            {
                if (Interlocked.Decrement(ref _pendingClipboardOps) == 0 && _hasSavedUserClipboard)
                {
                    _ = RestoreClipboardAfterSettleAsync(Math.Max(55, delayMs + 40));
                }
                _clipboardSemaphore.Release();
            }
        });
    }

    private async Task RestoreClipboardAfterSettleAsync(int waitMs)
    {
        await Task.Delay(waitMs);
        if (Volatile.Read(ref _pendingClipboardOps) != 0) return;

        await _clipboardSemaphore.WaitAsync();
        try
        {
            if (Volatile.Read(ref _pendingClipboardOps) == 0 && _hasSavedUserClipboard)
            {
                string? backup = _savedUserClipboard;
                _savedUserClipboard = null;
                _hasSavedUserClipboard = false;
                if (backup != null)
                {
                    try { Clipboard.SetText(backup); } catch { }
                }
            }
        }
        finally
        {
            _clipboardSemaphore.Release();
        }
    }

    private void CommitImeCompositionIfNeeded()
    {
        if (!_imeComposing) return;
        _imeComposing = false;
        HideImeOverlay();
        string word = _engine.CurrentUnicodeWord;
        if (!string.IsNullOrEmpty(word))
        {
            string encoded = _effectiveEncoding == CharacterEncodingType.Unicode
                ? word
                : EncodingConverter.FromUnicode(word, _effectiveEncoding);
            NativeMethods.SendUnicodeText(encoded);
        }
    }

    private void UpdateImeOverlay()
    {
        string text = _engine.CurrentUnicodeWord;
        if (string.IsNullOrEmpty(text)) { HideImeOverlay(); return; }
        NativeMethods.TryGetCaretScreenPosition(out var pt);
        ImeCompositionUpdated?.Invoke(text, pt.X, pt.Y, true);
    }

    private void HideImeOverlay() => ImeCompositionUpdated?.Invoke(string.Empty, 0, 0, false);

    private bool IsActiveModifierSymbol(char ch)
    {
        var opt = new EngineOptions(
            _settings.InputMethod,
            _effectiveEncoding,
            _settings.ModernTonePlacement,
            _settings.FreeTonePlacement,
            _settings.SpellCheck,
            _settings.AutoCapitalizeSentence,
            _settings.CustomKeys,
            _settings.EnableBracketShortcut);
        return VietnameseEngine.IsModifierSymbolForOptions(ch, in opt);
    }

    private bool TryTranslateKeyFast(uint vkCode, uint scanCode, bool shift, out char ch)
    {
        ch = '\0';
        bool caps = (NativeMethods.GetKeyState(0x14) & 0x0001) != 0;

        if (_cachedIsStandardLatinLayout)
        {
            if (vkCode >= 0x41 && vkCode <= 0x5A)
            {
                bool upper = shift ^ caps;
                ch = (char)(upper ? vkCode : vkCode + 32);
                return true;
            }
            if (!shift && vkCode >= 0x30 && vkCode <= 0x39)
            {
                ch = (char)vkCode;
                return true;
            }
            if (!shift && vkCode == 0xDB) { ch = '['; return true; }
            if (!shift && vkCode == 0xDD) { ch = ']'; return true; }
        }

        Array.Clear(_keyStateBuf, 0, 256);
        if (shift) _keyStateBuf[0x10] = 0x80;
        if (caps) _keyStateBuf[0x14] = 0x01;

        _unicodeScratch.Clear();
        IntPtr hkl = _cachedHkl != IntPtr.Zero ? _cachedHkl : NativeMethods.GetKeyboardLayout(0);
        int rc = NativeMethods.ToUnicodeEx(vkCode, scanCode, _keyStateBuf, _unicodeScratch, _unicodeScratch.Capacity, 4, hkl);
        if (rc == 1 && _unicodeScratch.Length > 0)
        {
            ch = _unicodeScratch[0];
            return true;
        }

        if (_settings.AllowTypingWithOtherLayouts)
        {
            if (vkCode >= 0x41 && vkCode <= 0x5A)
            {
                bool upper = shift ^ caps;
                ch = (char)(upper ? vkCode : vkCode + 32);
                return true;
            }
            if (!shift && vkCode >= 0x30 && vkCode <= 0x39)
            {
                ch = (char)vkCode;
                return true;
            }
            if (!shift && vkCode == 0xDB) { ch = '['; return true; }
            if (!shift && vkCode == 0xDD) { ch = ']'; return true; }
        }
        return false;
    }

    private bool MatchesPeakModifiers(HotkeyBinding hk) =>
        hk.Ctrl == _peakCtrl && hk.Shift == _peakShift && hk.Alt == _peakAlt && hk.Win == _peakWin;

    private static bool MatchesModifiers(HotkeyBinding hk, bool ctrl, bool shift, bool alt, bool win) =>
        hk.Ctrl == ctrl && hk.Shift == shift && hk.Alt == alt && hk.Win == win;

    private void ResetChordState()
    {
        _chordInProgress = false;
        _chordInvalidatedByNonModifier = false;
        _peakCtrl = _peakShift = _peakAlt = _peakWin = false;
    }

    private bool CanFireHotkey()
    {
        long now = Environment.TickCount64;
        if (now - _lastHotkeyTick < 75) return false;
        _lastHotkeyTick = now;
        return true;
    }

    public void Dispose()
    {
        Stop();
        _clipboardSemaphore.Dispose();
    }

    private bool IsPasswordFieldFocusedCached()
    {
        IntPtr fg = _activeHwnd;
        if (fg == IntPtr.Zero) return false;

        IntPtr curFocus = NativeMethods.GetFocusedChildOrRootHwnd(fg);
        if (curFocus == IntPtr.Zero || curFocus == fg)
        {
            _cachedPwdHwnd = curFocus;
            _cachedIsPassword = false;
            _lastPwdCheckTick = Environment.TickCount64;
            return false;
        }

        long now = Environment.TickCount64;
        if (curFocus == _cachedPwdHwnd && (now - _lastPwdCheckTick) < 500)
            return _cachedIsPassword;

        _lastPwdCheckTick = now;
        bool isPwd = NativeMethods.IsFocusedHwndWin32PasswordControl(curFocus);
        _cachedPwdHwnd = curFocus;
        _cachedIsPassword = isPwd;
        return isPwd;
    }

    private void AppendToEnglishBuffer(char ch)
    {
        if (_englishBuffer.Length >= 160) _englishBuffer.Remove(0, 40);
        _englishBuffer.Append(ch);
    }

    private void AppendToRecentTyped(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        if (_recentTypedBuffer.Length + text.Length > 140)
            _recentTypedBuffer.Remove(0, Math.Min(_recentTypedBuffer.Length, 50));
        _recentTypedBuffer.Append(text);
    }

    private void AppendMacroTokens(char rawCh, string screenStr)
    {
        if (_macroTokenRaw.Length >= 64) _macroTokenRaw.Remove(0, 16);
        _macroTokenRaw.Append(rawCh);
        if (_macroTokenScreen.Length + screenStr.Length > 64)
            _macroTokenScreen.Remove(0, Math.Min(_macroTokenScreen.Length, 16));
        _macroTokenScreen.Append(screenStr);
    }

    private void ReplaceMacroScreenSuffix(string prevUniWord, string newUniWord, char rawCh)
    {
        if (_macroTokenRaw.Length >= 64) _macroTokenRaw.Remove(0, 16);
        _macroTokenRaw.Append(rawCh);

        if (!string.IsNullOrEmpty(prevUniWord) && _macroTokenScreen.Length >= prevUniWord.Length)
            _macroTokenScreen.Length -= prevUniWord.Length;
        else if (string.IsNullOrEmpty(prevUniWord))
        { /* nothing to remove */ }
        else
            _macroTokenScreen.Clear();

        _macroTokenScreen.Append(newUniWord);
    }

    private bool TryLookupSmartMacroLocked(out string expanded, out string screenToken)
    {
        expanded = string.Empty;
        screenToken = string.Empty;

        if (_engine.HasActiveWord)
        {
            string rawW = _engine.CurrentRawWord;
            string uniW = _engine.CurrentUnicodeWord;
            if (!string.IsNullOrEmpty(rawW) && MacroEngine.TryMatch(rawW, _settings, out expanded))
            {
                screenToken = _effectiveVietnamese ? uniW : rawW;
                return true;
            }
            if (!string.IsNullOrEmpty(uniW) && MacroEngine.TryMatch(uniW, _settings, out expanded))
            {
                screenToken = uniW;
                return true;
            }
        }

        if (_macroTokenRaw.Length > 0)
        {
            string fullRaw = _macroTokenRaw.ToString();
            string fullScr = _macroTokenScreen.ToString();
            if (MacroEngine.TryMatch(fullRaw, _settings, out expanded))
            {
                screenToken = fullScr;
                return true;
            }
            if (!string.Equals(fullScr, fullRaw, StringComparison.Ordinal) &&
                MacroEngine.TryMatch(fullScr, _settings, out expanded))
            {
                screenToken = fullScr;
                return true;
            }

            // Also match macros preceded by opening punctuation: "(ko ", "\"m2 ", "[k/c "
            int lead = 0;
            while (lead < fullRaw.Length && lead < fullScr.Length &&
                   fullRaw[lead] == fullScr[lead] &&
                   fullRaw[lead] is '(' or '[' or '{' or '"' or '\'' or '<')
            {
                lead++;
            }
            if (lead > 0 && lead < fullRaw.Length)
            {
                string subRaw = fullRaw.Substring(lead);
                string subScr = fullScr.Substring(lead);
                if (MacroEngine.TryMatch(subRaw, _settings, out expanded) ||
                    (!string.Equals(subScr, subRaw, StringComparison.Ordinal) && MacroEngine.TryMatch(subScr, _settings, out expanded)))
                {
                    screenToken = subScr;
                    return true;
                }
            }
        }
        return false;
    }

    private void ToggleVietnameseWithEvRestore()
    {
        bool wasEnglish = !_effectiveVietnamese;
        string savedEng = string.Empty;
        if (wasEnglish && _settings.RestoreOnEvSwitch && !(_settings.DisableInPasswordFields && IsPasswordFieldFocusedCached()))
        {
            lock (_engineLock) { savedEng = _englishBuffer.ToString(); _englishBuffer.Clear(); }
        }
        SetVietnameseEnabled(wasEnglish);
        if (!wasEnglish || string.IsNullOrWhiteSpace(savedEng)) return;

        var opt = new EngineOptions(_settings.InputMethod, _effectiveEncoding, _settings.ModernTonePlacement,
            _settings.FreeTonePlacement, _settings.SpellCheck, _settings.AutoCapitalizeSentence, _settings.CustomKeys,
            _settings.EnableBracketShortcut);

        if (_settings.EvRestoreMode == EvRestoreMode.Word)
        {
            int end = savedEng.Length;
            while (end > 0 && savedEng[end - 1] is ' ' or '.' or ',' or '!' or '?') end--;
            int start = end;
            while (start > 0 && !char.IsWhiteSpace(savedEng[start - 1])) start--;
            if (start < end)
            {
                string rawSlice = savedEng.Substring(start);
                string restored = VietnameseEngine.ReplayRawSentence(rawSlice, in opt, _settings.RestoreWrongSpelling, _settings.RestoreExceptions);
                if (!string.Equals(rawSlice, restored, StringComparison.Ordinal))
                {
                    string encoded = _effectiveEncoding == CharacterEncodingType.Unicode ? restored : EncodingConverter.FromUnicode(restored, _effectiveEncoding);
                    InjectReplacement(rawSlice.Length, encoded);
                    lock (_engineLock) { AppendToRecentTyped(restored); EvaluatePhraseSuggestionLocked(); }
                }
            }
        }
        else
        {
            string rawSent = savedEng.TrimStart();
            if (!string.IsNullOrEmpty(rawSent))
            {
                string restored = VietnameseEngine.ReplayRawSentence(rawSent, in opt, _settings.RestoreWrongSpelling, _settings.RestoreExceptions);
                if (!string.Equals(rawSent, restored, StringComparison.Ordinal))
                    SentenceRestoreRequested?.Invoke(rawSent, restored, _effectiveEncoding);
            }
        }
    }

    public void ApplyConfirmedSentenceRestore(string rawSentence, string restoredSentence, CharacterEncodingType encoding)
    {
        string encoded = encoding == CharacterEncodingType.Unicode ? restoredSentence : EncodingConverter.FromUnicode(restoredSentence, encoding);
        InjectReplacement(rawSentence.Length, encoded);
    }

    private void EvaluatePhraseSuggestionLocked()
    {
        _activePhraseMatch = null;
        int myGen = Interlocked.Increment(ref _spellProbeGen);

        bool allowOverlay = _settings.SpellUnderlineEnabled &&
                            (!CadFontEngine.IsWordOrExcel(_activeProcessName) || _settings.SpellUnderlineInOffice);

        if (_settings.PhraseCheckEnabled && _recentTypedBuffer.Length >= 4 &&
            PhraseDictionaryEngine.TryFindAtEnd(_recentTypedBuffer.ToString(), out var match))
        {
            _activePhraseMatch = match;
            if (!allowOverlay)
            {
                HideSpellOverlayOffThreadIfVisible();
                return;
            }
            string hint = $"{_settings.PhraseFixHotkey.ToDisplayString()} → {match.Replacement}";
            ThreadPool.UnsafeQueueUserWorkItem(_ =>
            {
                if (Volatile.Read(ref _spellProbeGen) != myGen) return;
                if (NativeMethods.TryGetCaretScreenPosition(out var pt, allowWindowFallback: true) &&
                    Volatile.Read(ref _spellProbeGen) == myGen)
                {
                    _spellOverlayVisible = true;
                    SpellOverlayUpdated?.Invoke(hint, true, pt.X, pt.Y, true);
                }
            }, null);
            return;
        }

        if (allowOverlay && _settings.SpellCheck && _effectiveVietnamese && _engine.HasActiveWord)
        {
            string curUni = _engine.CurrentUnicodeWord;
            string curRaw = _engine.CurrentRawWord;
            if (curUni.Length >= 2 && !_engine.IsCurrentWordValidVietnamese() &&
                !VietnameseEngine.IsInRestoreExceptions(curRaw, _settings.RestoreExceptions))
            {
                string wordHint = $"Chính tả: \"{curUni}\"";
                ThreadPool.UnsafeQueueUserWorkItem(_ =>
                {
                    if (Volatile.Read(ref _spellProbeGen) != myGen) return;
                    if (NativeMethods.TryGetCaretScreenPosition(out var pt, allowWindowFallback: false) &&
                        Volatile.Read(ref _spellProbeGen) == myGen)
                    {
                        _spellOverlayVisible = true;
                        SpellOverlayUpdated?.Invoke(wordHint, false, pt.X, pt.Y, true);
                    }
                }, null);
                return;
            }
        }

        HideSpellOverlayOffThreadIfVisible();
    }

    private bool TryApplyActivePhraseFix()
    {
        lock (_engineLock)
        {
            if (!_activePhraseMatch.HasValue) return false;
            var m = _activePhraseMatch.Value;
            _activePhraseMatch = null;
            Interlocked.Increment(ref _spellProbeGen);
            HideSpellOverlayOffThreadIfVisible();

            int uniDeleteLen = m.Length + m.TrailingChars;
            if (_recentTypedBuffer.Length < uniDeleteLen) return false;

            string oldSliceUni = _recentTypedBuffer.ToString(_recentTypedBuffer.Length - uniDeleteLen, uniDeleteLen);
            string trailingStr = m.TrailingChars > 0
                ? _recentTypedBuffer.ToString(_recentTypedBuffer.Length - m.TrailingChars, m.TrailingChars)
                : string.Empty;

            int screenBackspaces = _effectiveEncoding == CharacterEncodingType.Unicode
                ? oldSliceUni.Length
                : EncodingConverter.FromUnicode(oldSliceUni, _effectiveEncoding).Length;
            string encodedNew = _effectiveEncoding == CharacterEncodingType.Unicode
                ? (m.Replacement + trailingStr)
                : EncodingConverter.FromUnicode(m.Replacement + trailingStr, _effectiveEncoding);

            InjectReplacement(screenBackspaces, encodedNew);

            _recentTypedBuffer.Length -= uniDeleteLen;
            _recentTypedBuffer.Append(m.Replacement).Append(trailingStr);
            return true;
        }
    }

    public void InjectRemoteText(string text, bool useClipboard)
    {
        if (string.IsNullOrEmpty(text)) return;
        string encoded = _effectiveEncoding == CharacterEncodingType.Unicode ? text : EncodingConverter.FromUnicode(text, _effectiveEncoding);
        if (useClipboard) SendViaClipboardSerialized(0, encoded);
        else NativeMethods.SendUnicodeText(encoded);
    }
}
