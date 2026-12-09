namespace Trayforge.Modules.ClipboardHistory;

/// <summary>
/// Presents the clipboard history while the module is enabled.
/// The host calls <see cref="Show"/> and <see cref="Close"/> on the UI thread.
/// </summary>
public interface IClipboardHistoryView
{
    void Show(ClipboardHistoryStore history);

    void Close();
}
