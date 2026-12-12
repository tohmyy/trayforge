namespace Trayforge.Modules.PastePlainText;

/// <summary>
/// Sends a paste to the foreground window.
/// The Windows implementation types Ctrl+V into the window that was foreground
/// when the tray menu opened.
/// </summary>
public interface IPasteKeystroke
{
    void SendPaste();
}
