namespace Trayforge.Modules.QuickToggles;

/// <summary>
/// Current-user theme values under
/// <c>HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize</c>.
/// Tests use a stand-in.
/// </summary>
public interface IThemeRegistry
{
    /// <summary>
    /// The DWORD stored under <paramref name="valueName"/>, or null when that value is absent.
    /// </summary>
    int? GetDword(string valueName);

    /// <summary>
    /// Creates or replaces the DWORD stored under <paramref name="valueName"/>.
    /// A value that is already present is overwritten.
    /// </summary>
    void SetDword(string valueName, int value);
}
