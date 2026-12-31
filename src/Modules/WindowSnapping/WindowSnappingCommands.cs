namespace Trayforge.Modules.WindowSnapping;

/// <summary>
/// The tray commands and hotkey actions for window snapping.
/// <see cref="IsAvailable"/> is true only while the module is enabled, and
/// <see cref="Snap"/> does nothing while it is false.
/// </summary>
public sealed class WindowSnappingCommands
{
    private readonly WindowSnapService _snap;

    public WindowSnappingCommands(WindowSnapService snap)
    {
        ArgumentNullException.ThrowIfNull(snap);
        _snap = snap;
    }

    public bool IsAvailable { get; private set; }

    internal void SetAvailable(bool available) => IsAvailable = available;

    /// <summary>
    /// Snaps the foreground window. Returns the applied rectangle, or null when the
    /// module is off or there is no foreground window.
    /// </summary>
    public SnapRect? Snap(SnapTarget target)
    {
        if (!IsAvailable)
        {
            return null;
        }

        return _snap.Snap(target);
    }
}
