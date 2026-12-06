using Microsoft.Win32;
using Trayforge.Core.Shell;

namespace Trayforge.Shell;

/// <summary>
/// Reads and writes <c>HKCU\Software\Microsoft\Windows\CurrentVersion\Run</c> for the signed-in user.
/// </summary>
internal sealed class CurrentUserRunKey : IStartupRunKey
{
    internal const string SubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public string? GetValue(string valueName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(valueName);
        using var key = OpenExisting(writable: false);
        return key?.GetValue(valueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
    }

    public void SetValue(string valueName, string command)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(valueName);
        ArgumentException.ThrowIfNullOrWhiteSpace(command);
        EnsureWindows();
        using var key = Registry.CurrentUser.CreateSubKey(SubKeyPath, writable: true)
            ?? throw new InvalidOperationException("Windows did not open the Run key.");
        key.SetValue(valueName, command, RegistryValueKind.String);
    }

    public void DeleteValue(string valueName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(valueName);
        using var key = OpenExisting(writable: true);
        key?.DeleteValue(valueName, throwOnMissingValue: false);
    }

    private static RegistryKey? OpenExisting(bool writable)
    {
        EnsureWindows();
        return Registry.CurrentUser.OpenSubKey(SubKeyPath, writable);
    }

    private static void EnsureWindows()
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("The per-user Run key is only available on Windows.");
        }
    }
}
