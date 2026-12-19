using System.Globalization;

namespace Trayforge.Modules.ColorPicker;

/// <summary>
/// Formats a sampled pixel as <c>#RRGGBB</c> with uppercase hex digits.
/// Parsing accepts the same six digits with or without the leading <c>#</c>, and ignores case.
/// </summary>
public static class ColorHex
{
    public static string Format(ScreenColor color)
        => string.Create(
            CultureInfo.InvariantCulture,
            $"#{color.R:X2}{color.G:X2}{color.B:X2}");

    public static bool TryParse(string? text, out ScreenColor color)
    {
        color = default;
        if (!TryDigits(text, out var digits))
        {
            return false;
        }

        if (!byte.TryParse(digits.AsSpan(0, 2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var red)
            || !byte.TryParse(digits.AsSpan(2, 2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var green)
            || !byte.TryParse(digits.AsSpan(4, 2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var blue))
        {
            return false;
        }

        color = new ScreenColor(red, green, blue);
        return true;
    }

    /// <summary>
    /// Returns the canonical <c>#RRGGBB</c> form when <paramref name="text"/> is a six-digit hex color.
    /// </summary>
    public static bool TryNormalize(string? text, out string hex)
    {
        if (!TryParse(text, out var color))
        {
            hex = string.Empty;
            return false;
        }

        hex = Format(color);
        return true;
    }

    private static bool TryDigits(string? text, out string digits)
    {
        digits = string.Empty;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var value = text.Trim();
        if (value.StartsWith('#'))
        {
            value = value[1..];
        }

        if (value.Length != 6)
        {
            return false;
        }

        digits = value;
        return true;
    }
}
