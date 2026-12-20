using System.Globalization;

namespace Trayforge.Modules.ColorPicker;

/// <summary>
/// Formats a sampled pixel as <c>rgb(R, G, B)</c> with decimal channels from 0 to 255.
/// </summary>
public static class ColorRgb
{
    public static string Format(ScreenColor color)
        => string.Create(
            CultureInfo.InvariantCulture,
            $"rgb({color.R}, {color.G}, {color.B})");
}
