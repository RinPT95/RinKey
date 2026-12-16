using System;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace RinKey.Interop;

/// <summary>
/// Pure Win32 Shell_NotifyIconW wrapper (zero System.Windows.Forms dependency — saves 24 MB in self-contained builds!).
/// Automatically restores the tray icon if Windows Explorer restarts (TaskbarCreated broadcast).
/// </summary>
public sealed class Win32TrayIcon : IDisposable
{
    private const uint NIM_ADD = 0x00000000;
    private const uint NIM_MODIFY = 0x00000001;
    private const uint NIM_DELETE = 0x00000002;

    private const uint NIF_MESSAGE = 0x00000001;
    private const uint NIF_ICON = 0x00000002;
    private const uint NIF_TIP = 0x00000004;
    private const uint NIF_INFO = 0x00000010;
    private const uint NIIF_INFO = 0x00000001;

    private const int WM_TRAYICON = 0x8000 + 0x52;
    private const int WM_LBUTTONDOWN = 0x0201;
    private const int WM_LBUTTONUP = 0x0202;
    private const int WM_LBUTTONDBLCLK = 0x0203;
    private const int WM_RBUTTONUP = 0x0205;
    private const int WM_MBUTTONUP = 0x0208;
    private const int WM_CONTEXTMENU = 0x007B;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NOTIFYICONDATAW
    {
        public uint cbSize;
        public IntPtr hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szTip;
        public uint dwState;
        public uint dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string szInfo;
        public uint uTimeoutOrVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string szInfoTitle;
        public uint dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Shell_NotifyIconW(uint dwMessage, ref NOTIFYICONDATAW lpData);

    private readonly HwndSource _sinkSource;
    private readonly uint _wmTaskbarCreated;
    private bool _addedToShell;
    private bool _visible;
    private bool _disposed;
    private bool _suppressNextLeftUp;
    private IntPtr _iconHandle;
    private string _text = "RinKey";

    public event Action? LeftClick;
    public event Action? RightClick;
    public event Action? MiddleClick;
    public event Action? DoubleClick;

    public Win32TrayIcon()
    {
        _wmTaskbarCreated = NativeMethods.RegisterWindowMessage("TaskbarCreated");
        // Top-level unowned 0x0 window (NOT HWND_MESSAGE) so it receives HWND_BROADCAST "TaskbarCreated"!
        var p = new HwndSourceParameters("RinKeyTraySink")
        {
            Width = 0,
            Height = 0,
            PositionX = -32000,
            PositionY = -32000,
            WindowStyle = 0
        };
        _sinkSource = new HwndSource(p);
        if (_sinkSource.Handle != IntPtr.Zero)
        {
            // Allow Medium-Integrity Explorer broadcasts (TaskbarCreated) when RinKey runs elevated as Administrator!
            if (_wmTaskbarCreated != 0)
                NativeMethods.ChangeWindowMessageFilterEx(_sinkSource.Handle, _wmTaskbarCreated, NativeMethods.MSGFLT_ALLOW, IntPtr.Zero);
            NativeMethods.ChangeWindowMessageFilterEx(_sinkSource.Handle, (uint)WM_TRAYICON, NativeMethods.MSGFLT_ALLOW, IntPtr.Zero);
        }
        _sinkSource.AddHook(WndProc);
    }

    public IntPtr IconHandle
    {
        get => _iconHandle;
        set
        {
            if (_iconHandle == value) return;
            _iconHandle = value;
            SyncShellIcon();
        }
    }

    public string Text
    {
        get => _text;
        set
        {
            string clean = value ?? string.Empty;
            if (clean.Length > 127) clean = clean.Substring(0, 127);
            if (string.Equals(_text, clean, StringComparison.Ordinal)) return;
            _text = clean;
            SyncShellIcon();
        }
    }

    public bool Visible
    {
        get => _visible;
        set
        {
            if (_visible == value) return;
            _visible = value;
            SyncShellIcon();
        }
    }

    public void ShowBalloonTip(int timeoutMs, string title, string message)
    {
        if (_disposed || !_addedToShell || _sinkSource.Handle == IntPtr.Zero) return;
        title ??= string.Empty;
        message ??= string.Empty;
        var nid = CreateBaseData();
        nid.uFlags |= NIF_INFO;
        nid.szInfoTitle = title.Length > 63 ? title.Substring(0, 63) : title;
        nid.szInfo = message.Length > 255 ? message.Substring(0, 255) : message;
        nid.uTimeoutOrVersion = (uint)Math.Clamp(timeoutMs, 1000, 10000);
        nid.dwInfoFlags = NIIF_INFO;
        try { Shell_NotifyIconW(NIM_MODIFY, ref nid); } catch { }
    }

    private NOTIFYICONDATAW CreateBaseData()
    {
        IntPtr fallbackIcon = _iconHandle != IntPtr.Zero
            ? _iconHandle
            : NativeMethods.LoadIcon(IntPtr.Zero, new IntPtr(32512) /* IDI_APPLICATION */);
        return new NOTIFYICONDATAW
        {
            cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATAW>(),
            hWnd = _sinkSource.Handle,
            uID = 1,
            uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP,
            uCallbackMessage = WM_TRAYICON,
            hIcon = fallbackIcon,
            szTip = _text,
            szInfo = string.Empty,
            szInfoTitle = string.Empty
        };
    }

    private void SyncShellIcon(bool forceReAdd = false)
    {
        if (_disposed || _sinkSource.Handle == IntPtr.Zero) return;
        var nid = CreateBaseData();

        if (_visible)
        {
            if (forceReAdd && _addedToShell)
            {
                try { Shell_NotifyIconW(NIM_DELETE, ref nid); } catch { }
                _addedToShell = false;
            }

            if (!_addedToShell)
            {
                _addedToShell = Shell_NotifyIconW(NIM_ADD, ref nid);
            }
            else
            {
                if (!Shell_NotifyIconW(NIM_MODIFY, ref nid))
                    _addedToShell = Shell_NotifyIconW(NIM_ADD, ref nid);
            }
        }
        else if (_addedToShell)
        {
            try { Shell_NotifyIconW(NIM_DELETE, ref nid); } catch { }
            _addedToShell = false;
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_TRAYICON)
        {
            int mouseMsg = unchecked((int)(long)lParam) & 0xFFFF;
            switch (mouseMsg)
            {
                case WM_LBUTTONDOWN:
                    _suppressNextLeftUp = false;
                    handled = true;
                    break;
                case WM_LBUTTONUP:
                    if (_suppressNextLeftUp)
                    {
                        _suppressNextLeftUp = false;
                        handled = true;
                        break;
                    }
                    LeftClick?.Invoke();
                    handled = true;
                    break;
                case WM_LBUTTONDBLCLK:
                    _suppressNextLeftUp = true;
                    DoubleClick?.Invoke();
                    handled = true;
                    break;
                case WM_RBUTTONUP:
                case WM_CONTEXTMENU:
                    RightClick?.Invoke();
                    handled = true;
                    break;
                case WM_MBUTTONUP:
                    MiddleClick?.Invoke();
                    handled = true;
                    break;
            }
        }
        else if (_wmTaskbarCreated != 0 && (uint)msg == _wmTaskbarCreated && _visible)
        {
            _addedToShell = false;
            SyncShellIcon(forceReAdd: true);
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        if (_disposed) return;
        Visible = false;
        _disposed = true;
        try { _sinkSource.RemoveHook(WndProc); } catch { }
        try { _sinkSource.Dispose(); } catch { }
    }
}
