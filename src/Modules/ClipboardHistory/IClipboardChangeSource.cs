namespace Trayforge.Modules.ClipboardHistory;

/// <summary>
/// Notifies a listener when the clipboard contents change.
/// <see cref="Start"/> and <see cref="StopListening"/> run on the thread that should observe
/// the changes. The Windows implementation needs that thread to pump window messages.
/// </summary>
public interface IClipboardChangeSource
{
    /// <summary>Raised after the clipboard contents change.</summary>
    event EventHandler? Changed;

    void Start();

    /// <summary>Stops notifications. Safe to call when listening has not started.</summary>
    void StopListening();
}
