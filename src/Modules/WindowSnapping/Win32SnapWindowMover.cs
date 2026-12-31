using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Trayforge.Modules.WindowSnapping;

/// <summary>
/// Moves a live window with <c>SetWindowPos</c>. A minimized or maximized window
/// is restored first so the snap rectangle is the size Windows applies.
/// </summary>
public sealed partial class Win32SnapWindowMover : ISnapWindowMover
{
    private const int ShowRestore = 9;
    private const uint SwpNoZOrder = 0x0004;
    private const uint SwpNoActivate = 0x0010;

    public void Move(ForegroundWindow window, SnapRect target)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Window snapping moves windows only on Windows.");
        }

        MoveNative(window, target);
    }

    [SupportedOSPlatform("windows")]
    private static void MoveNative(ForegroundWindow window, SnapRect target)
    {
        if (window.Handle == 0)
        {
            throw new InvalidOperationException("Couldn't move a window that has no handle.");
        }

        if (!target.HasArea)
        {
            throw new ArgumentOutOfRangeException(nameof(target), "A snapped window needs a positive width and height.");
        }

        var hwnd = new IntPtr(window.Handle);
        if (NativeMethods.IsIconic(hwnd) || NativeMethods.IsZoomed(hwnd))
        {
            _ = NativeMethods.ShowWindow(hwnd, ShowRestore);
        }

        if (!NativeMethods.SetWindowPos(
                hwnd,
                IntPtr.Zero,
                target.Left,
                target.Top,
                target.Width,
                target.Height,
                SwpNoZOrder | SwpNoActivate))
        {
            throw new InvalidOperationException(
                "Couldn't move a window. Win32 error " + Marshal.GetLastWin32Error() + ".");
        }
    }

    [SupportedOSPlatform("windows")]
    private static partial class NativeMethods
    {
        [LibraryImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool IsIconic(IntPtr hWnd);

        [LibraryImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool IsZoomed(IntPtr hWnd);

        [LibraryImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [LibraryImport("user32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool SetWindowPos(
            IntPtr hWnd,
            IntPtr hWndInsertAfter,
            int x,
            int y,
            int cx,
            int cy,
            uint uFlags);
    }
}
