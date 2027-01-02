namespace Trayforge.Modules.SystemMonitor;

/// <summary>
/// Watches CPU samples against a percentage and a duration.
/// A notification is due once CPU has stayed strictly over the line for the
/// duration. Further samples do not notify again until CPU is at or under the line.
/// </summary>
public sealed class CpuThreshold
{
    private readonly object _gate = new();
    private int _percent;
    private TimeSpan _duration;
    private DateTimeOffset? _overSince;
    private bool _notified;

    public CpuThreshold(int percent, TimeSpan duration)
    {
        Configure(percent, duration);
    }

    public int Percent
    {
        get
        {
            lock (_gate)
            {
                return _percent;
            }
        }
    }

    public TimeSpan Duration
    {
        get
        {
            lock (_gate)
            {
                return _duration;
            }
        }
    }

    public bool IsLatched
    {
        get
        {
            lock (_gate)
            {
                return _notified;
            }
        }
    }

    public void Configure(int percent, TimeSpan duration)
    {
        if (percent < SystemMonitorModule.MinimumCpuThresholdPercent || percent > SystemMonitorModule.MaximumCpuThresholdPercent)
        {
            throw new ArgumentOutOfRangeException(nameof(percent), percent, "The CPU threshold must be a percentage from 1 to 100.");
        }

        if (duration <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(duration), duration, "The CPU threshold duration must be positive.");
        }

        lock (_gate)
        {
            _percent = percent;
            _duration = duration;
            _overSince = null;
            _notified = false;
        }
    }

    public void Reset()
    {
        lock (_gate)
        {
            _overSince = null;
            _notified = false;
        }
    }

    /// <summary>
    /// Records one CPU reading. Returns true only on the sample that first
    /// meets the duration while CPU is still over the line.
    /// </summary>
    public bool Observe(double cpuPercent, DateTimeOffset at)
    {
        var cpu = Clamp(cpuPercent);
        lock (_gate)
        {
            if (cpu <= _percent)
            {
                _overSince = null;
                _notified = false;
                return false;
            }

            _overSince ??= at;
            if (_notified)
            {
                return false;
            }

            if (at - _overSince.Value < _duration)
            {
                return false;
            }

            _notified = true;
            return true;
        }
    }

    private static double Clamp(double cpuPercent)
    {
        if (double.IsNaN(cpuPercent) || double.IsInfinity(cpuPercent))
        {
            return 0;
        }

        return Math.Clamp(cpuPercent, 0, 100);
    }
}
