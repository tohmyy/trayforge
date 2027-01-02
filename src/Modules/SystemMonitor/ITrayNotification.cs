namespace Trayforge.Modules.SystemMonitor;

/// <summary>
/// Shows one tray notification. The Windows implementation uses the notify icon balloon.
/// </summary>
public interface ITrayNotification
{
    void Show(string title, string message);
}
