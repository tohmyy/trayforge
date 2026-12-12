namespace Trayforge.Modules.PastePlainText;

/// <summary>
/// Turns clipboard contents into Unicode text with every other format removed.
/// An empty clipboard, or one with no text, has nothing to paste.
/// </summary>
public static class PlainTextConversion
{
    /// <summary>
    /// Unicode text copied from <paramref name="contents"/>, with rich formats such as
    /// RTF and HTML removed. Returns null when <paramref name="contents"/> has no text.
    /// </summary>
    public static ClipboardContents? ToPlainText(ClipboardContents contents)
    {
        ArgumentNullException.ThrowIfNull(contents);
        if (string.IsNullOrEmpty(contents.UnicodeText))
        {
            return null;
        }

        return ClipboardContents.UnicodeOnly(contents.UnicodeText);
    }
}
