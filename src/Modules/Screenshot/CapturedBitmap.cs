namespace Trayforge.Modules.Screenshot;

/// <summary>
/// A top-down 32-bit bitmap. Pixels are BGRA, four bytes each, row-major.
/// </summary>
public sealed class CapturedBitmap
{
    public CapturedBitmap(int width, int height, byte[] pixels)
    {
        ArgumentNullException.ThrowIfNull(pixels);
        if (width <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "A bitmap needs a positive width.");
        }

        if (height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(height), "A bitmap needs a positive height.");
        }

        var expected = checked(width * height * 4);
        if (pixels.Length != expected)
        {
            throw new ArgumentException(
                "Pixel data must be width × height × 4 BGRA bytes.",
                nameof(pixels));
        }

        Width = width;
        Height = height;
        Pixels = pixels;
    }

    public int Width { get; }

    public int Height { get; }

    /// <summary>BGRA bytes, top-down, tightly packed.</summary>
    public ReadOnlyMemory<byte> Pixels { get; }
}
