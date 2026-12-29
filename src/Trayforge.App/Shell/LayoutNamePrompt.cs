using Trayforge.Modules.WindowLayouts;

namespace Trayforge.Shell;

/// <summary>
/// WPF dialog that asks for a layout name.
/// </summary>
internal sealed class LayoutNamePrompt : ILayoutNamePrompt
{
    public string? AskForName()
    {
        var window = new LayoutNameWindow();
        if (window.ShowDialog() != true)
        {
            return null;
        }

        return window.LayoutName;
    }
}
