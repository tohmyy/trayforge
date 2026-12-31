namespace Trayforge.Modules.WindowSnapping;

/// <summary>
/// The window a snap will move. Bounds are screen pixels. <see cref="Handle"/> identifies
/// the live window for the monitor lookup and the move.
/// </summary>
public sealed record ForegroundWindow(
    long Handle,
    int Left,
    int Top,
    int Width,
    int Height)
{
    public SnapRect Bounds => new(Left, Top, Width, Height);
}
