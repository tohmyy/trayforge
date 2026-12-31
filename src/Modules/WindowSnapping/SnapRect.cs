namespace Trayforge.Modules.WindowSnapping;

/// <summary>
/// A rectangle in screen pixels. <see cref="Left"/> and <see cref="Top"/> may be negative
/// when a monitor sits left of or above the primary display.
/// </summary>
public readonly record struct SnapRect(int Left, int Top, int Width, int Height)
{
    public int Right => Left + Width;

    public int Bottom => Top + Height;

    public bool HasArea => Width > 0 && Height > 0;
}
