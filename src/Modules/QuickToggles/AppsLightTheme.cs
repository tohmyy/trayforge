namespace Trayforge.Modules.QuickToggles;

/// <summary>
/// Reads and writes the current-user <c>AppsUseLightTheme</c> value.
/// A missing value is treated as light, which is the Windows default.
/// </summary>
public static class AppsLightTheme
{
    /// <summary>
    /// The Personalize value that records whether apps use the light theme.
    /// </summary>
    public const string ValueName = "AppsUseLightTheme";

    /// <summary>
    /// True when apps use the light theme. A missing value, or any value other than 0, is light.
    /// </summary>
    public static bool IsLight(IThemeRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        return registry.GetDword(ValueName) is not 0;
    }

    /// <summary>
    /// Writes 1 for light and 0 for dark.
    /// </summary>
    public static void SetLight(IThemeRegistry registry, bool light)
    {
        ArgumentNullException.ThrowIfNull(registry);
        registry.SetDword(ValueName, light ? 1 : 0);
    }

    /// <summary>
    /// Switches apps between the light theme and the dark theme.
    /// A missing value is treated as light, so the first toggle writes dark.
    /// </summary>
    public static void Toggle(IThemeRegistry registry) => SetLight(registry, !IsLight(registry));
}
