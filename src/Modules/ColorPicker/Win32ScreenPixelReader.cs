using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Trayforge.Modules.ColorPicker;

/// <summary>
/// Reads one screen pixel with <c>GetPixel</c> on the desktop device context.
/// </summary>
public sealed partial class Win32ScreenPixelReader : IScreenPixelReader
{
    private const uint ClrInvalid = 0xFFFFFFFF;

    public ScreenColor ReadPixel(int x, int y)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "The color picker reads a screen pixel only on Windows.");
        }

        return ReadPixelNative(x, y);
    }

    [SupportedOSPlatform("windows")]
    private static ScreenColor ReadPixelNative(int x, int y)
    {
        var hdc = NativeMethods.GetDC(IntPtr.Zero);
        if (hdc == IntPtr.Zero)
        {
            throw new InvalidOperationException(
                "Couldn't read the screen. Win32 error " + Marshal.GetLastWin32Error() + ".");
        }

        try
        {
            var pixel = NativeMethods.GetPixel(hdc, x, y);
            if (pixel == ClrInvalid)
            {
                throw new InvalidOperationException("Couldn't read the color of that pixel.");
            }

            var red = (byte)(pixel & 0xFF);
            var green = (byte)((pixel >> 8) & 0xFF);
            var blue = (byte)((pixel >> 16) & 0xFF);
            return new ScreenColor(red, green, blue);
        }
        finally
        {
            NativeMethods.ReleaseDC(IntPtr.Zero, hdc);
        }
    }

    [SupportedOSPlatform("windows")]
    private static partial class NativeMethods
    {
        [LibraryImport("user32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial IntPtr GetDC(IntPtr hWnd);

        [LibraryImport("user32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [LibraryImport("gdi32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial uint GetPixel(IntPtr hdc, int x, int y);
    }
}
