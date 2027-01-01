namespace Trayforge.Modules.SystemMonitor;

/// <summary>
/// The tray icon tooltip. The monitor writes the latest CPU and memory text
/// here, and clears it when the module turns off.
/// </summary>
public interface ITrayTooltip
{
    void Show(string text);

    void Clear();
}
