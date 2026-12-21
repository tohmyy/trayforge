namespace Trayforge.Modules.Screenshot;

/// <summary>
/// Writes a captured bitmap as an RGB PNG.
/// </summary>
public sealed class PngBitmapWriter : IBitmapWriter
{
    public void WritePng(string path, CapturedBitmap bitmap)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException("A PNG path is required.", nameof(path));
        }

        ArgumentNullException.ThrowIfNull(bitmap);

        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllBytes(path, PngEncoder.EncodeRgb(bitmap));
    }
}
