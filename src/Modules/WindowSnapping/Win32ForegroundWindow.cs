using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Trayforge.Modules.WindowSnapping;

/// <summary>
/// Reads the foreground window with <c>GetForegroundWindow</c> and <c>GetWindowRect</c>.
/// A tray click would otherwise leave this process in front, so the shell calls
/// <see cref="RememberForeground"/> before the menu takes focus.
/// </summary>
public sealed partial class Win32ForegroundWindow : IForegroundWindow
{
    private IntPtr _remembered;

    public void RememberForeground()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        RememberForegroundNative();
    }

    public ForegroundWindow? TryGetForeground()
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Window snapping reads the foreground window only on Windows.");
        }

        return TryGetForegroundNative();
    }

    [SupportedOSPlatform("windows")]
    private void RememberForegroundNative()
    {
        var hwnd = NativeMethods.GetForegroundWindow();
        if (hwnd == IntPtr.Zero || IsOwnProcess(hwnd))
        {
            return;
        }

        _remembered = hwnd;
    }

    [SupportedOSPlatform("windows")]
    private ForegroundWindow? TryGetForegroundNative()
    {
        var hwnd = NativeMethods.GetForegroundWindow();
        if (hwnd == IntPtr.Zero || IsOwnProcess(hwnd))
        {
            hwnd = _remembered;
        }

        if (hwnd == IntPtr.Zero || !NativeMethods.IsWindow(hwnd) || IsOwnProcess(hwnd))
        {
            return null;
        }

        if (hwnd == NativeMethods.GetDesktopWindow() || hwnd == NativeMethods.GetShellWindow())
        {
            return null;
        }

        if (!NativeMethods.GetWindowRect(hwnd, out var rect))
        {
            return null;
        }

        var width = rect.Right - rect.Left;
        var height = rect.Bottom - rect.Top;
        if (width <= 0 || height <= 0)
        {
            return null;
        }

        return new ForegroundWindow(hwnd.ToInt64(), rect.Left, rect.Top, width, height);
    }

    [SupportedOSPlatform("windows")]
    private static bool IsOwnProcess(IntPtr hwnd)
    {
        _ = NativeMethods.GetWindowThreadProcessId(hwnd, out var processId);
        return processId == (uint)Environment.ProcessId;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [SupportedOSPlatform("windows")]
    private static partial class NativeMethods
    {
        [LibraryImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial IntPtr GetForegroundWindow();

        [LibraryImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool IsWindow(IntPtr hWnd);

        [LibraryImport("user32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool GetWindowRect(IntPtr hWnd, out Rect lpRect);

        [LibraryImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [LibraryImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial IntPtr GetDesktopWindow();

        [LibraryImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial IntPtr GetShellWindow();
    }
}
