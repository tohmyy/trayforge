using Trayforge.Core.Modules;

namespace Trayforge.Modules.PastePlainText;

/// <summary>
/// While this module is on, the tray menu offers a command that pastes the clipboard
/// as plain text into the foreground window.
/// </summary>
public sealed class PastePlainTextModule : TrayModuleBase
{
    public const string ModuleId = "paste-plain-text";
    public const string DisplayName = "Paste as plain text";
    public const string Summary = "Adds a tray command that copies the clipboard back as plain text and pastes it into the foreground window. Formatting such as RTF and HTML is removed. An empty clipboard is left as it is.";

    private readonly PastePlainTextCommands _commands;

    public PastePlainTextModule(PastePlainTextCommands commands)
        : base(ModuleId, DisplayName, Summary)
    {
        ArgumentNullException.ThrowIfNull(commands);
        _commands = commands;
    }

    protected override void OnEnable(IModuleContext context)
    {
        context.Log.Info(Id, "Paste as plain text is on the tray menu.");
        _commands.SetAvailable(true);
    }

    protected override void OnDisable() => _commands.SetAvailable(false);
}
