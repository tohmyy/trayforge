namespace Trayforge.Modules.SystemMonitor;

/// <summary>One CPU and memory reading from <see cref="ISystemSampler"/>.</summary>
public readonly record struct SystemSample(double CpuPercent, long MemoryUsedBytes, long MemoryTotalBytes)
{
    public double MemoryPercent
    {
        get
        {
            if (MemoryTotalBytes <= 0)
            {
                return 0;
            }

            var used = MemoryUsedBytes < 0 ? 0 : MemoryUsedBytes;
            if (used > MemoryTotalBytes)
            {
                used = MemoryTotalBytes;
            }

            return 100.0 * used / MemoryTotalBytes;
        }
    }
}
