namespace Trayforge.Modules.QuickToggles;

/// <summary>
/// The tray command for the app theme.
/// <see cref="IsAvailable"/> is true only while the module is enabled, and
/// <see cref="ToggleAppTheme"/> does nothing while it is false.
/// </summary>
public sealed class QuickTogglesCommands
{
    private readonly IThemeRegistry _registry;

    public QuickTogglesCommands(IThemeRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        _registry = registry;
    }

    public bool IsAvailable { get; private set; }

    /// <summary>
    /// Tray text that shows whether apps currently use the light theme or the dark theme.
    /// A missing registry value is shown as light.
    /// </summary>
    public string AppThemeMenuLabel
        => AppsLightTheme.IsLight(_registry) ? "App theme: Light" : "App theme: Dark";

    internal void SetAvailable(bool available) => IsAvailable = available;

    /// <summary>
    /// Switches the app theme. Does nothing while the module is off.
    /// </summary>
    public void ToggleAppTheme()
    {
        if (!IsAvailable)
        {
            return;
        }

        AppsLightTheme.Toggle(_registry);
    }
}
