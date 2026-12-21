using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Trayforge.Modules.Screenshot;

/// <summary>
/// Reads the virtual screen with <c>GetSystemMetrics</c>.
/// </summary>
public sealed partial class Win32ScreenBounds : IScreenBounds
{
    private const int SmXVirtualScreen = 76;
    private const int SmYVirtualScreen = 77;
    private const int SmCxVirtualScreen = 78;
    private const int SmCyVirtualScreen = 79;

    public ScreenRect GetVirtualScreen()
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Screenshot bounds are read only on Windows.");
        }

        return GetVirtualScreenNative();
    }

    [SupportedOSPlatform("windows")]
    private static ScreenRect GetVirtualScreenNative()
    {
        var left = NativeMethods.GetSystemMetrics(SmXVirtualScreen);
        var top = NativeMethods.GetSystemMetrics(SmYVirtualScreen);
        var width = NativeMethods.GetSystemMetrics(SmCxVirtualScreen);
        var height = NativeMethods.GetSystemMetrics(SmCyVirtualScreen);
        if (width <= 0 || height <= 0)
        {
            throw new InvalidOperationException(
                "Couldn't read the virtual screen. Win32 error " + Marshal.GetLastWin32Error() + ".");
        }

        return new ScreenRect(left, top, width, height);
    }

    [SupportedOSPlatform("windows")]
    private static partial class NativeMethods
    {
        [LibraryImport("user32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial int GetSystemMetrics(int nIndex);
    }
}
