namespace Trayforge.Modules.ColorPicker;

/// <summary>
/// One eyedropper sample: wait for a pixel, read it, and format the hex color.
/// A cancelled pick returns null and does not read the screen.
/// </summary>
public static class ColorPick
{
    public static string? Sample(IEyedropper eyedropper, IScreenPixelReader reader)
    {
        ArgumentNullException.ThrowIfNull(eyedropper);
        ArgumentNullException.ThrowIfNull(reader);

        if (!eyedropper.TryPick(out var x, out var y))
        {
            return null;
        }

        return ColorHex.Format(reader.ReadPixel(x, y));
    }
}
