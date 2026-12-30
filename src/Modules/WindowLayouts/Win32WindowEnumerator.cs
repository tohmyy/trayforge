using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Trayforge.Modules.WindowLayouts;

/// <summary>
/// Lists visible top-level windows with <c>EnumWindows</c>.
/// Owned windows, tool windows, untitled windows, and cloaked windows are omitted.
/// A minimized window is included, marked minimized, and stored with its restored bounds.
/// </summary>
public sealed partial class Win32WindowEnumerator : IWindowEnumerator
{
    private const int GwOwner = 4;
    private const int GwlExStyle = -20;
    private const int WsExToolWindow = 0x00000080;
    private const int DwmwaCloaked = 14;
    private const int ShowMinimized = 2;

    private static readonly object Gate = new();
    private static List<TopLevelWindow>? s_collecting;

    public IReadOnlyList<TopLevelWindow> ListVisibleTopLevelWindows()
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Window layouts lists top-level windows only on Windows.");
        }

        return ListVisibleTopLevelWindowsNative();
    }

    [SupportedOSPlatform("windows")]
    private static unsafe List<TopLevelWindow> ListVisibleTopLevelWindowsNative()
    {
        lock (Gate)
        {
            var windows = new List<TopLevelWindow>();
            s_collecting = windows;
            try
            {
                if (!NativeMethods.EnumWindows(&OnWindow, IntPtr.Zero))
                {
                    throw new InvalidOperationException(
                        "Couldn't list top-level windows. Win32 error " + Marshal.GetLastWin32Error() + ".");
                }

                return windows;
            }
            finally
            {
                s_collecting = null;
            }
        }
    }

    [SupportedOSPlatform("windows")]
    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static int OnWindow(IntPtr hwnd, IntPtr lParam)
    {
        _ = lParam;
        try
        {
            if (s_collecting is null || !TryReadWindow(hwnd, out var window) || window is null)
            {
                return 1;
            }

            s_collecting.Add(window);
        }
        catch (Exception)
        {
            // A single window that cannot be read is skipped. Enumeration continues.
        }

        return 1;
    }

    [SupportedOSPlatform("windows")]
    private static bool TryReadWindow(IntPtr hwnd, out TopLevelWindow? window)
    {
        window = null;
        if (hwnd == IntPtr.Zero
            || hwnd == NativeMethods.GetDesktopWindow()
            || hwnd == NativeMethods.GetShellWindow())
        {
            return false;
        }

        if (!NativeMethods.IsWindowVisible(hwnd) || NativeMethods.GetWindow(hwnd, GwOwner) != IntPtr.Zero)
        {
            return false;
        }

        var exStyle = NativeMethods.GetWindowLong(hwnd, GwlExStyle);
        if ((exStyle & WsExToolWindow) != 0)
        {
            return false;
        }

        if (NativeMethods.GetWindowTextLength(hwnd) <= 0 || IsCloaked(hwnd))
        {
            return false;
        }

        if (!TryReadBounds(hwnd, out var left, out var top, out var width, out var height, out var minimized))
        {
            return false;
        }

        var processName = TryReadProcessName(hwnd);
        if (string.IsNullOrWhiteSpace(processName))
        {
            return false;
        }

        window = new TopLevelWindow(processName, left, top, width, height, minimized, hwnd.ToInt64());
        return true;
    }

    [SupportedOSPlatform("windows")]
    private static bool TryReadBounds(
        IntPtr hwnd,
        out int left,
        out int top,
        out int width,
        out int height,
        out bool minimized)
    {
        left = 0;
        top = 0;
        width = 0;
        height = 0;
        minimized = NativeMethods.IsIconic(hwnd);
        if (minimized)
        {
            var placement = new WindowPlacement
            {
                Length = Marshal.SizeOf<WindowPlacement>()
            };
            if (!NativeMethods.GetWindowPlacement(hwnd, ref placement))
            {
                return false;
            }

            left = placement.NormalPosition.Left;
            top = placement.NormalPosition.Top;
            width = placement.NormalPosition.Right - placement.NormalPosition.Left;
            height = placement.NormalPosition.Bottom - placement.NormalPosition.Top;
            minimized = placement.ShowCmd == ShowMinimized || minimized;
            return width > 0 && height > 0;
        }

        if (!NativeMethods.GetWindowRect(hwnd, out var rect))
        {
            return false;
        }

        left = rect.Left;
        top = rect.Top;
        width = rect.Right - rect.Left;
        height = rect.Bottom - rect.Top;
        return width > 0 && height > 0;
    }

    [SupportedOSPlatform("windows")]
    private static string? TryReadProcessName(IntPtr hwnd)
    {
        NativeMethods.GetWindowThreadProcessId(hwnd, out var processId);
        if (processId == 0)
        {
            return null;
        }

        try
        {
            using var process = Process.GetProcessById((int)processId);
            var name = process.ProcessName?.Trim();
            return string.IsNullOrEmpty(name) ? null : name;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or SystemException)
        {
            return null;
        }
    }

    [SupportedOSPlatform("windows")]
    private static bool IsCloaked(IntPtr hwnd)
    {
        var cloaked = 0;
        var result = NativeMethods.DwmGetWindowAttribute(hwnd, DwmwaCloaked, out cloaked, sizeof(int));
        return result == 0 && cloaked != 0;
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
        internal static unsafe partial bool EnumWindows(
            delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int> lpEnumFunc,
            IntPtr lParam);

        [LibraryImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool IsWindowVisible(IntPtr hWnd);

        [LibraryImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool IsIconic(IntPtr hWnd);

        [LibraryImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial IntPtr GetWindow(IntPtr hWnd, int uCmd);

        [LibraryImport("user32.dll", EntryPoint = "GetWindowLongW")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial int GetWindowLong(IntPtr hWnd, int nIndex);

        [LibraryImport("user32.dll", EntryPoint = "GetWindowTextLengthW")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial int GetWindowTextLength(IntPtr hWnd);

        [LibraryImport("user32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool GetWindowRect(IntPtr hWnd, out Rect lpRect);

        [LibraryImport("user32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool GetWindowPlacement(IntPtr hWnd, ref WindowPlacement lpwndpl);

        [LibraryImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [LibraryImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial IntPtr GetDesktopWindow();

        [LibraryImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial IntPtr GetShellWindow();

        [LibraryImport("dwmapi.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out int pvAttribute, int cbAttribute);
    }
}
