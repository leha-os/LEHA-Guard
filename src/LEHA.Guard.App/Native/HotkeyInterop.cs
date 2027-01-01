using System.Runtime.InteropServices;

namespace LEHA.Guard.App.Native;

internal static class HotkeyInterop
{
    public const int WM_HOTKEY = 0x0312;
    public const int GUARD_HOTKEY_ID = 0x4C47;

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}
