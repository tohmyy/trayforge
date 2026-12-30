namespace Trayforge.Modules.WindowLayouts;

/// <summary>
/// Moves a live window to a saved placement. Win32 calls sit behind this interface
/// so restore matching can be tested with a fake.
/// </summary>
public interface IWindowMover
{
    void Move(TopLevelWindow window, SavedWindow target);
}
