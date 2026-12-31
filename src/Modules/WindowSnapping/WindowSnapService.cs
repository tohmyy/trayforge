namespace Trayforge.Modules.WindowSnapping;

/// <summary>
/// Snaps the foreground window to a half or quarter of the monitor it is on.
/// Foreground lookup, monitor bounds, and the move sit behind interfaces.
/// </summary>
public sealed class WindowSnapService
{
    private readonly IForegroundWindow _foreground;
    private readonly IMonitorBounds _monitors;
    private readonly ISnapWindowMover _mover;

    public WindowSnapService(IForegroundWindow foreground, IMonitorBounds monitors, ISnapWindowMover mover)
    {
        ArgumentNullException.ThrowIfNull(foreground);
        ArgumentNullException.ThrowIfNull(monitors);
        ArgumentNullException.ThrowIfNull(mover);
        _foreground = foreground;
        _monitors = monitors;
        _mover = mover;
    }

    /// <summary>
    /// Moves the foreground window to <paramref name="target"/>.
    /// Returns the rectangle that was applied, or null when there is no foreground window.
    /// </summary>
    public SnapRect? Snap(SnapTarget target)
    {
        var window = _foreground.TryGetForeground();
        if (window is null || window.Handle == 0)
        {
            return null;
        }

        var monitor = _monitors.GetMonitorBounds(window);
        var rectangle = WindowSnap.Target(target, monitor, window);
        _mover.Move(window, rectangle);
        return rectangle;
    }
}
