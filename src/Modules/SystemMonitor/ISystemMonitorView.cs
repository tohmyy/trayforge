namespace Trayforge.Modules.SystemMonitor;

/// <summary>
/// Presents the system monitor flyout while the module is enabled.
/// The host calls <see cref="Show"/> and <see cref="Close"/> on the UI thread.
/// </summary>
public interface ISystemMonitorView
{
    void Show(SystemMonitorViewModel viewModel);

    void Close();
}
