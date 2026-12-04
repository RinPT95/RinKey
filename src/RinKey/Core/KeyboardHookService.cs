using System;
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

    private long _caretProbeGen;
    private volatile string? _pendingRehydratedWord;
    private long _pendingRehydratedGen = -1;
    private long _windowRefreshGen;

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
    private IntPtr _rawInputSinkHwnd = IntPtr.Zero;

    private Timer? _cadFontPollTimer;
    private volatile bool _isActiveWindowCad;
    private volatile bool _cadTimerActive;
    private IntPtr _activeHwnd = IntPtr.Zero;

    private volatile string _activeProcessName = string.Empty;
    private volatile string _activeWindowTitle = string.Empty;
    private volatile string _activeWindowClass = string.Empty;
    private IntPtr _cachedHkl = IntPtr.Zero;
    private volatile bool _cachedIsStandardLatinLayout = true;
    private volatile InjectionStrategy _cachedStrategy = InjectionStrategy.FastDiffUnicode;
    private volatile bool _cachedAllowAutocompleteClear;
    private volatile bool _cadPreferClipboard;
    private volatile string _cadStatusSummary = "Đang chờ tiến trình AutoCAD / MicroStation...";

    private volatile CharacterEncodingType _effectiveEncoding;
    private volatile EngineMechanism _effectiveMechanism;
    private volatile bool _effectiveVietnamese;
    private volatile bool _isCurrentAppExcluded;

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
    public event Action<string, int, int, bool>? ImeCompositionUpdated;
    public event Action<int>? OpenSettingsTabRequested;
    public event Action? ClipboardConvertRequested;
    public event Action? MacroToggleRequested;
    public event Action? SpecialAppsToggleRequested;
    public event Action? EngineResetCompleted;

    public bool IsHookActive => _kbdHookId != IntPtr.Zero && _isRunning;
    public bool IsUsingRawMouseInput => _usingRawMouseInput;
    public bool IsEffectiveVietnamese => _effectiveVietnamese;
    public CharacterEncodingType EffectiveEncoding => _effectiveEncoding;
    public EngineMechanism EffectiveMechanism => _effectiveMechanism;
    public string ActiveProcessName => _activeProcessName;
    public bool IsActiveWindowCad => _isActiveWindowCad;
    public string CadStatusSummary => _cadStatusSummary;

    public KeyboardHookService(AppSettings settings)
    {
        _settings = settings;
        _effectiveVietnamese = settings.VietnameseEnabled;
        _effectiveEncoding = settings.Encoding;
        _effectiveMechanism = settings.Mechanism;
        MacroEngine.InvalidateCache(settings);
    }

    public void Start()
    {
        lock (_lifecycleLock)
        {
            if (_isRunning) return;
            _isRunning = true;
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
            // Dormant by default (0.00% idle CPU!) — wakes ONLY while an AutoCAD / MicroStation window is active!
            _cadTimerActive = false;
            _cadFontPollTimer = new Timer(_ => PollActiveCadFontBackground(), null, Timeout.Infinite, Timeout.Infinite);
            ScheduleRefreshActiveWindow(NativeMethods.GetForegroundWindow());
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

        _kbdHookId = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _kbdProc, hMod, 0);
        _winEventHookId = NativeMethods.SetWinEventHook(
            NativeMethods.EVENT_SYSTEM_FOREGROUND,
            NativeMethods.EVENT_SYSTEM_FOREGROUND,
            IntPtr.Zero,
            _winEventProc,
            0, 0,
            NativeMethods.WINEVENT_OUTOFCONTEXT);

        // ZERO-LAG MOUSE MONITORING: Register Asynchronous Raw Input Sink (WM_INPUT) instead of blocking WH_MOUSE_LL!
        _usingRawMouseInput = TryRegisterRawMouseSink(hMod);
        if (!_usingRawMouseInput)
        {
            _mouseHookId = NativeMethods.SetWindowsHookEx(NativeMethods.WH_MOUSE_LL, _mouseProc, hMod, 0);
        }

        _hookReadyEvent?.Set();

        while (NativeMethods.GetMessage(out var msg, IntPtr.Zero, 0, 0) > 0)
        {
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
        if (_rawInputSinkHwnd != IntPtr.Zero)
        {
            NativeMethods.DestroyWindow(_rawInputSinkHwnd);
            _rawInputSinkHwnd = IntPtr.Zero;
        }
        _usingRawMouseInput = false;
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

    private void HandleRawMouseInput(IntPtr hRawInput)
    {
        uint size = NativeMethods.RawInputMouseStructSize;
        uint res = NativeMethods.GetRawInputData(
            hRawInput, NativeMethods.RID_INPUT, out var raw, ref size, NativeMethods.RawInputHeaderSize);

        if (res == uint.MaxValue || raw.header.dwType != NativeMethods.RIM_TYPEMOUSE) return;

        ushort btnFlags = raw.mouse.usButtonFlags;
        if (btnFlags == 0) return;

        if ((btnFlags & (NativeMethods.RI_MOUSE_LEFT_BUTTON_DOWN | NativeMethods.RI_MOUSE_RIGHT_BUTTON_DOWN)) != 0)
        {
            lock (_engineLock)
            {
                if (_imeComposing) CommitImeCompositionIfNeeded();
                if (_engine.HasActiveWord) _engine.ResetWord(resetAutoCap: true);
                ClearHistoryAndPendingProbe();
            }
        }
        else if ((btnFlags & NativeMethods.RI_MOUSE_LEFT_BUTTON_UP) != 0 &&
                 _settings.RetroactiveAccenting && _effectiveVietnamese)
        {
            ScheduleCaretWordProbe(delayMs: 55);
        }
    }

    public void Stop()
    {
        lock (_lifecycleLock)
        {
            if (!_isRunning) return;
            _isRunning = false;

            CommitImeCompositionIfNeeded();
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

        string proc = _activeProcessName;
        // Offload lock acquisition, disk save, sound playback, and UI event dispatch off the hook thread!
        ThreadPool.UnsafeQueueUserWorkItem(_ =>
        {
            if (rememberForApp && _settings.AutoRememberPerAppState && !string.IsNullOrEmpty(proc))
            {
                lock (SettingsService.StateSyncRoot)
                {
                    _settings.RememberedAppStates[proc] = enabled;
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
        MacroEngine.InvalidateCache(_settings);
        ScheduleRefreshActiveWindow(NativeMethods.GetForegroundWindow());
    }

    private void ClearHistoryAndPendingProbe()
    {
        _wordHistory.Clear();
        Interlocked.Increment(ref _caretProbeGen);
        _pendingRehydratedWord = null;
        Interlocked.Exchange(ref _pendingRehydratedGen, -1);
    }

    private void ScheduleCaretWordProbe(int delayMs)
    {
        if (!_settings.RetroactiveAccenting || !_effectiveVietnamese) return;
        if (_cachedStrategy == InjectionStrategy.GameModeSafe) return;

        long gen = Interlocked.Increment(ref _caretProbeGen);
        _pendingRehydratedWord = null;
        IntPtr targetHwnd = _activeHwnd != IntPtr.Zero ? _activeHwnd : NativeMethods.GetForegroundWindow();
        CharacterEncodingType activeEnc = _effectiveEncoding;

        Task.Run(async () =>
        {
            if (delayMs > 0) await Task.Delay(delayMs);
            if (Interlocked.Read(ref _caretProbeGen) != gen) return;

            string? rawWord = CaretWordReader.ReadWordImmediatelyBeforeCaret(targetHwnd);
            if (string.IsNullOrEmpty(rawWord)) return;
            if (Interlocked.Read(ref _caretProbeGen) != gen) return;

            string uniWord = activeEnc == CharacterEncodingType.Unicode
                ? rawWord
                : EncodingConverter.ToUnicode(rawWord, activeEnc);

            if (string.IsNullOrEmpty(uniWord)) return;

            _pendingRehydratedWord = uniWord;
            Interlocked.Exchange(ref _pendingRehydratedGen, gen);
        });
    }

    private bool TryConsumePendingRehydratedWord()
    {
        if (!_settings.RetroactiveAccenting || _engine.HasActiveWord) return false;
        long currentGen = Interlocked.Read(ref _caretProbeGen);
        long pendingGen = Interlocked.Read(ref _pendingRehydratedGen);
        string? word = _pendingRehydratedWord;

        if (pendingGen == currentGen && !string.IsNullOrEmpty(word))
        {
            _pendingRehydratedWord = null;
            Interlocked.Exchange(ref _pendingRehydratedGen, -1);
            _engine.LoadExistingWord(word);
            return true;
        }
        return false;
    }

    private void PollActiveCadFontBackground()
    {
        if (!_isActiveWindowCad || !_settings.Cad.Enabled || _activeHwnd == IntPtr.Zero)
        {
            UpdateCadPollTimerState(false);
            return;
        }

        try
        {
            var det = CadFontEngine.DetectForWindow(_activeHwnd, _activeProcessName, _settings.Cad);
            if (!det.IsCadProcess) return;

            bool changed = det.ResolvedEncoding != _effectiveEncoding ||
                           det.PreferClipboardPaste != _cadPreferClipboard ||
                           det.StatusSummary != _cadStatusSummary;

            if (changed)
            {
                _effectiveEncoding = det.ResolvedEncoding;
                _cadPreferClipboard = det.PreferClipboardPaste;
                _cadStatusSummary = det.StatusSummary;
                _cachedStrategy = (_cadPreferClipboard || _settings.Cad.AlwaysUseClipboardAllApps)
                    ? InjectionStrategy.ClipboardAtomic
                    : CompatibilityEngine.ResolveStrategy(_activeProcessName, _activeWindowTitle, _activeWindowClass, _settings);

                CadStatusChanged?.Invoke(_cadStatusSummary, true);
                ActiveAppChanged?.Invoke(_activeProcessName, _effectiveVietnamese, _effectiveEncoding, _effectiveMechanism);
            }
        }
        catch { }
    }

    private void ForegroundWindowChangedCallback(IntPtr hWinEventHook, uint eventType, IntPtr hwnd,
        int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
    {
        lock (_engineLock)
        {
            if (_imeComposing) CommitImeCompositionIfNeeded();
            if (_engine.HasActiveWord) _engine.ResetWord(resetAutoCap: true);
            ClearHistoryAndPendingProbe();
        }
        ScheduleRefreshActiveWindow(hwnd);
    }

    private void ScheduleRefreshActiveWindow(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;
        long gen = Interlocked.Increment(ref _windowRefreshGen);
        Task.Run(() =>
        {
            if (Interlocked.Read(ref _windowRefreshGen) != gen) return;
            RefreshActiveWindowWorker(hwnd);
        });
    }

    private void RefreshActiveWindowWorker(IntPtr hwnd)
    {
        try
        {
            if (hwnd == IntPtr.Zero) return;
            _activeHwnd = hwnd;

            uint tid = NativeMethods.GetWindowThreadProcessId(hwnd, out _);
            _cachedHkl = NativeMethods.GetKeyboardLayout(tid);
            int langId = (int)((long)_cachedHkl & 0xFFFF);
            _cachedIsStandardLatinLayout = langId is 0x0409 or 0x0809 or 0x042A;

            string proc = NativeMethods.GetProcessNameFromWindow(hwnd);
            string title = NativeMethods.GetWindowTitle(hwnd);
            string cls = NativeMethods.GetWindowClass(hwnd);
            if (string.IsNullOrEmpty(proc)) return;

            _activeProcessName = proc;
            _activeWindowTitle = title;
            _activeWindowClass = cls;
            _isCurrentAppExcluded = false;
            var newEncoding = _settings.Encoding;
            var newMechanism = _settings.Mechanism;
            bool desiredV = _settings.VietnameseEnabled;

            if (_settings.UseImeForMetroApps && CompatibilityEngine.IsMetroApp(proc, cls))
                newMechanism = EngineMechanism.Ime;
            if (_settings.UseImeForBrowsers && CompatibilityEngine.IsBrowser(proc))
                newMechanism = EngineMechanism.Ime;

            var cadDet = CadFontEngine.DetectForWindow(hwnd, proc, _settings.Cad);
            _isActiveWindowCad = cadDet.IsCadProcess;
            _cadPreferClipboard = cadDet.PreferClipboardPaste;
            _cadStatusSummary = cadDet.StatusSummary;

            if (cadDet.IsCadProcess)
            {
                newEncoding = cadDet.ResolvedEncoding;
                newMechanism = EngineMechanism.Hook;
            }

            if (_settings.SpecialAppRulesEnabled)
            {
                AppRule[] rulesSnapshot;
                lock (SettingsService.StateSyncRoot) { rulesSnapshot = _settings.AppRules.ToArray(); }
                for (int i = 0; i < rulesSnapshot.Length; i++)
                {
                    var rule = rulesSnapshot[i];
                    if (!rule.Enabled) continue;
                    if (!rule.ProcessName.Equals(proc, StringComparison.OrdinalIgnoreCase)) continue;
                    if (!string.IsNullOrWhiteSpace(rule.WindowTitleFilter) &&
                        !title.Contains(rule.WindowTitleFilter, StringComparison.OrdinalIgnoreCase)) continue;

                    switch (rule.Action)
                    {
                        case AppRuleAction.ExcludeVietnamese:
                            _isCurrentAppExcluded = true;
                            desiredV = false;
                            break;
                        case AppRuleAction.ForceEnglish:
                            desiredV = false;
                            break;
                        case AppRuleAction.ForceVietnamese:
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
                    }
                }
            }

            if (!_isCurrentAppExcluded && _settings.AutoRememberPerAppState)
            {
                bool found;
                bool rememberedV;
                lock (SettingsService.StateSyncRoot)
                {
                    found = _settings.RememberedAppStates.TryGetValue(proc, out rememberedV);
                }
                if (found) desiredV = rememberedV;
            }

            if (proc.Equals("RinKey.exe", StringComparison.OrdinalIgnoreCase))
            {
                newEncoding = CharacterEncodingType.Unicode;
                newMechanism = EngineMechanism.Hook;
                _isCurrentAppExcluded = false;
                _isActiveWindowCad = false;
                _cadPreferClipboard = false;
            }

            _effectiveEncoding = newEncoding;
            _effectiveMechanism = newMechanism;

            var resolvedStrategy = (_cadPreferClipboard || _settings.Cad.AlwaysUseClipboardAllApps)
                ? InjectionStrategy.ClipboardAtomic
                : CompatibilityEngine.ResolveStrategy(proc, title, cls, _settings);

            _cachedStrategy = resolvedStrategy;
            _cachedAllowAutocompleteClear =
                (resolvedStrategy is InjectionStrategy.BrowserAddressBarSafe or InjectionStrategy.SpreadsheetCellSafe) &&
                (cls.Contains("Chrome_WidgetWin", StringComparison.OrdinalIgnoreCase) ||
                 cls.Contains("MozillaWindowClass", StringComparison.OrdinalIgnoreCase) ||
                 cls.StartsWith("XLMAIN", StringComparison.OrdinalIgnoreCase) ||
                 cls.StartsWith("EXCEL", StringComparison.OrdinalIgnoreCase));

            // Activate background CAD polling ONLY when AutoCAD / MicroStation is actually active!
            UpdateCadPollTimerState(_isActiveWindowCad && _settings.Cad.Enabled);

            if (_effectiveVietnamese != desiredV)
            {
                _effectiveVietnamese = desiredV;
                VietnameseStateChanged?.Invoke(_effectiveVietnamese);
            }

            CadStatusChanged?.Invoke(_cadStatusSummary, _isActiveWindowCad);
            ActiveAppChanged?.Invoke(proc, _effectiveVietnamese, newEncoding, newMechanism);
        }
        catch { }
    }

    private IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            int msg = unchecked((int)(long)wParam);
            if (msg == NativeMethods.WM_LBUTTONDOWN || msg == NativeMethods.WM_RBUTTONDOWN)
            {
                lock (_engineLock)
                {
                    if (_imeComposing) CommitImeCompositionIfNeeded();
                    if (_engine.HasActiveWord) _engine.ResetWord(resetAutoCap: true);
                    ClearHistoryAndPendingProbe();
                }
            }
            else if (msg == NativeMethods.WM_LBUTTONUP && _settings.RetroactiveAccenting && _effectiveVietnamese)
            {
                ScheduleCaretWordProbe(delayMs: 55);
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

            int msg = unchecked((int)(long)wParam);
            bool isKeyDown = msg == NativeMethods.WM_KEYDOWN || msg == NativeMethods.WM_SYSKEYDOWN;
            bool isKeyUp = msg == NativeMethods.WM_KEYUP || msg == NativeMethods.WM_SYSKEYUP;

            uint vkCode = (uint)Marshal.ReadInt32(lParam, 0);
            int vk = (int)vkCode;
            bool isModifierKey = vk is 0x10 or 0x11 or 0x12 or 0xA0 or 0xA1 or 0xA2 or 0xA3 or 0xA4 or 0xA5 or 0x5B or 0x5C;

            // ULTRA-FAST EXIT (~5ns, ZERO syscalls): Ignore key-up of all normal non-modifier keys immediately!
            if (!isKeyDown && !isModifierKey)
                return NativeMethods.CallNextHookEx(_kbdHookId, nCode, wParam, lParam);

            bool ctrl = (NativeMethods.GetAsyncKeyState(0x11) & 0x8000) != 0 || (isKeyDown && vk is 0x11 or 0xA2 or 0xA3);
            bool shift = (NativeMethods.GetAsyncKeyState(0x10) & 0x8000) != 0 || (isKeyDown && vk is 0x10 or 0xA0 or 0xA1);
            bool alt = (NativeMethods.GetAsyncKeyState(0x12) & 0x8000) != 0 || (isKeyDown && vk is 0x12 or 0xA4 or 0xA5);
            bool win = (NativeMethods.GetAsyncKeyState(0x5B) & 0x8000) != 0 ||
                       (NativeMethods.GetAsyncKeyState(0x5C) & 0x8000) != 0 ||
                       (isKeyDown && vk is 0x5B or 0x5C);

            // 1. Peak Modifier-Only Chord Tracker (protected against firing inside Excluded Games like PUBG/CS2!)
            if (isKeyDown)
            {
                if (isModifierKey)
                {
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
                    if (!_chordInvalidatedByNonModifier && !_isCurrentAppExcluded && CanFireHotkey())
                    {
                        if (_settings.ToggleEvHotkey.VirtualKey == 0 && _settings.ToggleEvHotkey.HasAnyModifier &&
                            MatchesPeakModifiers(_settings.ToggleEvHotkey))
                        {
                            SetVietnameseEnabled(!_effectiveVietnamese);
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

            // 2. Fast-path for Modifier Shortcuts (Ctrl+Z, Alt+Z, F1..F12)
            if (ctrl || alt || win)
            {
                if (ctrl && shift && alt && win)
                {
                    if (vk == 0x70) { if (CanFireHotkey()) SetVietnameseEnabled(true); return (IntPtr)1; }
                    if (vk == 0x71) { if (CanFireHotkey()) SetVietnameseEnabled(false); return (IntPtr)1; }
                }

                if (!_isCurrentAppExcluded && _settings.ToggleEvHotkey.VirtualKey == vk &&
                    MatchesModifiers(_settings.ToggleEvHotkey, ctrl, shift, alt, win))
                {
                    if (CanFireHotkey()) SetVietnameseEnabled(!_effectiveVietnamese);
                    return (IntPtr)1;
                }
                if (_settings.ToggleMechanismHotkey.VirtualKey == vk && MatchesModifiers(_settings.ToggleMechanismHotkey, ctrl, shift, alt, win))
                {
                    if (CanFireHotkey()) ToggleMechanism();
                    return (IntPtr)1;
                }
                if (_settings.RestoreWordHotkey.VirtualKey == vk && MatchesModifiers(_settings.RestoreWordHotkey, ctrl, shift, alt, win))
                {
                    lock (_engineLock)
                    {
                        if (_engine.HasActiveWord && CanFireHotkey())
                        {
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
                        return (IntPtr)1;
                }

                lock (_engineLock)
                {
                    if (_imeComposing) CommitImeCompositionIfNeeded();
                    if (_engine.HasActiveWord) _engine.ResetWord(resetAutoCap: true);
                    ClearHistoryAndPendingProbe();
                }
                return NativeMethods.CallNextHookEx(_kbdHookId, nCode, wParam, lParam);
            }

            // 2b. Numpad digits/operators (0x60..0x6F): ALWAYS literal numbers (never trigger VNI tones!)
            if (vk >= 0x60 && vk <= 0x6F)
            {
                lock (_engineLock)
                {
                    if (_imeComposing) CommitImeCompositionIfNeeded();
                    if (_engine.HasActiveWord) _engine.ResetWord(resetAutoCap: true);
                    ClearHistoryAndPendingProbe();
                }
                return NativeMethods.CallNextHookEx(_kbdHookId, nCode, wParam, lParam);
            }

            // 3. Navigation keys
            if (vk is 0x25 or 0x26 or 0x27 or 0x28 or 0x23 or 0x24 or 0x21 or 0x22 or 0x1B or 0x2E)
            {
                lock (_engineLock)
                {
                    if (_imeComposing) CommitImeCompositionIfNeeded();
                    if (_engine.HasActiveWord) _engine.ResetWord(resetAutoCap: true);
                    ClearHistoryAndPendingProbe();
                }
                if (vk is 0x25 or 0x26 or 0x27 or 0x28 or 0x23 or 0x24 or 0x2E)
                    ScheduleCaretWordProbe(delayMs: 55);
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
                    else if (_settings.RetroactiveAccenting && _wordHistory.Count > 0)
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
                }
                return NativeMethods.CallNextHookEx(_kbdHookId, nCode, wParam, lParam);
            }

            bool allowMacrosHere = _settings.MacroEnabled &&
                                   (_effectiveVietnamese || _settings.AllowMacroWhenVietnameseOff);

            if (!_effectiveVietnamese && !allowMacrosHere)
                return NativeMethods.CallNextHookEx(_kbdHookId, nCode, wParam, lParam);

            // 5. Word boundaries: Space, Tab, Enter
            if (vk is 0x20 or 0x09 or 0x0D)
            {
                bool handledBoundary;
                lock (_engineLock)
                {
                    Interlocked.Increment(ref _caretProbeGen);
                    _pendingRehydratedWord = null;
                    handledBoundary = HandleWordBoundary(vk, allowMacrosHere);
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
                    _pendingRehydratedWord = null;
                    if (allowMacrosHere && _engine.HasActiveWord) TryExpandMacroOnPunctuation(ch);
                    if (_imeComposing) CommitImeCompositionIfNeeded();
                    if (_engine.HasActiveWord) _engine.ResetWord();
                    _wordHistory.Clear();
                    _engine.NotifySentenceBoundary(ch);
                    return NativeMethods.CallNextHookEx(_kbdHookId, nCode, wParam, lParam);
                }

                if (!_effectiveVietnamese)
                {
                    Interlocked.Increment(ref _caretProbeGen);
                    if (allowMacrosHere) _engine.AppendRawForMacro(ch);
                    return NativeMethods.CallNextHookEx(_kbdHookId, nCode, wParam, lParam);
                }

                // 6. Retroactive Rehydration + Zero-Allocation Vietnamese Engine
                TryConsumePendingRehydratedWord();
                Interlocked.Increment(ref _caretProbeGen);

                var opt = new EngineOptions(
                    _settings.InputMethod,
                    _effectiveEncoding,
                    _settings.ModernTonePlacement,
                    _settings.FreeTonePlacement,
                    _settings.SpellCheck,
                    _settings.AutoCapitalizeSentence,
                    _settings.CustomKeys);

                var res = _engine.ProcessChar(ch, in opt);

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
        if (!_engine.HasActiveWord)
        {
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
            if (vk == 0x0D) _engine.NotifySentenceBoundary('\n');
            return false;
        }

        string rawWord = _engine.CurrentRawWord;
        string uniWord = _engine.CurrentUnicodeWord;

        bool triggerMacro = allowMacrosHere && !string.IsNullOrEmpty(rawWord) &&
                            (vk == 0x20 ||
                             (vk == 0x09 && _settings.MacroTriggerOnTab) ||
                             (vk == 0x0D && _settings.MacroTriggerOnEnter));

        if (triggerMacro && (MacroEngine.TryMatch(rawWord, _settings, out string macroText) ||
                             MacroEngine.TryMatch(uniWord, _settings, out macroText)))
        {
            string encodedMacro = _effectiveEncoding == CharacterEncodingType.Unicode
                ? macroText
                : EncodingConverter.FromUnicode(macroText, _effectiveEncoding);
            string suffix = vk == 0x20 ? " " : string.Empty;

            if (_imeComposing)
            {
                _imeComposing = false;
                HideImeOverlay();
                NativeMethods.SendUnicodeText(encodedMacro + suffix);
            }
            else
            {
                string currentlyTyped = _effectiveVietnamese
                    ? (_effectiveEncoding == CharacterEncodingType.Unicode ? uniWord : EncodingConverter.FromUnicode(uniWord, _effectiveEncoding))
                    : rawWord;
                InjectReplacement(currentlyTyped.Length, encodedMacro + suffix);
            }

            _wordHistory.Clear();
            _engine.ResetWord();
            if (vk == 0x0D) _engine.NotifySentenceBoundary('\n');
            return true;
        }

        bool checkRestore = _effectiveVietnamese && _settings.SpellCheck && _settings.RestoreWrongSpelling &&
                            !_engine.IsRehydratedUnmodified &&
                            (vk == 0x20 || vk == 0x09 || (vk == 0x0D && _settings.RestoreOnEnter));

        if (checkRestore && !_engine.IsCurrentWordValidVietnamese())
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
            if (restore.Handled) InjectReplacement(restore.BackspaceCount, restore.ReplacementText);
            if (vk == 0x20) PushWordToHistory(rawWord, 1); else _wordHistory.Clear();
            _engine.ResetWord();
            if (vk == 0x0D) _engine.NotifySentenceBoundary('\n');
            return false;
        }

        if (_imeComposing)
        {
            CommitImeCompositionIfNeeded();
            if (vk == 0x20) PushWordToHistory(uniWord, 1); else _wordHistory.Clear();
            _engine.ResetWord();
            if (vk == 0x0D) _engine.NotifySentenceBoundary('\n');
            return false;
        }

        if (vk == 0x20) PushWordToHistory(uniWord, 1); else _wordHistory.Clear();
        _engine.ResetWord();
        if (vk == 0x0D) _engine.NotifySentenceBoundary('\n');
        return false;
    }

    private void TryExpandMacroOnPunctuation(char punct)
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
                    NativeMethods.SendUnicodeText(encoded);
                }
                else
                {
                    string typed = _effectiveVietnamese
                        ? (_effectiveEncoding == CharacterEncodingType.Unicode ? uni : EncodingConverter.FromUnicode(uni, _effectiveEncoding))
                        : raw;
                    InjectReplacement(typed.Length, encoded);
                }
            }
        }
    }

    private void InjectReplacement(int backspaces, string replacementText)
    {
        var strategy = _cachedStrategy;
        if (strategy == InjectionStrategy.ClipboardAtomic)
        {
            SendViaClipboardSerialized(backspaces, replacementText);
            return;
        }

        bool useScanCode = strategy == InjectionStrategy.GameModeSafe;
        bool clearAutocomplete = _cachedAllowAutocompleteClear && backspaces > 0;
        NativeMethods.SendAtomicReplacement(backspaces, replacementText, useScanCode, clearAutocomplete);
    }

    /// <summary>
    /// Flicker-free Serialized Clipboard Paste Engine: prepares Clipboard text FIRST (with retry),
    /// then sends Backspaces + Ctrl+V in ONE atomic SendInput batch (never double-backspaces on clipboard lock!).
    /// </summary>
    private void SendViaClipboardSerialized(int backspaces, string text)
    {
        int delayMs = Math.Clamp(_settings.Cad.ClipboardPasteDelayMs, 0, 120);
        int pending = Interlocked.Increment(ref _pendingClipboardOps);

        Application.Current?.Dispatcher.BeginInvoke(async () =>
        {
            await _clipboardSemaphore.WaitAsync();
            try
            {
                if (pending == 1 && _savedUserClipboard == null)
                {
                    try { _savedUserClipboard = Clipboard.ContainsText() ? Clipboard.GetText() : null; } catch { }
                }

                if (string.IsNullOrEmpty(text))
                {
                    if (backspaces > 0) NativeMethods.SendBackspaces(backspaces);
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
                        NativeMethods.SendAtomicReplacement(backspaces, text, false, false);
                    }
                    else
                    {
                        if (delayMs > 0) await Task.Delay(delayMs);
                        NativeMethods.SendAtomicBackspaceAndCtrlV(backspaces, includeCtrlV: true);
                    }
                }
            }
            finally
            {
                if (Interlocked.Decrement(ref _pendingClipboardOps) == 0 && _savedUserClipboard != null)
                {
                    string backup = _savedUserClipboard;
                    _savedUserClipboard = null;
                    _ = RestoreClipboardAfterSettleAsync(backup, Math.Max(45, delayMs + 35));
                }
                _clipboardSemaphore.Release();
            }
        });
    }

    private async Task RestoreClipboardAfterSettleAsync(string backup, int waitMs)
    {
        await Task.Delay(waitMs);
        if (Volatile.Read(ref _pendingClipboardOps) != 0) return;

        await _clipboardSemaphore.WaitAsync();
        try
        {
            if (Volatile.Read(ref _pendingClipboardOps) == 0)
            {
                try { Clipboard.SetText(backup); } catch { }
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
        if (_settings.InputMethod == InputMethodType.Viqr && ch is '\'' or '`' or '?' or '~' or '.' or '^' or '+' or '(')
            return true;
        if (_settings.InputMethod is InputMethodType.Telex or InputMethodType.TelexVni && ch is '[' or ']')
            return true;
        return false;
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

        if (_settings.AllowTypingWithOtherLayouts && vkCode >= 0x41 && vkCode <= 0x5A)
        {
            bool upper = shift ^ caps;
            ch = (char)(upper ? vkCode : vkCode + 32);
            return true;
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
}
