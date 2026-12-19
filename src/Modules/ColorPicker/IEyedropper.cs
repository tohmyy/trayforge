namespace Trayforge.Modules.ColorPicker;

/// <summary>
/// Lets the user choose one screen pixel. Returns false when the pick is cancelled.
/// The overlay must be gone before this returns, so a later pixel read sees the screen
/// and not the overlay.
/// </summary>
public interface IEyedropper
{
    bool TryPick(out int x, out int y);
}
