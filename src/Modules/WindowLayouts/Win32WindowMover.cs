using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Trayforge.Modules.WindowLayouts;

/// <summary>
/// Moves a live top-level window with <c>SetWindowPlacement</c>.
/// A minimized placement uses the saved restored bounds and then minimizes the window.
/// </summary>
public sealed partial class Win32WindowMover : IWindowMover
{
    private const int ShowNormal = 1;
    private const int ShowMinimized = 2;

    public void Move(TopLevelWindow window, SavedWindow target)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(target);
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Window layouts moves windows only on Windows.");
        }

        MoveNative(window, target);
    }

    [SupportedOSPlatform("windows")]
    private static void MoveNative(TopLevelWindow window, SavedWindow target)
    {
        if (window.Handle == 0)
        {
            throw new InvalidOperationException("Couldn't move a window that has no handle.");
        }

        if (target.Width <= 0 || target.Height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(target), "A restored window needs a positive width and height.");
        }

        var hwnd = new IntPtr(window.Handle);
        var placement = new WindowPlacement
        {
            Length = Marshal.SizeOf<WindowPlacement>(),
            ShowCmd = target.Minimized ? ShowMinimized : ShowNormal,
            NormalPosition = new Rect
            {
                Left = target.Left,
                Top = target.Top,
                Right = target.Left + target.Width,
                Bottom = target.Top + target.Height
            }
        };

        if (!NativeMethods.SetWindowPlacement(hwnd, ref placement))
        {
            throw new InvalidOperationException(
                "Couldn't move a window. Win32 error " + Marshal.GetLastWin32Error() + ".");
        }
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
    private struct Point
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowPlacement
    {
        public int Length;
        public int Flags;
        public int ShowCmd;
        public Point MinPosition;
        public Point MaxPosition;
        public Rect NormalPosition;
    }

    [SupportedOSPlatform("windows")]
    private static partial class NativeMethods
    {
        [LibraryImport("user32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool SetWindowPlacement(IntPtr hWnd, ref WindowPlacement lpwndpl);
    }
}
