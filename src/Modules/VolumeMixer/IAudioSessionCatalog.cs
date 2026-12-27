namespace Trayforge.Modules.VolumeMixer;

/// <summary>
/// Current audio sessions. Core Audio sits behind this interface so tests can
/// supply a fake list.
/// </summary>
public interface IAudioSessionCatalog
{
    IReadOnlyList<IAudioSession> ListSessions();
}
