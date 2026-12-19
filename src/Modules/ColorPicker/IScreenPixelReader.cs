namespace Trayforge.Modules.ColorPicker;

/// <summary>
/// Reads one pixel from the screen. Coordinates are screen pixels.
/// </summary>
public interface IScreenPixelReader
{
    ScreenColor ReadPixel(int x, int y);
}
