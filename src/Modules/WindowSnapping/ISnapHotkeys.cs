namespace Trayforge.Modules.WindowSnapping;

/// <summary>
/// Listens for the snap hotkeys while the module is on.
/// The Windows implementation registers global hotkeys and needs a thread that pumps messages.
/// </summary>
public interface ISnapHotkeys
{
    /// <summary>Raised when a registered snap hotkey is pressed.</summary>
    event EventHandler<SnapHotkeyEventArgs>? Pressed;

    void Start();

    /// <summary>Stops listening. Safe to call when hotkeys are not registered.</summary>
    void StopListening();
}
