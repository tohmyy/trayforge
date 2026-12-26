namespace Trayforge.Modules.QuickToggles;

/// <summary>
/// Reads and writes the current-user <c>SystemUsesLightTheme</c> value.
/// A missing value is treated as light, which is the Windows default.
/// </summary>
public static class SystemLightTheme
{
    /// <summary>
    /// The Personalize value that records whether Windows uses the light theme.
    /// </summary>
    public const string ValueName = "SystemUsesLightTheme";

    /// <summary>
    /// True when Windows uses the light theme. A missing value, or any value other than 0, is light.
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
    /// Switches Windows between the light theme and the dark theme.
    /// A missing value is treated as light, so the first toggle writes dark.
    /// </summary>
    public static void Toggle(IThemeRegistry registry) => SetLight(registry, !IsLight(registry));
}
