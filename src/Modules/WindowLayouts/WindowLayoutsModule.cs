using Trayforge.Core.Modules;

namespace Trayforge.Modules.WindowLayouts;

/// <summary>
/// While this module is on, the tray menu offers Save layout… and Restore layout….
/// Save asks for a name and records the bounds and process name of visible top-level
/// windows in the module folder. A minimized window is stored and marked minimized.
/// Restore moves running windows whose process name matches a saved layout and
/// reports how many saved windows were skipped because that process was not running.
/// Turning the module off leaves saved layouts where they are.
/// </summary>
public sealed class WindowLayoutsModule : TrayModuleBase
{
    public const string ModuleId = "window-layouts";
    public const string DisplayName = "Window layouts";
    public const string Summary = "Adds tray commands that save and restore named window layouts. Save layout asks for a name and records the bounds and process name of visible top-level windows. Restore layout moves windows whose process name matches and reports how many were skipped.";

    private readonly WindowLayoutsCommands _commands;
    private readonly WindowLayoutStore _store;

    public WindowLayoutsModule(WindowLayoutsCommands commands, WindowLayoutStore store)
        : base(ModuleId, DisplayName, Summary)
    {
        ArgumentNullException.ThrowIfNull(commands);
        ArgumentNullException.ThrowIfNull(store);
        _commands = commands;
        _store = store;
    }

    protected override void OnEnable(IModuleContext context)
    {
        context.PrepareStorageDirectory();
        _store.Reload();
        if (_store.LoadProblem is string problem)
        {
            context.Log.ReportError(Id, problem);
        }

        _commands.SetAvailable(true);
        context.Log.Info(Id, "Save layout and Restore layout are on the tray menu. Named layouts stay in this module's folder.");
    }

    protected override void OnDisable() => _commands.SetAvailable(false);
}
