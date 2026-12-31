namespace Trayforge.Modules.WindowSnapping;

/// <summary>
/// A snap hotkey that was pressed.
/// </summary>
public sealed class SnapHotkeyEventArgs : EventArgs
{
    public SnapHotkeyEventArgs(SnapTarget target)
    {
        Target = target;
    }

    public SnapTarget Target { get; }
}
