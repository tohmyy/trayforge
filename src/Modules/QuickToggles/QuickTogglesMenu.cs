namespace Trayforge.Modules.QuickToggles;

/// <summary>
/// One visible quick-toggles item. Hidden toggles are omitted from the list
/// and the registry is left unchanged.
/// </summary>
public sealed class QuickTogglesMenuItem
{
    public QuickTogglesMenuItem(string id, string label)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("A menu item needs an id.", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(label))
        {
            throw new ArgumentException("A menu item needs a label.", nameof(label));
        }

        Id = id.Trim();
        Label = label.Trim();
    }

    public string Id { get; }

    public string Label { get; }
}

/// <summary>
/// Builds the tray items for the app theme and the system theme.
/// </summary>
public static class QuickTogglesMenu
{
    public const string AppThemeId = "app-theme";

    public const string SystemThemeId = "system-theme";

    /// <summary>
    /// Visible items while the module is on. A hidden toggle is left out.
    /// </summary>
    public static IReadOnlyList<QuickTogglesMenuItem> Build(
        IThemeRegistry registry,
        bool available,
        bool showAppTheme,
        bool showSystemTheme)
    {
        ArgumentNullException.ThrowIfNull(registry);
        if (!available)
        {
            return Array.Empty<QuickTogglesMenuItem>();
        }

        var items = new List<QuickTogglesMenuItem>(2);
        if (showAppTheme)
        {
            items.Add(new QuickTogglesMenuItem(AppThemeId, AppThemeLabel(registry)));
        }

        if (showSystemTheme)
        {
            items.Add(new QuickTogglesMenuItem(SystemThemeId, SystemThemeLabel(registry)));
        }

        return items;
    }

    public static string AppThemeLabel(IThemeRegistry registry)
        => AppsLightTheme.IsLight(registry) ? "App theme: Light" : "App theme: Dark";

    public static string SystemThemeLabel(IThemeRegistry registry)
        => SystemLightTheme.IsLight(registry) ? "System theme: Light" : "System theme: Dark";
}
