namespace Trayforge.Modules.ColorPicker;

/// <summary>
/// Clipboard text formats the color picker can copy.
/// </summary>
public enum ColorFormat
{
    Hex = 0,
    Rgb = 1,
    Hsl = 2
}

/// <summary>
/// Names and formatting for <see cref="ColorFormat"/>.
/// Unknown or blank names fall back to hex, which is the default.
/// </summary>
public static class ColorFormats
{
    public const string HexName = "hex";
    public const string RgbName = "rgb";
    public const string HslName = "hsl";

    public static ColorFormat Default => ColorFormat.Hex;

    public static string Format(ScreenColor color, ColorFormat format)
        => format switch
        {
            ColorFormat.Rgb => ColorRgb.Format(color),
            ColorFormat.Hsl => ColorHsl.Format(color),
            _ => ColorHex.Format(color)
        };

    public static string Name(ColorFormat format)
        => format switch
        {
            ColorFormat.Rgb => RgbName,
            ColorFormat.Hsl => HslName,
            _ => HexName
        };

    public static string Label(ColorFormat format)
        => format switch
        {
            ColorFormat.Rgb => "RGB",
            ColorFormat.Hsl => "HSL",
            _ => "Hex"
        };

    /// <summary>
    /// Reads <c>hex</c>, <c>rgb</c>, or <c>hsl</c>. Matching ignores case and surrounding space.
    /// </summary>
    public static bool TryParse(string? text, out ColorFormat format)
    {
        format = Default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var value = text.Trim();
        if (value.Equals(HexName, StringComparison.OrdinalIgnoreCase))
        {
            format = ColorFormat.Hex;
            return true;
        }

        if (value.Equals(RgbName, StringComparison.OrdinalIgnoreCase))
        {
            format = ColorFormat.Rgb;
            return true;
        }

        if (value.Equals(HslName, StringComparison.OrdinalIgnoreCase))
        {
            format = ColorFormat.Hsl;
            return true;
        }

        return false;
    }

    public static ColorFormat ParseOrDefault(string? text)
        => TryParse(text, out var format) ? format : Default;

    public static bool IsDefined(ColorFormat format)
        => format is ColorFormat.Hex or ColorFormat.Rgb or ColorFormat.Hsl;
}
