using System.Globalization;

namespace Trayforge.Modules.ColorPicker;

/// <summary>
/// Converts a sampled pixel to HSL and formats it as <c>hsl(H, S%, L%)</c>.
/// Hue is degrees from 0 to 359. Saturation and lightness are percentages from 0 to 100.
/// Each value is rounded to the nearest integer, with halves away from zero.
/// A gray, including black and white, uses hue 0 and saturation 0.
/// </summary>
public static class ColorHsl
{
    public static string Format(ScreenColor color)
    {
        ToHsl(color, out var hue, out var saturation, out var lightness);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"hsl({hue}, {saturation}%, {lightness}%)");
    }

    /// <summary>
    /// Converts <paramref name="color"/> to rounded HSL channels.
    /// </summary>
    public static void ToHsl(ScreenColor color, out int hue, out int saturation, out int lightness)
    {
        var red = color.R / 255.0;
        var green = color.G / 255.0;
        var blue = color.B / 255.0;
        var max = Math.Max(red, Math.Max(green, blue));
        var min = Math.Min(red, Math.Min(green, blue));
        var lightnessValue = (max + min) / 2.0;

        double hueValue;
        double saturationValue;
        if (max == min)
        {
            hueValue = 0;
            saturationValue = 0;
        }
        else
        {
            var delta = max - min;
            saturationValue = lightnessValue > 0.5
                ? delta / (2.0 - max - min)
                : delta / (max + min);

            if (max == red)
            {
                hueValue = ((green - blue) / delta) + (green < blue ? 6.0 : 0.0);
            }
            else if (max == green)
            {
                hueValue = ((blue - red) / delta) + 2.0;
            }
            else
            {
                hueValue = ((red - green) / delta) + 4.0;
            }

            hueValue /= 6.0;
        }

        hue = RoundChannel(hueValue * 360.0);
        if (hue == 360)
        {
            hue = 0;
        }

        saturation = ClampPercent(RoundChannel(saturationValue * 100.0));
        lightness = ClampPercent(RoundChannel(lightnessValue * 100.0));
    }

    private static int RoundChannel(double value)
        => (int)Math.Round(value, MidpointRounding.AwayFromZero);

    private static int ClampPercent(int value)
    {
        if (value < 0)
        {
            return 0;
        }

        return value > 100 ? 100 : value;
    }
}
