namespace Trayforge.Modules.QuickToggles;

/// <summary>
/// Tray commands for the app theme and the system theme.
/// <see cref="IsAvailable"/> is true only while the module is enabled.
/// A hidden toggle is omitted from <see cref="MenuItems"/>, and its command does nothing.
/// </summary>
public sealed class QuickTogglesCommands
{
    private readonly IThemeRegistry _registry;
    private bool _showAppTheme = true;
    private bool _showSystemTheme = true;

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
    public string AppThemeMenuLabel => QuickTogglesMenu.AppThemeLabel(_registry);

    /// <summary>
    /// Tray text that shows whether Windows currently uses the light theme or the dark theme.
    /// A missing registry value is shown as light.
    /// </summary>
    public string SystemThemeMenuLabel => QuickTogglesMenu.SystemThemeLabel(_registry);

    /// <summary>
    /// Visible tray items. Empty while the module is off. A hidden toggle is omitted.
    /// </summary>
    public IReadOnlyList<QuickTogglesMenuItem> MenuItems
        => QuickTogglesMenu.Build(_registry, IsAvailable, _showAppTheme, _showSystemTheme);

    internal void SetAvailable(bool available) => IsAvailable = available;

    internal void SetVisibility(bool showAppTheme, bool showSystemTheme)
    {
        _showAppTheme = showAppTheme;
        _showSystemTheme = showSystemTheme;
    }

    /// <summary>
    /// Switches the app theme. Does nothing while the module is off or the toggle is hidden.
    /// </summary>
    public void ToggleAppTheme()
    {
        if (!IsAvailable || !_showAppTheme)
        {
            return;
        }

        AppsLightTheme.Toggle(_registry);
    }

    /// <summary>
    /// Switches the system theme. Does nothing while the module is off or the toggle is hidden.
    /// </summary>
    public void ToggleSystemTheme()
    {
        if (!IsAvailable || !_showSystemTheme)
        {
            return;
        }

        SystemLightTheme.Toggle(_registry);
    }
}
