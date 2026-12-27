using Trayforge.Modules.VolumeMixer;

namespace Trayforge.Shell;

internal sealed class VolumeMixerRow
{
    public VolumeMixerRow(VolumeSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        Id = session.Id;
        ProcessName = session.ProcessName;
        VolumePercent = session.VolumePercent;
        MuteLabel = session.MuteLabel;
        IsMuted = session.IsMuted;
    }

    public string Id { get; }

    public string ProcessName { get; }

    public int VolumePercent { get; }

    public string MuteLabel { get; }

    public bool IsMuted { get; }
}
