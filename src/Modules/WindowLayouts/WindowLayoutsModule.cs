using Trayforge.Core.Modules;

namespace Trayforge.Modules.WindowLayouts;

/// <summary>
/// While this module is on, the tray menu offers Save layout…. That command asks
/// for a name and records the bounds and process name of visible top-level windows
/// in the module folder. A minimized window is stored and marked minimized.
/// Turning the module off leaves saved layouts where they are.
/// </summary>
public sealed class WindowLayoutsModule : TrayModuleBase
{
    public const string ModuleId = "window-layouts";
    public const string DisplayName = "Window layouts";
    public const string Summary = "Adds a tray command that records the bounds and process name of visible top-level windows as a named layout. Save layout asks for a name. A minimized window is stored and marked minimized.";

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
        context.Log.Info(Id, "Save layout is on the tray menu. Named layouts stay in this module's folder.");
    }

    protected override void OnDisable() => _commands.SetAvailable(false);
}
