using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace AuroraTweakingUtility.Interop;

/// <summary>
/// Gives the frameless window rounded corners on every Windows version:
/// Windows 11 also gets the native DWM rounding, and a rounded window region is applied
/// so Windows 10 does not show square corners. Maximized windows stay square.
/// </summary>
public static class DwmHelper
{
    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaWindowCornerPreference = 33;
    private const int DwmWindowCornerPreferenceRound = 2;
    private const double CornerRadiusDip = 12.0;

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern IntPtr CreateRoundRectRgn(int left, int top, int right, int bottom, int ellipseWidth, int ellipseHeight);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int SetWindowRgn(IntPtr hwnd, IntPtr region, bool redraw);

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
            // Older Windows versions do not support these attributes.
        }

        ApplyRoundedRegion(window);
        window.SizeChanged -= OnWindowSizeChanged;
        window.SizeChanged += OnWindowSizeChanged;
        window.StateChanged -= OnWindowStateChanged;
        window.StateChanged += OnWindowStateChanged;
    }

    /// <summary>Clips the window to a rounded rectangle, or removes the clip when maximized.</summary>
    public static void ApplyRoundedRegion(Window window)
    {
        try
        {
            var handle = new WindowInteropHelper(window).Handle;
            if (handle == IntPtr.Zero)
            {
                return;
            }

            if (window.WindowState == WindowState.Maximized)
            {
                SetWindowRgn(handle, IntPtr.Zero, true);
                return;
            }

            var dpi = 1.0;
            try
            {
                dpi = VisualTreeHelper.GetDpi(window).DpiScaleX;
            }
            catch (Exception)
            {
                dpi = 1.0;
            }
            if (dpi <= 0)
            {
                dpi = 1.0;
            }

            var width = (int)Math.Round(window.ActualWidth * dpi);
            var height = (int)Math.Round(window.ActualHeight * dpi);
            if (width <= 0 || height <= 0)
            {
                return;
            }

            var radius = (int)Math.Round(CornerRadiusDip * dpi);
            var region = CreateRoundRectRgn(0, 0, width + 1, height + 1, radius * 2, radius * 2);
            if (region != IntPtr.Zero)
            {
                SetWindowRgn(handle, region, true);
            }
        }
        catch (Exception)
        {
            // The window keeps its normal shape if the region cannot be set.
        }
    }

    private static void OnWindowSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (sender is Window window)
        {
            ApplyRoundedRegion(window);
        }
    }

    private static void OnWindowStateChanged(object? sender, EventArgs e)
    {
        if (sender is Window window)
        {
            ApplyRoundedRegion(window);
        }
    }
}
