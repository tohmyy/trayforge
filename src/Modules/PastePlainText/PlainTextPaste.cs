namespace Trayforge.Modules.PastePlainText;

/// <summary>
/// Reads the clipboard, writes it back as Unicode text, then sends a paste.
/// When there is no text, neither the clipboard nor the keystroke is touched.
/// </summary>
public static class PlainTextPaste
{
    /// <summary>
    /// Rewrites the clipboard as Unicode text and sends a paste.
    /// Returns false when the clipboard has no text, and then does not write or paste.
    /// The paste is sent only after the rewrite has succeeded.
    /// </summary>
    public static bool TryPaste(IClipboard clipboard, IPasteKeystroke paste)
    {
        ArgumentNullException.ThrowIfNull(clipboard);
        ArgumentNullException.ThrowIfNull(paste);

        var plain = PlainTextConversion.ToPlainText(clipboard.Read());
        if (plain?.UnicodeText is not { Length: > 0 } text)
        {
            return false;
        }

        clipboard.WriteUnicodeText(text);
        paste.SendPaste();
        return true;
    }
}
