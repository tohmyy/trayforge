using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Trayforge.Modules.VolumeMixer;

/// <summary>
/// Lists audio sessions from the default Windows playback device through Core Audio.
/// </summary>
public sealed class CoreAudioSessionCatalog : IAudioSessionCatalog
{
    public IReadOnlyList<IAudioSession> ListSessions()
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Per-app volume lists audio sessions through Core Audio, which is only available on Windows.");
        }

        return ListSessionsNative();
    }

    [SupportedOSPlatform("windows")]
    private static List<IAudioSession> ListSessionsNative()
    {
        EnsureCom();
        object? enumeratorObject = null;
        CoreAudioInterop.IMMDevice? device = null;
        object? managerObject = null;
        CoreAudioInterop.IAudioSessionEnumerator? sessions = null;
        var listed = new List<IAudioSession>();
        try
        {
            enumeratorObject = new CoreAudioInterop.MMDeviceEnumerator();
            var enumerator = (CoreAudioInterop.IMMDeviceEnumerator)enumeratorObject;
            var endpointResult = enumerator.GetDefaultAudioEndpoint(
                CoreAudioInterop.ERender,
                CoreAudioInterop.EMultimedia,
                out device);
            if (endpointResult < 0 || device is null)
            {
                // A machine with no playback device has no sessions to mix.
                return listed;
            }

            var managerId = typeof(CoreAudioInterop.IAudioSessionManager2).GUID;
            ThrowIfFailed(
                device.Activate(ref managerId, CoreAudioInterop.ClsCtxAll, IntPtr.Zero, out managerObject),
                "Windows did not open the audio session manager.");

            var manager = (CoreAudioInterop.IAudioSessionManager2)managerObject;
            ThrowIfFailed(manager.GetSessionEnumerator(out sessions), "Windows did not list audio sessions.");
            ThrowIfFailed(sessions.GetCount(out var count), "Windows did not count audio sessions.");

            for (var index = 0; index < count; index++)
            {
                object? controlObject = null;
                var transferred = false;
                try
                {
                    if (sessions.GetSession(index, out controlObject) < 0 || controlObject is null)
                    {
                        continue;
                    }

                    var session = TryCreateSession(controlObject);
                    if (session is not null)
                    {
                        listed.Add(session);
                        transferred = true;
                    }
                }
                finally
                {
                    if (!transferred)
                    {
                        Release(controlObject);
                    }
                }
            }

            return listed;
        }
        catch
        {
            foreach (var session in listed)
            {
                if (session is IDisposable disposable)
                {
                    disposable.Dispose();
                }
            }

            throw;
        }
        finally
        {
            Release(sessions);
            Release(managerObject);
            Release(device);
            Release(enumeratorObject);
        }
    }

    [SupportedOSPlatform("windows")]
    private static CoreAudioSession? TryCreateSession(object controlObject)
    {
        if (controlObject is not CoreAudioInterop.IAudioSessionControl control)
        {
            return null;
        }

        if (control.GetState(out var state) < 0 || state == CoreAudioInterop.SessionExpired)
        {
            return null;
        }

        if (controlObject is not CoreAudioInterop.IAudioSessionControl2 control2)
        {
            return null;
        }

        if (control2.GetSessionInstanceIdentifier(out var instanceId) < 0 || string.IsNullOrWhiteSpace(instanceId))
        {
            if (control2.GetSessionIdentifier(out instanceId) < 0 || string.IsNullOrWhiteSpace(instanceId))
            {
                return null;
            }
        }

        _ = control2.GetProcessId(out var processId);
        var systemSounds = control2.IsSystemSoundsSession() == 0;
        _ = control2.GetDisplayName(out var displayName);
        var processName = SessionProcessName.Resolve(
            processId,
            systemSounds,
            LookupProcessName(processId),
            displayName);

        if (controlObject is not CoreAudioInterop.ISimpleAudioVolume)
        {
            return null;
        }

        return new CoreAudioSession(instanceId, processName, controlObject);
    }

    [SupportedOSPlatform("windows")]
    private static string? LookupProcessName(uint processId)
    {
        if (processId == 0 || processId > int.MaxValue)
        {
            return null;
        }

        try
        {
            using var process = Process.GetProcessById((int)processId);
            return process.ProcessName;
        }
        catch (ArgumentException)
        {
            return null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    [SupportedOSPlatform("windows")]
    private static void EnsureCom()
    {
        const int rpcChangedMode = unchecked((int)0x80010106);
        var result = CoreAudioInterop.CoInitializeEx(IntPtr.Zero, CoreAudioInterop.CoinitApartmentThreaded);
        if (result < 0 && result != rpcChangedMode)
        {
            ThrowIfFailed(result, "Windows did not initialize COM for Core Audio.");
        }
    }

    internal static void ThrowIfFailed(int hresult, string message)
    {
        if (hresult < 0)
        {
            throw new InvalidOperationException($"{message} HRESULT 0x{hresult:X8}.");
        }
    }

    internal static void Release(object? comObject)
    {
        if (comObject is null || !OperatingSystem.IsWindows())
        {
            return;
        }

        try
        {
            if (Marshal.IsComObject(comObject))
            {
                Marshal.ReleaseComObject(comObject);
            }
        }
        catch (InvalidComObjectException)
        {
            // The RCW was already released.
        }
    }
}

/// <summary>
/// Live Core Audio session. Volume and mute calls go to <c>ISimpleAudioVolume</c>.
/// </summary>
internal sealed class CoreAudioSession : IAudioSession, IDisposable
{
    private readonly object _com;
    private readonly CoreAudioInterop.ISimpleAudioVolume _volume;
    private bool _disposed;

    public CoreAudioSession(string id, string processName, object com)
    {
        Id = id;
        ProcessName = processName;
        _com = com;
        _volume = (CoreAudioInterop.ISimpleAudioVolume)com;
    }

    public string Id { get; }

    public string ProcessName { get; }

    public float Volume
    {
        get
        {
            ThrowIfDisposed();
            CoreAudioSessionCatalog.ThrowIfFailed(_volume.GetMasterVolume(out var level), "Windows did not read the session volume.");
            return VolumeSession.Clamp(level);
        }
    }

    public bool IsMuted
    {
        get
        {
            ThrowIfDisposed();
            CoreAudioSessionCatalog.ThrowIfFailed(_volume.GetMute(out var muted), "Windows did not read the session mute state.");
            return muted;
        }
    }

    public void SetVolume(float volume)
    {
        ThrowIfDisposed();
        CoreAudioSessionCatalog.ThrowIfFailed(
            _volume.SetMasterVolume(VolumeSession.Clamp(volume), IntPtr.Zero),
            "Windows did not set the session volume.");
    }

    public void SetMute(bool muted)
    {
        ThrowIfDisposed();
        CoreAudioSessionCatalog.ThrowIfFailed(
            _volume.SetMute(muted, IntPtr.Zero),
            "Windows did not set the session mute state.");
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        CoreAudioSessionCatalog.Release(_com);
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}
