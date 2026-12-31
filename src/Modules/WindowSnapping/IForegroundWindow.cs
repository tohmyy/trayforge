namespace Trayforge.Modules.WindowSnapping;

/// <summary>
/// Reads the window a snap should move. Win32 sits behind this interface so the
/// snap can be tested with a fake window.
/// </summary>
public interface IForegroundWindow
{
    /// <summary>
    /// Remembers the foreground window when it belongs to another process.
    /// A window in this process, such as the tray menu, is ignored so a later
    /// tray command still moves the window the user was working in.
    /// </summary>
    void RememberForeground();

    /// <summary>
    /// Returns the window to snap, or null when there is no suitable foreground window.
    /// </summary>
    ForegroundWindow? TryGetForeground();
}
