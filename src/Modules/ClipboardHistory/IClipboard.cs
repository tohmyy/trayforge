namespace Trayforge.Modules.ClipboardHistory;

/// <summary>
/// Plain-text view of the clipboard. Data that is not text is reported as no text.
/// </summary>
public interface IClipboard
{
    /// <summary>
    /// Unicode text currently on the clipboard, or null when the clipboard has no text.
    /// </summary>
    string? ReadText();

    /// <summary>Replaces the clipboard contents with <paramref name="text"/>.</summary>
    void WriteText(string text);
}
