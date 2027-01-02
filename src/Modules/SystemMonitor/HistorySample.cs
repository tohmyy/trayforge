namespace Trayforge.Modules.SystemMonitor;

/// <summary>One retained CPU and memory reading, with the time it was taken.</summary>
public readonly record struct HistorySample(DateTimeOffset At, SystemSample Sample);
