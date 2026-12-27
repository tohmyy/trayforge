namespace Trayforge.Modules.VolumeMixer;

/// <summary>
/// Lists current audio sessions for the mixer window. Refresh drops a session
/// that is no longer in the catalog. Slider and mute changes call the session.
/// </summary>
public sealed class VolumeMixerViewModel
{
    private readonly IAudioSessionCatalog _catalog;
    private readonly List<VolumeSession> _sessions = new();

    public VolumeMixerViewModel(IAudioSessionCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        _catalog = catalog;
    }

    public IReadOnlyList<VolumeSession> Sessions => _sessions;

    public event EventHandler? Changed;

    public void Refresh()
    {
        var live = _catalog.ListSessions();
        var incoming = new Dictionary<string, IAudioSession>(StringComparer.Ordinal);
        var order = new List<IAudioSession>();
        foreach (var session in live)
        {
            if (session is null || string.IsNullOrWhiteSpace(session.Id))
            {
                DisposeIfNeeded(session);
                continue;
            }

            if (incoming.TryAdd(session.Id, session))
            {
                order.Add(session);
            }
            else
            {
                DisposeIfNeeded(session);
            }
        }

        var existing = new Dictionary<string, VolumeSession>(StringComparer.Ordinal);
        foreach (var current in _sessions)
        {
            existing[current.Id] = current;
        }

        var next = new List<VolumeSession>(order.Count);
        foreach (var session in order)
        {
            if (existing.Remove(session.Id, out var current))
            {
                current.Attach(session);
                next.Add(current);
            }
            else
            {
                next.Add(new VolumeSession(session));
            }
        }

        foreach (var leftover in existing.Values)
        {
            leftover.Release();
        }

        _sessions.Clear();
        _sessions.AddRange(next);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void SetVolume(string sessionId, float volume)
    {
        var session = Find(sessionId);
        if (session is null)
        {
            return;
        }

        session.SetVolume(volume);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void SetVolumePercent(string sessionId, int percent)
    {
        var session = Find(sessionId);
        if (session is null)
        {
            return;
        }

        session.SetVolumePercent(percent);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void SetMute(string sessionId, bool muted)
    {
        var session = Find(sessionId);
        if (session is null)
        {
            return;
        }

        session.SetMute(muted);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void ToggleMute(string sessionId)
    {
        var session = Find(sessionId);
        if (session is null)
        {
            return;
        }

        session.ToggleMute();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void ReleaseSessions()
    {
        foreach (var session in _sessions)
        {
            session.Release();
        }

        _sessions.Clear();
    }

    private VolumeSession? Find(string sessionId)
    {
        if (string.IsNullOrWhiteSpace(sessionId))
        {
            return null;
        }

        foreach (var session in _sessions)
        {
            if (string.Equals(session.Id, sessionId, StringComparison.Ordinal))
            {
                return session;
            }
        }

        return null;
    }

    private static void DisposeIfNeeded(IAudioSession? session)
    {
        if (session is IDisposable disposable)
        {
            disposable.Dispose();
        }
    }
}
