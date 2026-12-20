using Trayforge.Core.Modules;

namespace Trayforge.Modules.ColorPicker;

/// <summary>
/// While this module is on, the tray menu offers an eyedropper that reads one screen
/// pixel and copies its color as hex, RGB, or HSL. The last format used and the last
/// few colors stay in the module folder so one can be copied again. Turning the
/// module off leaves that list and the format where they are.
/// </summary>
public sealed class ColorPickerModule : TrayModuleBase
{
    public const string ModuleId = "color-picker";
    public const string DisplayName = "Color picker";
    public const string Summary = "Adds a tray command that reads one screen pixel and copies its color as hex, RGB, or HSL. The last format used and the last few colors are kept in this module's folder so you can copy one again. Esc cancels a pick.";

    private readonly ColorPickerCommands _commands;
    private readonly ColorPickerStore _store;

    public ColorPickerModule(ColorPickerCommands commands, ColorPickerStore store)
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
        context.Log.Info(Id, "Pick a color is on the tray menu. Recent colors and the last copy format stay in this module's folder.");
    }

    protected override void OnDisable() => _commands.SetAvailable(false);
}
