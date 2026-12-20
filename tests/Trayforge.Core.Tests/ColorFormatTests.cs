using Trayforge.Modules.ColorPicker;

namespace Trayforge.Core.Tests;

public class ColorFormatTests
{
    [Theory]
    [InlineData(0, 0, 0, "rgb(0, 0, 0)")]
    [InlineData(255, 255, 255, "rgb(255, 255, 255)")]
    [InlineData(128, 128, 128, "rgb(128, 128, 128)")]
    [InlineData(196, 85, 26, "rgb(196, 85, 26)")]
    [InlineData(1, 2, 3, "rgb(1, 2, 3)")]
    public void Rgb_formatting_uses_decimal_channels(byte red, byte green, byte blue, string expected)
    {
        Assert.Equal(expected, ColorRgb.Format(new ScreenColor(red, green, blue)));
    }

    [Theory]
    [InlineData(0, 0, 0, "hsl(0, 0%, 0%)")]
    [InlineData(255, 255, 255, "hsl(0, 0%, 100%)")]
    [InlineData(128, 128, 128, "hsl(0, 0%, 50%)")]
    [InlineData(196, 85, 26, "hsl(21, 77%, 44%)")]
    [InlineData(255, 0, 0, "hsl(0, 100%, 50%)")]
    [InlineData(0, 255, 0, "hsl(120, 100%, 50%)")]
    [InlineData(0, 0, 255, "hsl(240, 100%, 50%)")]
    public void Hsl_formatting_rounds_hue_saturation_and_lightness(byte red, byte green, byte blue, string expected)
    {
        var color = new ScreenColor(red, green, blue);
        Assert.Equal(expected, ColorHsl.Format(color));
        ColorHsl.ToHsl(color, out var hue, out var saturation, out var lightness);
        Assert.InRange(hue, 0, 359);
        Assert.InRange(saturation, 0, 100);
        Assert.InRange(lightness, 0, 100);
    }

    [Theory]
    [InlineData(0, 0, 0, ColorFormat.Hex, "#000000")]
    [InlineData(255, 255, 255, ColorFormat.Hex, "#FFFFFF")]
    [InlineData(128, 128, 128, ColorFormat.Hex, "#808080")]
    [InlineData(0, 0, 0, ColorFormat.Rgb, "rgb(0, 0, 0)")]
    [InlineData(255, 255, 255, ColorFormat.Rgb, "rgb(255, 255, 255)")]
    [InlineData(128, 128, 128, ColorFormat.Rgb, "rgb(128, 128, 128)")]
    [InlineData(0, 0, 0, ColorFormat.Hsl, "hsl(0, 0%, 0%)")]
    [InlineData(255, 255, 255, ColorFormat.Hsl, "hsl(0, 0%, 100%)")]
    [InlineData(128, 128, 128, ColorFormat.Hsl, "hsl(0, 0%, 50%)")]
    public void Formatter_covers_black_white_and_mid_gray(byte red, byte green, byte blue, ColorFormat format, string expected)
    {
        Assert.Equal(expected, ColorFormats.Format(new ScreenColor(red, green, blue), format));
    }

    [Theory]
    [InlineData("hex", ColorFormat.Hex)]
    [InlineData("RGB", ColorFormat.Rgb)]
    [InlineData("  hsl  ", ColorFormat.Hsl)]
    public void Format_names_ignore_case_and_space(string text, ColorFormat expected)
    {
        Assert.True(ColorFormats.TryParse(text, out var format));
        Assert.Equal(expected, format);
        Assert.Equal(expected, ColorFormats.ParseOrDefault(text));
        Assert.Equal(ColorFormats.Name(expected), ColorFormats.Name(format));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("cmyk")]
    [InlineData("#hex")]
    public void Unknown_format_names_fall_back_to_hex(string? text)
    {
        Assert.False(ColorFormats.TryParse(text, out var format));
        Assert.Equal(ColorFormat.Hex, format);
        Assert.Equal(ColorFormat.Hex, ColorFormats.ParseOrDefault(text));
    }

    [Fact]
    public void Labels_match_the_three_copy_formats()
    {
        Assert.Equal("Hex", ColorFormats.Label(ColorFormat.Hex));
        Assert.Equal("RGB", ColorFormats.Label(ColorFormat.Rgb));
        Assert.Equal("HSL", ColorFormats.Label(ColorFormat.Hsl));
        Assert.True(ColorFormats.IsDefined(ColorFormat.Hex));
        Assert.False(ColorFormats.IsDefined((ColorFormat)9));
        Assert.Equal("#C4551A", ColorFormats.Format(new ScreenColor(196, 85, 26), (ColorFormat)9));
    }
}
