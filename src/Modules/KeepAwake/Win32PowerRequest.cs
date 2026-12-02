using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Trayforge.Modules.KeepAwake;

public sealed partial class Win32PowerRequest : IPowerRequest
{
    public void Apply(AwakeRequirements requirements)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Keep Awake uses SetThreadExecutionState, which is only available on Windows.");
        }

        ApplyNative(ExecutionStateMapping.ToNative(requirements), "Windows rejected the keep-awake request.");
    }

    public void Release()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        ApplyNative(ExecutionStateMapping.ClearValue, "Windows rejected the request to allow sleep again.");
    }

    [SupportedOSPlatform("windows")]
    private static void ApplyNative(uint nativeFlags, string failureMessage)
    {
        var previous = NativeMethods.SetThreadExecutionState(nativeFlags);
        if (previous == 0)
        {
            var error = Marshal.GetLastWin32Error();
            throw new InvalidOperationException($"{failureMessage} Win32 error {error}.");
        }
    }

    [SupportedOSPlatform("windows")]
    private static partial class NativeMethods
    {
        [LibraryImport("kernel32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial uint SetThreadExecutionState(uint esFlags);
    }
}
