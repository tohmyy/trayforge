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
