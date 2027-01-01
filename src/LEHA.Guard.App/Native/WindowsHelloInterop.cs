using System.Runtime.InteropServices;

namespace LEHA.Guard.App.Native;

internal static class WindowsHelloInterop
{
    private const uint CREDUIWIN_GENERIC = 0x1;
    private const uint CREDUIWIN_ENUMERATE_CURRENT_USER = 0x200;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct CREDUI_INFO
    {
        public int cbSize;
        public IntPtr hwndParent;
        public string pszMessageText;
        public string pszCaptionText;
        public IntPtr hbmBanner;
    }

    [DllImport("credui.dll", CharSet = CharSet.Unicode)]
    private static extern uint CredUIPromptForWindowsCredentialsW(
        ref CREDUI_INFO pUiInfo,
        uint dwAuthError,
        ref uint pulAuthPackage,
        IntPtr pvInAuthBuffer,
        uint ulInAuthBufferSize,
        out IntPtr ppvOutAuthBuffer,
        out uint pulOutAuthBufferSize,
        ref bool pfSave,
        uint dwFlags);

    [DllImport("ole32.dll")]
    private static extern void CoTaskMemFree(IntPtr pv);

    public static bool PromptVerifyUser(IntPtr ownerHwnd)
    {
        try
        {
            var info = new CREDUI_INFO
            {
                cbSize = Marshal.SizeOf<CREDUI_INFO>(),
                hwndParent = ownerHwnd,
                pszCaptionText = "LEHA Guard Unlock",
                pszMessageText = "Verify your Windows identity to unlock LEHA Guard."
            };
            uint authPackage = 0;
            bool save = false;
            uint res = CredUIPromptForWindowsCredentialsW(
                ref info,
                0,
                ref authPackage,
                IntPtr.Zero,
                0,
                out IntPtr outBuf,
                out _,
                ref save,
                CREDUIWIN_GENERIC | CREDUIWIN_ENUMERATE_CURRENT_USER);

            if (outBuf != IntPtr.Zero)
            {
                CoTaskMemFree(outBuf);
            }
            return res == 0;
        }
        catch
        {
            return false;
        }
    }
}
