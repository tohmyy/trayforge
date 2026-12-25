using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32;

namespace Trayforge.Modules.QuickToggles;

/// <summary>
/// Reads and writes <c>HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize</c>
/// for the signed-in user.
/// </summary>
public sealed partial class Win32ThemeRegistry : IThemeRegistry
{
    internal const string SubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    private const uint HwndBroadcast = 0xffff;
    private const uint WmSettingChange = 0x001A;
    private const uint SmtoAbortIfHung = 0x0002;

    public int? GetDword(string valueName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(valueName);
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "The app theme is stored in the current-user registry, which is only available on Windows.");
        }

        return GetDwordNative(valueName);
    }

    public void SetDword(string valueName, int value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(valueName);
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "The app theme is stored in the current-user registry, which is only available on Windows.");
        }

        SetDwordNative(valueName, value);
    }

    [SupportedOSPlatform("windows")]
    private static int? GetDwordNative(string valueName)
    {
        using var key = Registry.CurrentUser.OpenSubKey(SubKeyPath, writable: false);
        return key?.GetValue(valueName) is int number ? number : null;
    }

    [SupportedOSPlatform("windows")]
    private static void SetDwordNative(string valueName, int value)
    {
        using var key = Registry.CurrentUser.CreateSubKey(SubKeyPath, writable: true)
            ?? throw new InvalidOperationException("Windows did not open the Personalize key.");
        key.SetValue(valueName, value, RegistryValueKind.DWord);
        NotifyThemeChanged();
    }

    [SupportedOSPlatform("windows")]
    private static void NotifyThemeChanged()
    {
        _ = NativeMethods.SendMessageTimeout(
            HwndBroadcast,
            WmSettingChange,
            UIntPtr.Zero,
            "ImmersiveColorSet",
            SmtoAbortIfHung,
            5000,
            out _);
    }

    [SupportedOSPlatform("windows")]
    private static partial class NativeMethods
    {
        [LibraryImport("user32.dll", EntryPoint = "SendMessageTimeoutW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial nint SendMessageTimeout(
            nuint hWnd,
            uint msg,
            UIntPtr wParam,
            string lParam,
            uint flags,
            uint timeout,
            out nuint result);
    }
}
