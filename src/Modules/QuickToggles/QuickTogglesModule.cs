using Trayforge.Core.Modules;

namespace Trayforge.Modules.QuickToggles;

/// <summary>
/// While this module is on, the tray menu shows whether apps use the light theme
/// or the dark theme, and choosing that item switches the current-user setting.
/// Turning the module off leaves the theme as it is.
/// </summary>
public sealed class QuickTogglesModule : TrayModuleBase
{
    public const string ModuleId = "quick-toggles";
    public const string DisplayName = "Quick toggles";
    public const string Summary = "Shows whether apps use the light theme or the dark theme, and switches that setting from the tray menu. A missing value is treated as light.";

    private readonly QuickTogglesCommands _commands;

    public QuickTogglesModule(QuickTogglesCommands commands)
        : base(ModuleId, DisplayName, Summary)
    {
        ArgumentNullException.ThrowIfNull(commands);
        _commands = commands;
    }

    protected override void OnEnable(IModuleContext context)
    {
        context.Log.Info(Id, "App theme is on the tray menu.");
        _commands.SetAvailable(true);
    }

    protected override void OnDisable() => _commands.SetAvailable(false);
}
