namespace Trayforge.Modules.WindowSnapping;

/// <summary>
/// Moves a live window to a snap rectangle. Win32 calls sit behind this interface
/// so the snap can be tested with a fake.
/// </summary>
public interface ISnapWindowMover
{
    void Move(ForegroundWindow window, SnapRect target);
}
