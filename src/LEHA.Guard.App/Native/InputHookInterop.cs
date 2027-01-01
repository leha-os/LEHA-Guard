using System.Diagnostics;
using System.Runtime.InteropServices;

namespace LEHA.Guard.App.Native;

internal sealed class InputHookInterop : IDisposable
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WH_MOUSE_LL = 14;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const int WM_MOUSEMOVE = 0x0200;
    private const int WM_LBUTTONDOWN = 0x0201;
    private const int WM_RBUTTONDOWN = 0x0204;
    private const int WM_MBUTTONDOWN = 0x0207;
    private const int WM_MOUSEWHEEL = 0x020A;

    private const int VK_TAB = 0x09;
    private const int VK_ESCAPE = 0x1B;
    private const int VK_LWIN = 0x5B;
    private const int VK_RWIN = 0x5C;
    private const int VK_F4 = 0x73;
    private const int LLKHF_ALTDOWN = 0x20;

    private delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct KBDLLHOOKSTRUCT
    {
        public int vkCode;
        public int scanCode;
        public int flags;
        public int time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int x;
        public int y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MSLLHOOKSTRUCT
    {
        public POINT pt;
        public int mouseData;
        public int flags;
        public int time;
        public IntPtr dwExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, HookProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    private IntPtr _keyboardHook = IntPtr.Zero;
    private IntPtr _mouseHook = IntPtr.Zero;
    private HookProc? _kbProc;
    private HookProc? _mouseProc;
    private POINT? _lastMousePoint;

    public bool BlockEscapeShortcuts { get; set; }
    public int MouseThresholdPixels { get; set; } = 18;

    public event Action<int>? KeyboardActivityDetected;
    public event Action<string>? MouseActivityDetected;

    public void Install()
    {
        if (_keyboardHook != IntPtr.Zero || _mouseHook != IntPtr.Zero) return;

        using Process curProcess = Process.GetCurrentProcess();
        using ProcessModule? curModule = curProcess.MainModule;
        IntPtr hModule = GetModuleHandle(curModule?.ModuleName);

        _kbProc = KeyboardHookCallback;
        _mouseProc = MouseHookCallback;
        _lastMousePoint = null;

        _keyboardHook = SetWindowsHookEx(WH_KEYBOARD_LL, _kbProc, hModule, 0);
        _mouseHook = SetWindowsHookEx(WH_MOUSE_LL, _mouseProc, hModule, 0);
    }

    public void Uninstall()
    {
        if (_keyboardHook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_keyboardHook);
            _keyboardHook = IntPtr.Zero;
        }
        if (_mouseHook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_mouseHook);
            _mouseHook = IntPtr.Zero;
        }
        _lastMousePoint = null;
    }

    private IntPtr KeyboardHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && (wParam == (IntPtr)WM_KEYDOWN || wParam == (IntPtr)WM_SYSKEYDOWN))
        {
            var kb = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
            KeyboardActivityDetected?.Invoke(kb.vkCode);

            if (BlockEscapeShortcuts)
            {
                bool altDown = (kb.flags & LLKHF_ALTDOWN) != 0;
                bool ctrlDown = (GetAsyncKeyState(0x11) & 0x8000) != 0;

                if (kb.vkCode == VK_LWIN || kb.vkCode == VK_RWIN ||
                    (altDown && kb.vkCode == VK_TAB) ||
                    (altDown && kb.vkCode == VK_F4) ||
                    (altDown && kb.vkCode == VK_ESCAPE) ||
                    (ctrlDown && kb.vkCode == VK_ESCAPE))
                {
                    return (IntPtr)1;
                }
            }
        }
        return CallNextHookEx(_keyboardHook, nCode, wParam, lParam);
    }

    private IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            int msg = wParam.ToInt32();
            var ms = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);

            if (msg == WM_LBUTTONDOWN || msg == WM_RBUTTONDOWN || msg == WM_MBUTTONDOWN)
            {
                MouseActivityDetected?.Invoke("Mouse Click");
            }
            else if (msg == WM_MOUSEWHEEL)
            {
                MouseActivityDetected?.Invoke("Mouse Scroll");
            }
            else if (msg == WM_MOUSEMOVE)
            {
                if (_lastMousePoint is null)
                {
                    _lastMousePoint = ms.pt;
                }
                else
                {
                    int dx = Math.Abs(ms.pt.x - _lastMousePoint.Value.x);
                    int dy = Math.Abs(ms.pt.y - _lastMousePoint.Value.y);
                    if (dx >= MouseThresholdPixels || dy >= MouseThresholdPixels)
                    {
                        _lastMousePoint = ms.pt;
                        MouseActivityDetected?.Invoke("Mouse Movement");
                    }
                }
            }
        }
        return CallNextHookEx(_mouseHook, nCode, wParam, lParam);
    }

    public void Dispose() => Uninstall();
}
