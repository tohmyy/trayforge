namespace Trayforge.Modules.Screenshot;

/// <summary>
/// Writes an annotated capture to the clipboard as an image.
/// </summary>
public interface IImageClipboard
{
    void WriteBitmap(CapturedBitmap bitmap);
}
