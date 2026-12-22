using Trayforge.Core.Modules;

namespace Trayforge.Modules.Screenshot;

/// <summary>
/// While this module is on, the tray menu offers a full-screen capture and a dragged-region
/// capture. Each capture is saved as a PNG under Pictures\Trayforge, then an annotation
/// window opens. Turning the module off leaves those files where they are.
/// </summary>
public sealed class ScreenshotModule : TrayModuleBase
{
    public const string ModuleId = "screenshot";
    public const string DisplayName = "Screenshot";
    public const string Summary = "Adds tray commands that capture the full virtual screen or a dragged region to a PNG under Pictures\\Trayforge. After a capture, annotate with pen, arrow, rectangle, or text, then save or copy. Esc cancels a region capture.";

    private readonly ScreenshotCommands _commands;

    public ScreenshotModule(ScreenshotCommands commands)
        : base(ModuleId, DisplayName, Summary)
    {
        ArgumentNullException.ThrowIfNull(commands);
        _commands = commands;
    }

    protected override void OnEnable(IModuleContext context)
    {
        _commands.SetAvailable(true);
        context.Log.Info(Id, "Capture full screen and Capture region are on the tray menu. PNG files are saved under Pictures\\Trayforge, then the annotation window opens.");
    }

    protected override void OnDisable() => _commands.SetAvailable(false);
}
