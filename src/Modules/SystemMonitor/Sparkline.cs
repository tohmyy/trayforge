namespace Trayforge.Modules.SystemMonitor;

/// <summary>
/// Maps retained samples onto a unit square for a sparkline.
/// X is 0 at the start of the history window and 1 at the newest sample.
/// Y is 0 at 0% and 1 at 100%. The flyout flips Y when it draws.
/// </summary>
public static class Sparkline
{
    public static IReadOnlyList<SparklinePoint> Map(
        IReadOnlyList<HistorySample> samples,
        TimeSpan window,
        Func<HistorySample, double> value)
    {
        ArgumentNullException.ThrowIfNull(samples);
        ArgumentNullException.ThrowIfNull(value);
        if (window <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(window), window, "The sparkline window must be positive.");
        }

        if (samples.Count == 0)
        {
            return Array.Empty<SparklinePoint>();
        }

        var newest = samples[^1].At;
        var start = newest - window;
        var points = new SparklinePoint[samples.Count];
        for (var i = 0; i < samples.Count; i++)
        {
            var sample = samples[i];
            var x = (sample.At - start).TotalMilliseconds / window.TotalMilliseconds;
            points[i] = new SparklinePoint(Clamp01(x), Clamp01(value(sample) / 100.0));
        }

        return points;
    }

    public static IReadOnlyList<SparklinePoint> MapCpu(IReadOnlyList<HistorySample> samples, TimeSpan window)
        => Map(samples, window, sample => sample.Sample.CpuPercent);

    public static IReadOnlyList<SparklinePoint> MapMemory(IReadOnlyList<HistorySample> samples, TimeSpan window)
        => Map(samples, window, sample => sample.Sample.MemoryPercent);

    private static double Clamp01(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            return 0;
        }

        return Math.Clamp(value, 0, 1);
    }
}

/// <summary>A sparkline vertex in unit coordinates.</summary>
public readonly record struct SparklinePoint(double X, double Y);
