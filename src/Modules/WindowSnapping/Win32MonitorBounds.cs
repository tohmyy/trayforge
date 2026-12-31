using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Trayforge.Modules.WindowSnapping;

/// <summary>
/// Reads the work area of the monitor a window is on with <c>MonitorFromWindow</c>
/// and <c>GetMonitorInfo</c>. The work area leaves the taskbar uncovered.
/// </summary>
public sealed partial class Win32MonitorBounds : IMonitorBounds
{
    private const uint MonitorDefaultToNearest = 2;

    public SnapRect GetMonitorBounds(ForegroundWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Window snapping reads monitor bounds only on Windows.");
        }

        return GetMonitorBoundsNative(window);
    }

    [SupportedOSPlatform("windows")]
    private static SnapRect GetMonitorBoundsNative(ForegroundWindow window)
    {
        if (window.Handle == 0)
        {
            throw new InvalidOperationException("Couldn't read the monitor for a window that has no handle.");
        }

        var hwnd = new IntPtr(window.Handle);
        var monitor = NativeMethods.MonitorFromWindow(hwnd, MonitorDefaultToNearest);
        if (monitor == IntPtr.Zero)
        {
            throw new InvalidOperationException(
                "Couldn't find the monitor for the foreground window. Win32 error " + Marshal.GetLastWin32Error() + ".");
        }

        var info = new MonitorInfo
        {
            Size = Marshal.SizeOf<MonitorInfo>()
        };
        if (!NativeMethods.GetMonitorInfo(monitor, ref info))
        {
            throw new InvalidOperationException(
                "Couldn't read the monitor bounds. Win32 error " + Marshal.GetLastWin32Error() + ".");
        }

        var width = info.Work.Right - info.Work.Left;
        var height = info.Work.Bottom - info.Work.Top;
        if (width <= 0 || height <= 0)
        {
            throw new InvalidOperationException("The monitor work area has no size.");
        }

        return new SnapRect(info.Work.Left, info.Work.Top, width, height);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public Rect Monitor;
        public Rect Work;
        public uint Flags;
    }

    [SupportedOSPlatform("windows")]
    private static partial class NativeMethods
    {
        [LibraryImport("user32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

        [LibraryImport("user32.dll", EntryPoint = "GetMonitorInfoW", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfo lpmi);
    }
}
