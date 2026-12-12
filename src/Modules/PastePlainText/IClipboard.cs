namespace Trayforge.Modules.PastePlainText;

/// <summary>
/// Reads the clipboard and replaces it with Unicode text.
/// <see cref="WriteUnicodeText"/> drops every other format, including RTF and HTML.
/// </summary>
public interface IClipboard
{
    ClipboardContents Read();

    /// <summary>Replaces the clipboard with <paramref name="text"/> as Unicode text only.</summary>
    void WriteUnicodeText(string text);
}
