namespace Trayforge.Modules.Screenshot;

/// <summary>
/// Lets the user drag a screen region. Returns false when the pick is cancelled.
/// The overlay must be gone before this returns, so a later capture sees the screen
/// and not the overlay.
/// </summary>
public interface IRegionPicker
{
    bool TryPick(out ScreenRect region);
}
