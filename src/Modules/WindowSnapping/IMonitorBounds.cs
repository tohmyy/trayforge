namespace Trayforge.Modules.WindowSnapping;

/// <summary>
/// Reads the bounds of the monitor a window is on. Win32 sits behind this interface
/// so target rectangles can be tested from a known monitor.
/// </summary>
public interface IMonitorBounds
{
    /// <summary>
    /// Returns the work area of the monitor that contains <paramref name="window"/>,
    /// so a snapped window stays clear of the taskbar.
    /// </summary>
    SnapRect GetMonitorBounds(ForegroundWindow window);
}
