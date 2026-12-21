using Trayforge.Modules.Screenshot;

namespace Trayforge.Shell;

/// <summary>
/// WPF overlay that lets the user drag a screen region.
/// </summary>
internal sealed class ScreenshotRegionPicker : IRegionPicker
{
    public bool TryPick(out ScreenRect region)
    {
        region = default;
        var window = new ScreenshotRegionWindow();
        if (window.ShowDialog() != true)
        {
            return false;
        }

        region = window.Region;
        return region.HasArea;
    }
}
