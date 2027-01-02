namespace Trayforge.Modules.SystemMonitor;

/// <summary>
/// Keeps recent monitor samples for a few minutes so the flyout can draw a sparkline.
/// Older readings are dropped as new ones arrive. Nothing is written to disk.
/// </summary>
public sealed class SampleHistory
{
    /// <summary>How long a sample stays in the flyout history.</summary>
    public static readonly TimeSpan Retention = TimeSpan.FromMinutes(5);

    /// <summary>Upper bound if samples arrive faster than the usual interval.</summary>
    public const int MaximumSamples = 2400;

    private readonly object _gate = new();
    private readonly Queue<HistorySample> _samples = new();
    private readonly TimeSpan _retention;
    private readonly int _maximumSamples;

    public SampleHistory()
        : this(Retention, MaximumSamples)
    {
    }

    public SampleHistory(TimeSpan retention, int maximumSamples)
    {
        if (retention <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(retention), retention, "The history window must be positive.");
        }

        if (maximumSamples < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumSamples), maximumSamples, "The history must keep at least one sample.");
        }

        _retention = retention;
        _maximumSamples = maximumSamples;
    }

    public TimeSpan Window => _retention;

    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _samples.Count;
            }
        }
    }

    public void Add(DateTimeOffset at, SystemSample sample)
    {
        lock (_gate)
        {
            _samples.Enqueue(new HistorySample(at, sample));
            TrimUnlocked(at);
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _samples.Clear();
        }
    }

    /// <summary>A snapshot of the retained samples, oldest first.</summary>
    public IReadOnlyList<HistorySample> Snapshot()
    {
        lock (_gate)
        {
            return _samples.ToArray();
        }
    }

    private void TrimUnlocked(DateTimeOffset newest)
    {
        var cutoff = newest - _retention;
        while (_samples.Count > 0 && _samples.Peek().At < cutoff)
        {
            _samples.Dequeue();
        }

        while (_samples.Count > _maximumSamples)
        {
            _samples.Dequeue();
        }
    }
}
