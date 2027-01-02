namespace Trayforge.Modules.SystemMonitor;

/// <summary>Wall clock for sample timestamps.</summary>
public sealed class SystemMonitorClock : IMonitorClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
