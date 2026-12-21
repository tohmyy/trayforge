namespace Trayforge.Modules.Screenshot;

/// <summary>
/// The virtual screen: the union of every monitor, in screen pixels.
/// </summary>
public interface IScreenBounds
{
    ScreenRect GetVirtualScreen();
}
