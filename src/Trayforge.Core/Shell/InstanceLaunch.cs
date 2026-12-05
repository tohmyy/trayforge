namespace Trayforge.Core.Shell;

/// <summary>
/// Connects this process to the running Trayforge instance.
/// The per-session mutex stays with the caller. This type opens the show-settings
/// signal first, then either listens for a later launch or signals the instance
/// that already holds the mutex.
/// </summary>
public sealed class InstanceLaunch : IDisposable
{
    private readonly IInstanceSignal _signal;
    private bool _claimed;
    private bool _primary;
    private bool _disposed;

    /// <summary>
    /// Opens the signal immediately, before <see cref="Claim"/> acquires the mutex,
    /// so a second launch cannot land between the lock and the listener.
    /// </summary>
    public InstanceLaunch(Func<IInstanceSignal> openSignal)
    {
        ArgumentNullException.ThrowIfNull(openSignal);
        var signal = openSignal();
        ArgumentNullException.ThrowIfNull(signal);
        _signal = signal;
    }

    /// <summary>
    /// True after a successful <see cref="Claim"/> until this object is disposed.
    /// </summary>
    public bool IsPrimary => _primary;

    /// <summary>
    /// Calls <paramref name="tryAcquireMutex"/> after the signal is open.
    /// When that returns true, this process is the running instance.
    /// Otherwise the running instance is signaled to open settings, and this process should exit.
    /// </summary>
    public bool Claim(Func<bool> tryAcquireMutex)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(tryAcquireMutex);
        if (_claimed)
        {
            throw new InvalidOperationException("This process already decided whether it is the running instance.");
        }

        _claimed = true;
        if (tryAcquireMutex())
        {
            _primary = true;
            return true;
        }

        _signal.Signal();
        return false;
    }

    /// <summary>
    /// Delivers a second launch to <paramref name="showSettings"/>.
    /// Call this once the shell can open the window. A signal that arrived during startup
    /// is delivered here.
    /// </summary>
    public void WhenSignaled(Action showSettings)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(showSettings);
        if (!_primary)
        {
            throw new InvalidOperationException("Only the running instance listens for a second launch.");
        }

        _signal.Listen(showSettings);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _primary = false;
        _signal.Dispose();
    }
}
