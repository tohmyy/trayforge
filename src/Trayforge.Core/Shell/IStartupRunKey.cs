namespace Trayforge.Core.Shell;

/// <summary>
/// The current user's Run key, which Windows reads at sign-in.
/// The Windows implementation uses <c>HKCU\Software\Microsoft\Windows\CurrentVersion\Run</c>.
/// Tests use a stand-in.
/// </summary>
public interface IStartupRunKey
{
    /// <summary>
    /// The command stored under <paramref name="valueName"/>, or null when that value is absent.
    /// </summary>
    string? GetValue(string valueName);

    /// <summary>
    /// Creates or replaces the command stored under <paramref name="valueName"/>.
    /// A value that is already present is overwritten.
    /// </summary>
    void SetValue(string valueName, string command);

    /// <summary>
    /// Removes the value named <paramref name="valueName"/>.
    /// No effect when the value is already absent.
    /// </summary>
    void DeleteValue(string valueName);
}
