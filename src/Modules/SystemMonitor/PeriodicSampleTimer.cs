namespace Trayforge.Modules.SystemMonitor;

/// <summary>
/// Raises <see cref="ISampleTimer.Tick"/> on a thread-pool timer.
/// The first tick waits one interval; the session takes the opening sample itself.
/// </summary>
public sealed class PeriodicSampleTimer : ISampleTimer, IDisposable
{
    private readonly TimeSpan _interval;
    private readonly object _gate = new();
    private Timer? _timer;
    private bool _disposed;

    public PeriodicSampleTimer(TimeSpan interval)
    {
        if (interval <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(interval), interval, "The sample interval must be positive.");
        }

        _interval = interval;
    }

    public event EventHandler? Tick;

    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        lock (_gate)
        {
            _timer?.Dispose();
            _timer = new Timer(OnTimer, null, _interval, _interval);
        }
    }

    public void StopListening()
    {
        lock (_gate)
        {
            _timer?.Dispose();
            _timer = null;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        StopListening();
    }

    private void OnTimer(object? state)
    {
        _ = state;
        if (_disposed)
        {
            return;
        }

        Tick?.Invoke(this, EventArgs.Empty);
    }
}
