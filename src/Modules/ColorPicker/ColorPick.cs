namespace Trayforge.Modules.ColorPicker;

/// <summary>
/// One eyedropper sample: wait for a pixel and read it.
/// A cancelled pick returns null and does not read the screen.
/// </summary>
public static class ColorPick
{
    public static ScreenColor? Sample(IEyedropper eyedropper, IScreenPixelReader reader)
    {
        ArgumentNullException.ThrowIfNull(eyedropper);
        ArgumentNullException.ThrowIfNull(reader);

        if (!eyedropper.TryPick(out var x, out var y))
        {
            return null;
        }

        return reader.ReadPixel(x, y);
    }
}
