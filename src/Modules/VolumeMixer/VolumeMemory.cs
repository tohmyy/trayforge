namespace Trayforge.Modules.VolumeMixer;

/// <summary>
/// Remembers volume and mute per process name and reapplies that state to a session.
/// The store and this reapply path do not depend on Core Audio or WPF.
/// </summary>
public sealed class VolumeMemory
{
    private readonly VolumeMemoryStore _store;

    public VolumeMemory(VolumeMemoryStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
    }

    public VolumeMemoryStore Store => _store;

    /// <summary>
    /// Saves the current volume and mute for <paramref name="session"/> under its process name.
    /// A blank process name is ignored.
    /// </summary>
    public void Remember(VolumeSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (string.IsNullOrWhiteSpace(session.ProcessName))
        {
            return;
        }

        _store.Remember(session.ProcessName, session.Volume, session.IsMuted);
    }

    /// <summary>
    /// Applies remembered volume and mute when <paramref name="session"/> has a matching process name.
    /// Returns false and leaves the session unchanged when there is no memory yet.
    /// </summary>
    public bool Reapply(VolumeSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!_store.TryGet(session.ProcessName, out var saved))
        {
            return false;
        }

        session.SetVolume(saved.Volume);
        session.SetMute(saved.Muted);
        return true;
    }
}
