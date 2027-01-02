namespace Trayforge.Modules.SystemMonitor;

/// <summary>Clock used to stamp samples. Tests advance a fake instead of waiting.</summary>
public interface IMonitorClock
{
    DateTimeOffset UtcNow { get; }
}
