using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace RinKey.Interop;

public static class NativeMethods
{
    public const int WH_KEYBOARD_LL = 13;
    public const int WH_MOUSE_LL = 14;
    public const int WM_KEYDOWN = 0x0100;
    public const int WM_KEYUP = 0x0101;
    public const int WM_SYSKEYDOWN = 0x0104;
    public const int WM_SYSKEYUP = 0x0105;
    public const int WM_LBUTTONDOWN = 0x0201;
    public const int WM_LBUTTONUP = 0x0202;
    public const int WM_RBUTTONDOWN = 0x0204;

    public const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
    public const uint WINEVENT_OUTOFCONTEXT = 0x0000;

    public const uint INPUT_KEYBOARD = 1;
    public const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
    public const uint KEYEVENTF_KEYUP = 0x0002;
    public const uint KEYEVENTF_UNICODE = 0x0004;
    public const uint KEYEVENTF_SCANCODE = 0x0008;

    public const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    public const int DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1 = 19;
    public const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    public const int DWMWCP_ROUND = 2;

    // Signature placed in dwExtraInfo so RinKey ignores ONLY its own injected events,
    // allowing Windows On-Screen Keyboard (OSK) and accessibility tools to work seamlessly!
    public static readonly IntPtr RINKEY_INJECTED_SIGNATURE = new IntPtr(0x52494E4B); // "RINK"

    // Thread-local reusable StringBuilder eliminates hundreds of allocations during Win32 window/CAD scans!
    [ThreadStatic]
    private static StringBuilder? _tlsTextBuf;

    private static StringBuilder GetTlsBuffer(int minCapacity = 512)
    {
        var sb = _tlsTextBuf;
        if (sb == null)
        {
            sb = new StringBuilder(Math.Max(512, minCapacity));
            _tlsTextBuf = sb;
        }
        else
        {
            sb.Clear();
            if (sb.Capacity < minCapacity) sb.EnsureCapacity(minCapacity);
        }
        return sb;
    }

    // Short-TTL PID -> ExeName cache (avoids repeated OpenProcess + QueryFullProcessImageName syscalls on rapid Alt+Tab)
    private static readonly ConcurrentDictionary<uint, (string Name, long Tick)> PidExeCache = new();

    public delegate IntPtr LowLevelHookProc(int nCode, IntPtr wParam, IntPtr lParam);
    public delegate void WinEventDelegate(IntPtr hWinEventHook, uint eventType, IntPtr hwnd,
        int idObject, int idChild, uint dwEventThread, uint dwmsEventTime);
    public delegate bool EnumChildProc(IntPtr hwnd, IntPtr lParam);

    public enum QUERY_USER_NOTIFICATION_STATE
    {
        QUNS_NOT_PRESENT = 1,
        QUNS_BUSY = 2,
        QUNS_RUNNING_D3D_FULL_SCREEN = 3,
        QUNS_PRESENTATION_MODE = 4,
        QUNS_ACCEPTS_NOTIFICATIONS = 5,
        QUNS_QUIET_TIME = 6,
        QUNS_APP = 7
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct KBDLLHOOKSTRUCT
    {
        public uint vkCode;
        public uint scanCode;
        public uint flags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct GUITHREADINFO
    {
        public int cbSize;
        public uint flags;
        public IntPtr hwndActive;
        public IntPtr hwndFocus;
        public IntPtr hwndCapture;
        public IntPtr hwndMenuOwner;
        public IntPtr hwndMoveSize;
        public IntPtr hwndCaret;
        public RECT rcCaret;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct INPUT
    {
        public uint type;
        public InputUnion u;
    }

    [StructLayout(LayoutKind.Explicit)]
    public struct InputUnion
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
        [FieldOffset(0)] public HARDWAREINPUT hi;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct HARDWAREINPUT
    {
        public uint uMsg;
        public ushort wParamL;
        public ushort wParamH;
    }

    [DllImport("user32.dll", SetLastError = true)]
    public static extern IntPtr SetWindowsHookEx(int idHook, LowLevelHookProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    public static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    public static extern IntPtr GetModuleHandle(string? lpModuleName);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    [DllImport("user32.dll")]
    public static extern short GetKeyState(int nVirtKey);

    [DllImport("user32.dll")]
    public static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll")]
    public static extern IntPtr WindowFromPoint(POINT point);

    [DllImport("user32.dll")]
    public static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll")]
    public static extern IntPtr GetAncestor(IntPtr hwnd, uint gaFlags);
    public const uint GA_ROOT = 2;

    [DllImport("user32.dll")]
    public static extern bool EnumChildWindows(IntPtr hwndParent, EnumChildProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    public static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr hmodWinEventProc,
        WinEventDelegate lpfnWinEventProc, uint idProcess, uint idThread, uint dwFlags);

    [DllImport("user32.dll")]
    public static extern bool UnhookWinEvent(IntPtr hWinEventHook);

    [DllImport("user32.dll")]
    public static extern bool GetGUIThreadInfo(uint idThread, ref GUITHREADINFO lpgui);

    [DllImport("user32.dll")]
    public static extern bool ClientToScreen(IntPtr hWnd, ref POINT lpPoint);

    [DllImport("user32.dll")]
    public static extern IntPtr GetKeyboardLayout(uint idThread);

    [DllImport("user32.dll")]
    public static extern uint MapVirtualKey(uint uCode, uint uMapType);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int ToUnicodeEx(uint wVirtKey, uint wScanCode, byte[] lpKeyState,
        [Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pwszBuff, int cchBuff, uint wFlags, IntPtr dwhkl);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool QueryFullProcessImageName(IntPtr hProcess, uint dwFlags, StringBuilder lpExeName, ref uint lpdwSize);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool CloseHandle(IntPtr hObject);

    [DllImport("dwmapi.dll")]
    public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool DestroyIcon(IntPtr hIcon);

    [DllImport("shell32.dll")]
    public static extern int SHQueryUserNotificationState(out QUERY_USER_NOTIFICATION_STATE pquns);

    private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

    public const uint WM_QUIT = 0x0012;
    public const uint WM_INPUT = 0x00FF;
    public const uint RIDEV_INPUTSINK = 0x00000100;
    public const uint RID_INPUT = 0x10000003;
    public const uint RIM_TYPEMOUSE = 0;
    public const ushort RI_MOUSE_LEFT_BUTTON_DOWN = 0x0001;
    public const ushort RI_MOUSE_LEFT_BUTTON_UP = 0x0002;
    public const ushort RI_MOUSE_RIGHT_BUTTON_DOWN = 0x0004;
    public static readonly IntPtr HWND_MESSAGE = new IntPtr(-3);

    [StructLayout(LayoutKind.Sequential)]
    public struct RAWINPUTDEVICE
    {
        public ushort usUsagePage;
        public ushort usUsage;
        public uint dwFlags;
        public IntPtr hwndTarget;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct RAWINPUTHEADER
    {
        public uint dwType;
        public uint dwSize;
        public IntPtr hDevice;
        public IntPtr wParam;
    }

    [StructLayout(LayoutKind.Explicit)]
    public struct RAWMOUSE
    {
        [FieldOffset(0)] public ushort usFlags;
        [FieldOffset(4)] public uint ulButtons;
        [FieldOffset(4)] public ushort usButtonFlags;
        [FieldOffset(6)] public ushort usButtonData;
        [FieldOffset(8)] public uint ulRawButtons;
        [FieldOffset(12)] public int lLastX;
        [FieldOffset(16)] public int lLastY;
        [FieldOffset(20)] public uint ulExtraInformation;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct RAWINPUT_MOUSE
    {
        public RAWINPUTHEADER header;
        public RAWMOUSE mouse;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern IntPtr CreateWindowEx(
        uint dwExStyle, string lpClassName, string lpWindowName, uint dwStyle,
        int x, int y, int nWidth, int nHeight,
        IntPtr hWndParent, IntPtr hMenu, IntPtr hInstance, IntPtr lpParam);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool DestroyWindow(IntPtr hWnd);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] pRawInputDevices, uint uiNumDevices, uint cbSize);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern uint GetRawInputData(IntPtr hRawInput, uint uiCommand, out RAWINPUT_MOUSE pData, ref uint pcbSize, uint cbSizeHeader);

    public static readonly uint RawInputHeaderSize = (uint)Marshal.SizeOf<RAWINPUTHEADER>();
    public static readonly uint RawInputMouseStructSize = (uint)Marshal.SizeOf<RAWINPUT_MOUSE>();

    public static readonly IntPtr HWND_BROADCAST = new IntPtr(0xFFFF);
    public const uint MSGFLT_ALLOW = 1;

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern uint RegisterWindowMessage(string lpString);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool ChangeWindowMessageFilterEx(IntPtr hWnd, uint msg, uint action, IntPtr pChangeFilterStruct);

    [StructLayout(LayoutKind.Sequential)]
    public struct MSG
    {
        public IntPtr hwnd;
        public uint message;
        public IntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public POINT pt;
    }

    [DllImport("kernel32.dll")]
    public static extern uint GetCurrentThreadId();

    [DllImport("user32.dll", SetLastError = true)]
    public static extern int GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

    [DllImport("user32.dll")]
    public static extern bool TranslateMessage(ref MSG lpMsg);

    [DllImport("user32.dll")]
    public static extern IntPtr DispatchMessage(ref MSG lpMsg);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool PostThreadMessage(uint threadId, uint msg, IntPtr wParam, IntPtr lParam);

    public const uint WM_GETTEXT = 0x000D;
    public const uint EM_GETSEL = 0x00B0;

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint Msg, ref int wParam, ref int lParam,
        uint fuFlags, uint uTimeout, out IntPtr lpdwResult);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam,
        uint fuFlags, uint uTimeout, out IntPtr lpdwResult);

    /// <summary>
    /// Ultra-fast (&lt;0.3ms) Win32 Edit / RichEdit word reader for characters immediately before caret.
    /// </summary>
    public static bool TryReadWin32EditWordBeforeCaret(IntPtr foregroundHwnd, out string? wordBeforeCaret)
    {
        wordBeforeCaret = null;
        if (foregroundHwnd == IntPtr.Zero) return false;
        try
        {
            uint tid = GetWindowThreadProcessId(foregroundHwnd, out _);
            var gui = new GUITHREADINFO { cbSize = Marshal.SizeOf<GUITHREADINFO>() };
            if (!GetGUIThreadInfo(tid, ref gui) || gui.hwndFocus == IntPtr.Zero) return false;

            IntPtr hFocus = gui.hwndFocus;
            string cls = GetWindowClass(hFocus);
            bool isClassicEdit = cls.Equals("Edit", StringComparison.OrdinalIgnoreCase) ||
                                 cls.Contains("RichEdit", StringComparison.OrdinalIgnoreCase);
            if (!isClassicEdit) return false;

            int selStart = 0, selEnd = 0;
            IntPtr okSel = SendMessageTimeout(hFocus, EM_GETSEL, ref selStart, ref selEnd, SMTO_ABORTIFHUNG, 20, out _);
            if (okSel == IntPtr.Zero || selStart != selEnd || selStart <= 0) return true;

            IntPtr okLen = SendMessageTimeout(hFocus, WM_GETTEXTLENGTH, IntPtr.Zero, IntPtr.Zero, SMTO_ABORTIFHUNG, 20, out IntPtr lenPtr);
            if (okLen == IntPtr.Zero) return true;
            int totalLen = lenPtr.ToInt32();
            if (totalLen <= 0 || totalLen > 200_000 || selStart > totalLen) return true;

            var sb = GetTlsBuffer(totalLen + 2);
            IntPtr okTxt = SendMessageTimeout(hFocus, WM_GETTEXT, (IntPtr)sb.Capacity, sb, SMTO_ABORTIFHUNG, 25, out _);
            if (okTxt == IntPtr.Zero || sb.Length < selStart) return true;

            if (selStart < sb.Length && char.IsLetter(sb[selStart])) return true;

            int i = selStart - 1;
            int minIdx = Math.Max(0, selStart - 12);
            while (i >= minIdx && char.IsLetter(sb[i])) i--;
            int wordStart = i + 1;
            int wordLen = selStart - wordStart;
            if (wordLen >= 1 && wordLen <= 12)
            {
                wordBeforeCaret = sb.ToString(wordStart, wordLen);
            }
            return true;
        }
        catch
        {
            return false;
        }
    }

    public const uint WM_GETTEXTLENGTH = 0x000E;
    public const uint SMTO_ABORTIFHUNG = 0x0002;
    public const uint TOKEN_QUERY = 0x0008;

    public delegate bool EnumThreadWndProc(IntPtr hwnd, IntPtr lParam);

    [DllImport("user32.dll")]
    public static extern bool EnumThreadWindows(uint dwThreadId, EnumThreadWndProc lpfn, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint Msg, IntPtr wParam, StringBuilder lParam,
        uint fuFlags, uint uTimeout, out IntPtr lpdwResult);

    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("advapi32.dll", SetLastError = true)]
    public static extern bool OpenProcessToken(IntPtr ProcessHandle, uint DesiredAccess, out IntPtr TokenHandle);

    [DllImport("advapi32.dll", SetLastError = true)]
    public static extern bool GetTokenInformation(IntPtr TokenHandle, int TokenInformationClass,
        out int TokenInformation, int TokenInformationLength, out int ReturnLength);

    public static string GetControlTextSafe(IntPtr hwnd, int maxChars = 128)
    {
        if (hwnd == IntPtr.Zero) return string.Empty;
        try
        {
            var sb = GetTlsBuffer(maxChars + 2);
            IntPtr res = SendMessageTimeout(hwnd, WM_GETTEXT, (IntPtr)maxChars, sb, SMTO_ABORTIFHUNG, 25, out _);
            return res != IntPtr.Zero ? sb.ToString() : string.Empty;
        }
        catch { return string.Empty; }
    }

    public static bool? IsProcessElevatedByPid(uint pid)
    {
        if (pid == 0) return null;
        IntPtr hProc = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (hProc == IntPtr.Zero) return null;
        try
        {
            if (OpenProcessToken(hProc, TOKEN_QUERY, out IntPtr hToken))
            {
                try
                {
                    if (GetTokenInformation(hToken, 20, out int elevated, sizeof(int), out _))
                        return elevated != 0;
                }
                finally { CloseHandle(hToken); }
            }
        }
        finally { CloseHandle(hProc); }
        return null;
    }

    public static bool IsFullscreenGameRunning()
    {
        try
        {
            if (SHQueryUserNotificationState(out var state) == 0)
            {
                return state == QUERY_USER_NOTIFICATION_STATE.QUNS_RUNNING_D3D_FULL_SCREEN;
            }
        }
        catch { }
        return false;
    }

    public static void ApplyDarkTitleBar(IntPtr hwnd, bool isDark)
    {
        if (hwnd == IntPtr.Zero) return;
        int dark = isDark ? 1 : 0;
        if (DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int)) != 0)
        {
            DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1, ref dark, sizeof(int));
        }
        int roundPref = DWMWCP_ROUND;
        DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref roundPref, sizeof(int));
    }

    public static string GetProcessNameFromWindow(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return string.Empty;
        try
        {
            GetWindowThreadProcessId(hwnd, out uint pid);
            string name = GetExeNameByPid(pid);

            // Resolve real UWP / Metro package executable inside ApplicationFrameHost.exe!
            if (name.Equals("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase))
            {
                uint realPid = pid;
                EnumChildWindows(hwnd, (child, _) =>
                {
                    GetWindowThreadProcessId(child, out uint cpid);
                    if (cpid != 0 && cpid != pid)
                    {
                        realPid = cpid;
                        return false;
                    }
                    return true;
                }, IntPtr.Zero);
                if (realPid != pid)
                {
                    string uwpName = GetExeNameByPid(realPid);
                    if (!string.IsNullOrEmpty(uwpName)) return uwpName;
                }
            }
            return name;
        }
        catch
        {
            return string.Empty;
        }
    }

    public static string GetExeNameByPid(uint pid)
    {
        if (pid == 0) return string.Empty;

        long now = Environment.TickCount64;
        if (PidExeCache.TryGetValue(pid, out var cached) && (now - cached.Tick) < 5000)
        {
            return cached.Name;
        }

        string resolved = string.Empty;
        IntPtr hProc = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (hProc != IntPtr.Zero)
        {
            try
            {
                var sb = GetTlsBuffer(1024);
                uint size = (uint)sb.Capacity;
                if (QueryFullProcessImageName(hProc, 0, sb, ref size))
                {
                    resolved = System.IO.Path.GetFileName(sb.ToString());
                }
            }
            finally
            {
                CloseHandle(hProc);
            }
        }

        if (string.IsNullOrEmpty(resolved))
        {
            try
            {
                using var p = Process.GetProcessById((int)pid);
                resolved = p.ProcessName + ".exe";
            }
            catch
            {
                return string.Empty;
            }
        }

        if (!string.IsNullOrEmpty(resolved))
        {
            if (PidExeCache.Count > 256) PidExeCache.Clear();
            PidExeCache[pid] = (resolved, now);
        }
        return resolved;
    }

    public static string GetWindowTitle(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return string.Empty;
        var sb = GetTlsBuffer(512);
        int len = GetWindowText(hwnd, sb, 512);
        return len > 0 ? sb.ToString() : string.Empty;
    }

    public static string GetWindowClass(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return string.Empty;
        var sb = GetTlsBuffer(256);
        int len = GetClassName(hwnd, sb, 256);
        return len > 0 ? sb.ToString() : string.Empty;
    }

    public static bool TryGetCaretScreenPosition(out POINT pt)
    {
        pt = new POINT();
        IntPtr fg = GetForegroundWindow();
        if (fg == IntPtr.Zero) return false;
        uint tid = GetWindowThreadProcessId(fg, out _);
        var info = new GUITHREADINFO { cbSize = Marshal.SizeOf<GUITHREADINFO>() };
        if (GetGUIThreadInfo(tid, ref info) && info.hwndCaret != IntPtr.Zero)
        {
            pt.X = info.rcCaret.Left;
            pt.Y = info.rcCaret.Bottom + 4;
            return ClientToScreen(info.hwndCaret, ref pt);
        }
        return GetCursorPos(out pt);
    }

    private static readonly int InputStructSize = Marshal.SizeOf<INPUT>();
    private static readonly ushort BackspaceScanCode = (ushort)MapVirtualKey(0x08, 0);
    private static readonly object SendBufferLock = new();
    private static readonly INPUT[] ReusableSendBuffer = new INPUT[256];

    /// <summary>
    /// ZERO-ALLOCATION ATOMIC REPLACEMENT: Combines optional inline-autocomplete selection clearer ('\u202F'),
    /// ALL Backspaces, and Unicode text into a SINGLE kernel SendInput() batch (zero GC churn, zero flicker!).
    /// </summary>
    public static void SendAtomicReplacement(
        int backspaces,
        string? text,
        bool useScanCode = false,
        bool clearAutocompleteSelection = false)
    {
        int textLen = text?.Length ?? 0;
        if (backspaces <= 0 && textLen == 0) return;

        bool injectClearChar = clearAutocompleteSelection && backspaces > 0 && !useScanCode;
        int effectiveBackspaces = injectClearChar ? backspaces + 1 : backspaces;
        int maxInputs = (injectClearChar ? 2 : 0) + (effectiveBackspaces > 0 ? effectiveBackspaces * 2 : 0) + textLen * 4;

        lock (SendBufferLock)
        {
            INPUT[] inputs = maxInputs <= ReusableSendBuffer.Length ? ReusableSendBuffer : new INPUT[maxInputs];
            int idx = 0;

            if (injectClearChar)
            {
                // Sacrificial U+202F overwrites any highlighted Chromium Omnibox / Excel inline autocomplete
                // without submitting URLs, then effectiveBackspaces (= backspaces + 1) removes U+202F + target letters!
                inputs[idx++] = CreateUnicodeInput('\u202F', false);
                inputs[idx++] = CreateUnicodeInput('\u202F', true);
            }

            for (int i = 0; i < effectiveBackspaces; i++)
            {
                inputs[idx++] = useScanCode ? CreateScanVkInput(0x08, BackspaceScanCode, false) : CreateVkInput(0x08, false);
                inputs[idx++] = useScanCode ? CreateScanVkInput(0x08, BackspaceScanCode, true) : CreateVkInput(0x08, true);
            }

            if (!string.IsNullOrEmpty(text))
            {
                for (int i = 0; i < text.Length; i++)
                {
                    char c = text[i];
                    if (c == '\r') continue;
                    if (c == '\n')
                    {
                        inputs[idx++] = CreateVkInput(0x10, false);
                        inputs[idx++] = CreateVkInput(0x0D, false);
                        inputs[idx++] = CreateVkInput(0x0D, true);
                        inputs[idx++] = CreateVkInput(0x10, true);
                    }
                    else
                    {
                        inputs[idx++] = CreateUnicodeInput(c, false);
                        inputs[idx++] = CreateUnicodeInput(c, true);
                    }
                }
            }

            if (idx > 0)
            {
                SendInput((uint)idx, inputs, InputStructSize);
            }
        }
    }

    /// <summary>
    /// Sends all Backspaces + Ctrl+V in ONE atomic SendInput batch after Clipboard is already set (zero CAD flicker!).
    /// </summary>
    public static void SendAtomicBackspaceAndCtrlV(int backspaces, bool includeCtrlV)
    {
        int maxInputs = Math.Max(0, backspaces) * 2 + (includeCtrlV ? 4 : 0);
        if (maxInputs <= 0) return;

        lock (SendBufferLock)
        {
            INPUT[] inputs = maxInputs <= ReusableSendBuffer.Length ? ReusableSendBuffer : new INPUT[maxInputs];
            int idx = 0;

            for (int i = 0; i < backspaces; i++)
            {
                inputs[idx++] = CreateVkInput(0x08, false);
                inputs[idx++] = CreateVkInput(0x08, true);
            }

            if (includeCtrlV)
            {
                inputs[idx++] = CreateVkInput(0x11, false);
                inputs[idx++] = CreateVkInput(0x56, false);
                inputs[idx++] = CreateVkInput(0x56, true);
                inputs[idx++] = CreateVkInput(0x11, true);
            }

            SendInput((uint)idx, inputs, InputStructSize);
        }
    }

    public static void SendBackspaces(int count, bool useScanCode = false)
    {
        SendAtomicReplacement(count, null, useScanCode, false);
    }

    public static void SendUnicodeText(string text)
    {
        SendAtomicReplacement(0, text, false, false);
    }

    public static void SendVkTap(ushort vk)
    {
        lock (SendBufferLock)
        {
            ReusableSendBuffer[0] = CreateVkInput(vk, false);
            ReusableSendBuffer[1] = CreateVkInput(vk, true);
            SendInput(2, ReusableSendBuffer, InputStructSize);
        }
    }

    public static void SendCtrlV()
    {
        SendAtomicBackspaceAndCtrlV(0, includeCtrlV: true);
    }

    public static INPUT CreateVkInput(ushort vk, bool keyUp)
    {
        return new INPUT
        {
            type = INPUT_KEYBOARD,
            u = new InputUnion
            {
                ki = new KEYBDINPUT
                {
                    wVk = vk,
                    wScan = 0,
                    dwFlags = keyUp ? KEYEVENTF_KEYUP : 0,
                    time = 0,
                    dwExtraInfo = RINKEY_INJECTED_SIGNATURE
                }
            }
        };
    }

    public static INPUT CreateScanVkInput(ushort vk, ushort scan, bool keyUp)
    {
        return new INPUT
        {
            type = INPUT_KEYBOARD,
            u = new InputUnion
            {
                ki = new KEYBDINPUT
                {
                    wVk = vk,
                    wScan = scan,
                    dwFlags = KEYEVENTF_SCANCODE | (keyUp ? KEYEVENTF_KEYUP : 0),
                    time = 0,
                    dwExtraInfo = RINKEY_INJECTED_SIGNATURE
                }
            }
        };
    }

    public static INPUT CreateUnicodeInput(char ch, bool keyUp)
    {
        return new INPUT
        {
            type = INPUT_KEYBOARD,
            u = new InputUnion
            {
                ki = new KEYBDINPUT
                {
                    wVk = 0,
                    wScan = ch,
                    dwFlags = KEYEVENTF_UNICODE | (keyUp ? KEYEVENTF_KEYUP : 0),
                    time = 0,
                    dwExtraInfo = RINKEY_INJECTED_SIGNATURE
                }
            }
        };
    }

    public const int GWL_STYLE = -16;
    public const int ES_PASSWORD = 0x0020;
    public const uint EM_GETPASSWORDCHAR = 0x00D2;
    public const uint WM_FONTCHANGE = 0x001D;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern int AddFontResource(string lpszFilename);

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool RemoveFontResource(string lpFileName);

    [DllImport("ole32.dll", CharSet = CharSet.Unicode)]
    private static extern int CLSIDFromProgID(string lpszProgID, out Guid pclsid);

    [DllImport("oleaut32.dll")]
    private static extern int GetActiveObject(ref Guid rclsid, IntPtr pvReserved, [MarshalAs(UnmanagedType.IUnknown)] out object? ppunk);

    public static object? TryGetActiveComObject(string progId)
    {
        try
        {
            if (CLSIDFromProgID(progId, out Guid clsid) != 0) return null;
            if (GetActiveObject(ref clsid, IntPtr.Zero, out object? obj) != 0) return null;
            return obj;
        }
        catch { return null; }
    }

    public static void BroadcastFontChange()
    {
        try { SendMessageTimeout(HWND_BROADCAST, WM_FONTCHANGE, IntPtr.Zero, IntPtr.Zero, SMTO_ABORTIFHUNG, 200, out _); }
        catch { }
    }

    public static bool IsWin32PasswordControl(IntPtr fgHwnd, out IntPtr focusedHwnd)
    {
        focusedHwnd = IntPtr.Zero;
        if (fgHwnd == IntPtr.Zero) return false;
        try
        {
            uint tid = GetWindowThreadProcessId(fgHwnd, out _);
            var info = new GUITHREADINFO { cbSize = Marshal.SizeOf<GUITHREADINFO>() };
            if (!GetGUIThreadInfo(tid, ref info) || info.hwndFocus == IntPtr.Zero) return false;
            focusedHwnd = info.hwndFocus;

            string cls = GetWindowClass(focusedHwnd);
            bool isEditLike = cls.Equals("Edit", StringComparison.OrdinalIgnoreCase) ||
                              cls.Contains("RichEdit", StringComparison.OrdinalIgnoreCase) ||
                              cls.Contains("TextBox", StringComparison.OrdinalIgnoreCase);
            if (!isEditLike) return false;

            int style = GetWindowLong(focusedHwnd, GWL_STYLE);
            if ((style & ES_PASSWORD) != 0) return true;

            IntPtr ok = SendMessageTimeout(focusedHwnd, EM_GETPASSWORDCHAR, IntPtr.Zero, IntPtr.Zero, SMTO_ABORTIFHUNG, 5, out IntPtr pwdChar);
            return ok != IntPtr.Zero && pwdChar != IntPtr.Zero;
        }
        catch { return false; }
    }

    public static void SendCleanCtrlC()
    {
        lock (SendBufferLock)
        {
            var inputs = new[]
            {
                CreateVkInput(0x10, true),
                CreateVkInput(0x12, true),
                CreateVkInput(0x11, false),
                CreateVkInput(0x43, false),
                CreateVkInput(0x43, true),
                CreateVkInput(0x11, true)
            };
            SendInput((uint)inputs.Length, inputs, InputStructSize);
        }
    }
}
