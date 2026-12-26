using Trayforge.Core.Modules;

namespace Trayforge.Modules.QuickToggles;

/// <summary>
/// While this module is on, the tray menu can show whether apps and Windows use
/// the light theme or the dark theme, and choosing an item switches that setting.
/// Each toggle has its own show setting. Turning the module off leaves the theme as it is.
/// </summary>
public sealed class QuickTogglesModule : TrayModuleBase
{
    public const string ModuleId = "quick-toggles";
    public const string DisplayName = "Quick toggles";
    public const string Summary = "Shows whether apps and Windows use the light theme or the dark theme, and switches those settings from the tray menu. Each toggle can be hidden. A missing value is treated as light.";
    public const string ShowAppThemeSetting = "showAppTheme";
    public const string ShowSystemThemeSetting = "showSystemTheme";

    private readonly QuickTogglesCommands _commands;

    public QuickTogglesModule(QuickTogglesCommands commands)
        : base(ModuleId, DisplayName, Summary)
    {
        ArgumentNullException.ThrowIfNull(commands);
        _commands = commands;
    }

    protected override void OnEnable(IModuleContext context)
    {
        ApplyVisibility(context);
        context.Log.Info(Id, "Quick toggles are on the tray menu.");
        _commands.SetAvailable(true);
    }

    protected override void OnDisable()
    {
        _commands.SetAvailable(false);
        _commands.SetVisibility(showAppTheme: true, showSystemTheme: true);
    }

    protected override void OnSettingsUpdated(IModuleContext context) => ApplyVisibility(context);

    private void ApplyVisibility(IModuleContext context)
    {
        var showAppTheme = context.Settings.GetBoolean(Id, ShowAppThemeSetting, defaultValue: true);
        var showSystemTheme = context.Settings.GetBoolean(Id, ShowSystemThemeSetting, defaultValue: true);
        _commands.SetVisibility(showAppTheme, showSystemTheme);
    }
}
