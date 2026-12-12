namespace Trayforge.Modules.PastePlainText;

/// <summary>
/// A snapshot of the clipboard. <see cref="UnicodeText"/> is the plain text, when any
/// is present. <see cref="Formats"/> names every format in the snapshot, including rich
/// ones such as RTF and HTML that sit alongside that text.
/// </summary>
public sealed class ClipboardContents
{
    public static ClipboardContents Empty { get; } = new(null, Array.Empty<string>());

    private readonly string[] _formats;

    public ClipboardContents(string? unicodeText, IEnumerable<string> formats)
    {
        ArgumentNullException.ThrowIfNull(formats);
        UnicodeText = unicodeText;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var list = new List<string>();
        foreach (var format in formats)
        {
            if (string.IsNullOrWhiteSpace(format))
            {
                throw new ArgumentException("A clipboard format needs a name.", nameof(formats));
            }

            if (seen.Add(format))
            {
                list.Add(format);
            }
        }

        _formats = list.ToArray();
    }

    /// <summary>Unicode text on the clipboard, or null when there is no text.</summary>
    public string? UnicodeText { get; }

    /// <summary>Formats in this snapshot, without duplicates, in the order they were given.</summary>
    public IReadOnlyList<string> Formats => _formats;

    /// <summary>Clipboard contents that hold <paramref name="text"/> and no other format.</summary>
    public static ClipboardContents UnicodeOnly(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return new ClipboardContents(text, new[] { ClipboardFormat.UnicodeText });
    }
}
