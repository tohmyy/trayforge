namespace Trayforge.Modules.VolumeMixer;

/// <summary>
/// Presents the volume mixer while the module is enabled.
/// The host calls <see cref="Show"/> and <see cref="Close"/> on the UI thread.
/// </summary>
public interface IVolumeMixerView
{
    void Show(VolumeMixerViewModel viewModel);

    void Close();
}
