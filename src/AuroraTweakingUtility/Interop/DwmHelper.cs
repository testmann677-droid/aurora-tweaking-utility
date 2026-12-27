using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace AuroraTweakingUtility.Interop;

public static class DwmHelper
{
    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaWindowCornerPreference = 33;
    private const int DwmWindowCornerPreferenceRound = 2;

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    /// <summary>
    /// Asks Windows 11 to round the window corners and use dark window chrome.
    /// On Windows 10 the calls fail quietly and the window stays square.
    /// </summary>
    public static void ApplyWindowAttributes(Window window)
    {
        try
        {
            var handle = new WindowInteropHelper(window).Handle;
            if (handle == IntPtr.Zero)
            {
                return;
            }

            var dark = 1;
            DwmSetWindowAttribute(handle, DwmwaUseImmersiveDarkMode, ref dark, sizeof(int));

            var corners = DwmWindowCornerPreferenceRound;
            DwmSetWindowAttribute(handle, DwmwaWindowCornerPreference, ref corners, sizeof(int));
        }
        catch (Exception)
        {
            // The attribute is not available on this Windows version.
        }
    }
}
