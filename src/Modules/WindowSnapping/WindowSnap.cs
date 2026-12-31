namespace Trayforge.Modules.WindowSnapping;

/// <summary>
/// Computes the rectangle a snap target occupies on a monitor.
/// Odd widths and heights give the extra pixel to the right half and the bottom half.
/// This type does not call Win32 or WPF. The window is accepted so a caller can
/// snap from a known monitor and window; the target uses the monitor bounds.
/// </summary>
public static class WindowSnap
{
    public static SnapRect Target(SnapTarget target, SnapRect monitor, ForegroundWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (!monitor.HasArea)
        {
            throw new ArgumentOutOfRangeException(nameof(monitor), "A snap needs a monitor with a positive width and height.");
        }

        var halfWidth = monitor.Width / 2;
        var restWidth = monitor.Width - halfWidth;
        var halfHeight = monitor.Height / 2;
        var restHeight = monitor.Height - halfHeight;

        return target switch
        {
            SnapTarget.LeftHalf => new SnapRect(monitor.Left, monitor.Top, halfWidth, monitor.Height),
            SnapTarget.RightHalf => new SnapRect(monitor.Left + halfWidth, monitor.Top, restWidth, monitor.Height),
            SnapTarget.TopLeftQuarter => new SnapRect(monitor.Left, monitor.Top, halfWidth, halfHeight),
            SnapTarget.TopRightQuarter => new SnapRect(monitor.Left + halfWidth, monitor.Top, restWidth, halfHeight),
            SnapTarget.BottomLeftQuarter => new SnapRect(monitor.Left, monitor.Top + halfHeight, halfWidth, restHeight),
            SnapTarget.BottomRightQuarter => new SnapRect(monitor.Left + halfWidth, monitor.Top + halfHeight, restWidth, restHeight),
            _ => throw new ArgumentOutOfRangeException(nameof(target), target, "Unknown snap target.")
        };
    }
}
