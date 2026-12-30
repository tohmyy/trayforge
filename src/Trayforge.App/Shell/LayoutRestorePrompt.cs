using Trayforge.Modules.WindowLayouts;

namespace Trayforge.Shell;

/// <summary>
/// WPF dialog that asks which saved layout to restore.
/// </summary>
internal sealed class LayoutRestorePrompt : ILayoutRestorePrompt
{
    public string? AskForLayout(IReadOnlyList<string> layoutNames)
    {
        ArgumentNullException.ThrowIfNull(layoutNames);
        var window = new LayoutRestoreWindow(layoutNames);
        if (window.ShowDialog() != true)
        {
            return null;
        }

        return window.LayoutName;
    }
}
