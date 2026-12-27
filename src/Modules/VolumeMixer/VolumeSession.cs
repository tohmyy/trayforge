namespace Trayforge.Modules.VolumeMixer;

/// <summary>
/// Display model for one audio session. Slider and mute changes go through to
/// the session. The WPF window binds to this type and does not talk to Core Audio.
/// </summary>
public sealed class VolumeSession
{
    private IAudioSession _session;

    public VolumeSession(IAudioSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        _session = session;
        Id = session.Id;
        ProcessName = session.ProcessName;
        Volume = Clamp(session.Volume);
        IsMuted = session.IsMuted;
    }

    public string Id { get; }

    public string ProcessName { get; private set; }

    /// <summary>Session volume from 0 to 1.</summary>
    public float Volume { get; private set; }

    /// <summary>Session volume from 0 to 100, for a slider.</summary>
    public int VolumePercent => (int)Math.Clamp(Math.Round(Volume * 100f, MidpointRounding.AwayFromZero), 0, 100);

    public bool IsMuted { get; private set; }

    public string MuteLabel => IsMuted ? "Unmute" : "Mute";

    public void SetVolume(float volume)
    {
        var clamped = Clamp(volume);
        _session.SetVolume(clamped);
        Volume = clamped;
    }

    public void SetVolumePercent(int percent)
        => SetVolume(Math.Clamp(percent, 0, 100) / 100f);

    public void SetMute(bool muted)
    {
        _session.SetMute(muted);
        IsMuted = muted;
    }

    public void ToggleMute() => SetMute(!IsMuted);

    internal IAudioSession Session => _session;

    internal void Attach(IAudioSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!string.Equals(session.Id, Id, StringComparison.Ordinal))
        {
            throw new ArgumentException("A session can only be replaced by the same id.", nameof(session));
        }

        var previous = _session;
        _session = session;
        SyncFromSession();
        if (!ReferenceEquals(previous, session))
        {
            DisposeSession(previous);
        }
    }

    internal void SyncFromSession()
    {
        ProcessName = _session.ProcessName;
        Volume = Clamp(_session.Volume);
        IsMuted = _session.IsMuted;
    }

    internal void Release()
    {
        DisposeSession(_session);
    }

    internal static float Clamp(float volume)
    {
        if (float.IsNaN(volume) || float.IsInfinity(volume))
        {
            return 0f;
        }

        return Math.Clamp(volume, 0f, 1f);
    }

    private static void DisposeSession(IAudioSession session)
    {
        if (session is IDisposable disposable)
        {
            disposable.Dispose();
        }
    }
}
