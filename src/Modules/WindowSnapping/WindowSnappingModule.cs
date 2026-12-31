using Trayforge.Core.Modules;

namespace Trayforge.Modules.WindowSnapping;

/// <summary>
/// While this module is on, hotkeys and tray commands move the foreground window
/// to the left half, right half, or a quarter of the monitor that window is on.
/// Turning the module off unregisters the hotkeys.
/// </summary>
public sealed class WindowSnappingModule : TrayModuleBase
{
    public const string ModuleId = "window-snapping";
    public const string DisplayName = "Window snapping";
    public const string Summary = "Adds hotkeys that move the foreground window to the left half, right half, or a quarter of the monitor it is on. Default hotkeys: Ctrl+Alt+Left, Ctrl+Alt+Right, and Ctrl+Alt+1 through Ctrl+Alt+4 for the four quarters. The same snaps are on the tray menu.";

    private readonly WindowSnappingCommands _commands;
    private readonly ISnapHotkeys _hotkeys;

    public WindowSnappingModule(WindowSnappingCommands commands, ISnapHotkeys hotkeys)
        : base(ModuleId, DisplayName, Summary)
    {
        ArgumentNullException.ThrowIfNull(commands);
        ArgumentNullException.ThrowIfNull(hotkeys);
        _commands = commands;
        _hotkeys = hotkeys;
    }

    protected override void OnEnable(IModuleContext context)
    {
        var ready = false;
        try
        {
            _hotkeys.Pressed += OnHotkeyPressed;
            _hotkeys.Start();
            _commands.SetAvailable(true);
            context.Log.Info(Id, "Snap hotkeys are on. Ctrl+Alt+Left and Ctrl+Alt+Right move the foreground window to a half. Ctrl+Alt+1 through Ctrl+Alt+4 move it to a quarter. The tray menu offers the same snaps.");
            ready = true;
        }
        finally
        {
            if (!ready)
            {
                DetachHotkeys();
            }
        }
    }

    protected override void OnDisable() => DetachHotkeys();

    private void OnHotkeyPressed(object? sender, SnapHotkeyEventArgs e)
    {
        var context = Context;
        try
        {
            _commands.Snap(e.Target);
        }
#pragma warning disable CA1031 // A bad snap must not escape into the hotkey listener.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            context?.Log.ReportError(Id, "Couldn't snap the foreground window.", ex);
        }
    }

    private void DetachHotkeys()
    {
        _commands.SetAvailable(false);
        _hotkeys.Pressed -= OnHotkeyPressed;
        _hotkeys.StopListening();
    }
}
