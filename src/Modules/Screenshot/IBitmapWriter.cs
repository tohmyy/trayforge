namespace Trayforge.Modules.Screenshot;

/// <summary>
/// Writes a captured bitmap as a PNG file.
/// </summary>
public interface IBitmapWriter
{
    void WritePng(string path, CapturedBitmap bitmap);
}
