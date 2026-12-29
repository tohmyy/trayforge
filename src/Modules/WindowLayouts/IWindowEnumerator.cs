namespace Trayforge.Modules.WindowLayouts;

/// <summary>
/// Lists visible top-level windows. Win32 enumeration sits behind this interface
/// so layout capture can be tested with a fake list.
/// </summary>
public interface IWindowEnumerator
{
    IReadOnlyList<TopLevelWindow> ListVisibleTopLevelWindows();
}
