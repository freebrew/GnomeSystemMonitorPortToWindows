using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace SystemMonitor.Interop;

internal static class WindowPlacement
{
    /// <summary>
    /// Puts a shown window in the bottom-right corner of the work area of the monitor under the cursor.
    /// Everything is in physical pixels, so display scaling cannot push the window off screen.
    /// </summary>
    public static void MoveToCursorMonitorCorner(Window window, int margin)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero || !NativeMethods.GetCursorPos(out var cursor))
        {
            return;
        }

        var monitor = NativeMethods.MonitorFromPoint(cursor, NativeMethods.MonitorDefaultToNearest);
        var info = new NativeMethods.MonitorInfo { Size = (uint)Marshal.SizeOf<NativeMethods.MonitorInfo>() };
        if (!NativeMethods.GetMonitorInfoW(monitor, ref info))
        {
            return;
        }

        // Moving to a monitor with different scaling resizes the window, so place it twice.
        for (var pass = 0; pass < 2; pass++)
        {
            var scale = VisualTreeHelper.GetDpi(window).DpiScaleY;
            window.MaxHeight = (info.WorkArea.Bottom - info.WorkArea.Top - (2 * margin)) / scale;
            window.UpdateLayout();

            if (!NativeMethods.GetWindowRect(handle, out var bounds))
            {
                return;
            }

            var x = Math.Max(info.WorkArea.Left, info.WorkArea.Right - (bounds.Right - bounds.Left) - margin);
            var y = Math.Max(info.WorkArea.Top, info.WorkArea.Bottom - (bounds.Bottom - bounds.Top) - margin);
            NativeMethods.SetWindowPos(
                handle,
                IntPtr.Zero,
                x,
                y,
                0,
                0,
                NativeMethods.SetWindowPosNoSize | NativeMethods.SetWindowPosNoZOrder | NativeMethods.SetWindowPosNoActivate);
        }
    }
}
