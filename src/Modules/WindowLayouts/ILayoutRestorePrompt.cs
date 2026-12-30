namespace Trayforge.Modules.WindowLayouts;

/// <summary>
/// Asks the user which saved layout to restore. Returns null when the user cancels
/// or there is nothing to restore.
/// </summary>
public interface ILayoutRestorePrompt
{
    string? AskForLayout(IReadOnlyList<string> layoutNames);
}
