namespace Trayforge.Modules.SystemMonitor;

/// <summary>
/// Reads the current CPU and memory usage. The Windows implementation uses
/// <c>GetSystemTimes</c> and <c>GlobalMemoryStatusEx</c>.
/// </summary>
public interface ISystemSampler
{
    SystemSample Sample();
}
