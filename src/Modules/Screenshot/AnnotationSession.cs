namespace Trayforge.Modules.Screenshot;

/// <summary>
/// One annotation pass over a capture that is already on disk.
/// Save writes the rendered image over that file. Copy puts the rendered image on the clipboard
/// and leaves the file as it was.
/// </summary>
public sealed class AnnotationSession
{
    private readonly IBitmapWriter _writer;
    private readonly IImageClipboard _clipboard;

    public AnnotationSession(
        string path,
        CapturedBitmap source,
        IBitmapWriter writer,
        IImageClipboard clipboard)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException("A screenshot path is required.", nameof(path));
        }

        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(clipboard);

        Path = path;
        Document = new AnnotationDocument(source);
        _writer = writer;
        _clipboard = clipboard;
    }

    public string Path { get; }

    public AnnotationDocument Document { get; }

    public bool Saved { get; private set; }

    public bool Copied { get; private set; }

    /// <summary>Renders the current marks onto a copy of the source capture.</summary>
    public CapturedBitmap Render() => AnnotationRenderer.Render(Document);

    /// <summary>
    /// Writes the rendered image over the capture file.
    /// </summary>
    public void Save()
    {
        _writer.WritePng(Path, Render());
        Saved = true;
    }

    /// <summary>
    /// Copies the rendered image. The file on disk is left unchanged.
    /// </summary>
    public void Copy()
    {
        _clipboard.WriteBitmap(Render());
        Copied = true;
    }
}
