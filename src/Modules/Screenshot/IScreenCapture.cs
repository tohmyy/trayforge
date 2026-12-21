namespace Trayforge.Modules.Screenshot;

/// <summary>
/// Copies a rectangle of the screen into a bitmap. Coordinates are screen pixels.
/// </summary>
public interface IScreenCapture
{
    CapturedBitmap Capture(ScreenRect region);
}
