namespace Trayforge.Modules.WindowLayouts;

/// <summary>
/// Asks the user for a layout name. Returns null when the user cancels.
/// </summary>
public interface ILayoutNamePrompt
{
    string? AskForName();
}
