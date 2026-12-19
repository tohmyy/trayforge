using Trayforge.Modules.ColorPicker;

namespace Trayforge.Shell;

/// <summary>
/// WPF overlay that lets the user click one screen pixel.
/// </summary>
internal sealed class ColorEyedropper : IEyedropper
{
    public bool TryPick(out int x, out int y)
    {
        x = 0;
        y = 0;
        var window = new ColorEyedropperWindow();
        if (window.ShowDialog() != true)
        {
            return false;
        }

        x = window.PixelX;
        y = window.PixelY;
        return true;
    }
}
