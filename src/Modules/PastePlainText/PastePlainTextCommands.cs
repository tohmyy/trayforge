namespace Trayforge.Modules.PastePlainText;

/// <summary>
/// The tray command for paste as plain text.
/// <see cref="IsAvailable"/> is true only while the module is enabled, and
/// <see cref="Paste"/> does nothing while it is false.
/// </summary>
public sealed class PastePlainTextCommands
{
    private readonly IClipboard _clipboard;
    private readonly IPasteKeystroke _paste;

    public PastePlainTextCommands(IClipboard clipboard, IPasteKeystroke paste)
    {
        ArgumentNullException.ThrowIfNull(clipboard);
        ArgumentNullException.ThrowIfNull(paste);
        _clipboard = clipboard;
        _paste = paste;
    }

    public bool IsAvailable { get; private set; }

    internal void SetAvailable(bool available) => IsAvailable = available;

    public void Paste()
    {
        if (!IsAvailable)
        {
            return;
        }

        PlainTextPaste.TryPaste(_clipboard, _paste);
    }
}
