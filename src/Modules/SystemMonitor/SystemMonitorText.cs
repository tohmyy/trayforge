using System.Globalization;

namespace Trayforge.Modules.SystemMonitor;

/// <summary>Formats a sample for the tray tooltip and the flyout.</summary>
public static class SystemMonitorText
{
    public static string Tooltip(SystemSample sample)
        => FormattableString.Invariant($"CPU {Percent(sample.CpuPercent)}%  Memory {Percent(sample.MemoryPercent)}%");

    public static string CpuLine(SystemSample sample)
        => FormattableString.Invariant($"{Percent(sample.CpuPercent)}%");

    public static string MemoryLine(SystemSample sample)
        => FormattableString.Invariant(
            $"{Percent(sample.MemoryPercent)}%  ·  {FormatBytes(sample.MemoryUsedBytes)} of {FormatBytes(sample.MemoryTotalBytes)}");

    public static string CpuThresholdTitle() => "CPU is high";

    public static string CpuThresholdMessage(int thresholdPercent, TimeSpan duration, double cpuPercent)
        => FormattableString.Invariant(
            $"CPU has stayed over {thresholdPercent}% for {FormatDuration(duration)}. Latest reading: {Percent(cpuPercent)}%.");

    public static string FormatDuration(TimeSpan duration)
    {
        if (duration < TimeSpan.Zero)
        {
            duration = TimeSpan.Zero;
        }

        var totalSeconds = (int)Math.Round(duration.TotalSeconds, MidpointRounding.AwayFromZero);
        if (totalSeconds < 60)
        {
            return totalSeconds == 1 ? "1 second" : FormattableString.Invariant($"{totalSeconds} seconds");
        }

        var minutes = totalSeconds / 60;
        var seconds = totalSeconds % 60;
        if (seconds == 0)
        {
            return minutes == 1 ? "1 minute" : FormattableString.Invariant($"{minutes} minutes");
        }

        var minuteText = minutes == 1 ? "1 minute" : FormattableString.Invariant($"{minutes} minutes");
        var secondText = seconds == 1 ? "1 second" : FormattableString.Invariant($"{seconds} seconds");
        return minuteText + " " + secondText;
    }

    public static int Percent(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            return 0;
        }

        var clamped = Math.Clamp(value, 0, 100);
        return (int)Math.Round(clamped, MidpointRounding.AwayFromZero);
    }

    public static string FormatBytes(long bytes)
    {
        if (bytes < 0)
        {
            bytes = 0;
        }

        const double kib = 1024;
        const double mib = kib * 1024;
        const double gib = mib * 1024;
        if (bytes >= gib)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{bytes / gib:0.0} GB");
        }

        if (bytes >= mib)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{bytes / mib:0.0} MB");
        }

        if (bytes >= kib)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{bytes / kib:0.0} KB");
        }

        return string.Create(CultureInfo.InvariantCulture, $"{bytes} B");
    }
}
