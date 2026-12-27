namespace Trayforge.Modules.VolumeMixer;

/// <summary>
/// One audio session. Volume is a scalar from 0 to 1, matching Core Audio.
/// </summary>
public interface IAudioSession
{
    string Id { get; }

    string ProcessName { get; }

    float Volume { get; }

    bool IsMuted { get; }

    void SetVolume(float volume);

    void SetMute(bool muted);
}
