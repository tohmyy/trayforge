namespace Trayforge.Modules.SystemMonitor;

/// <summary>Latest CPU and memory text, plus the retained samples for the flyout sparkline.</summary>
public sealed class SystemMonitorViewModel
{
    public SystemSample? Latest { get; private set; }

    public string CpuText { get; private set; } = "—";

    public string MemoryText { get; private set; } = "—";

    public IReadOnlyList<HistorySample> History { get; private set; } = Array.Empty<HistorySample>();

    public TimeSpan HistoryWindow { get; private set; } = SampleHistory.Retention;

    public int CpuThresholdPercent { get; private set; } = SystemMonitorModule.DefaultCpuThresholdPercent;

    public event EventHandler? Changed;

    public void Apply(
        SystemSample sample,
        IReadOnlyList<HistorySample> history,
        TimeSpan historyWindow,
        int cpuThresholdPercent)
    {
        ArgumentNullException.ThrowIfNull(history);
        Latest = sample;
        CpuText = SystemMonitorText.CpuLine(sample);
        MemoryText = SystemMonitorText.MemoryLine(sample);
        History = history;
        HistoryWindow = historyWindow;
        CpuThresholdPercent = cpuThresholdPercent;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Clear()
    {
        Latest = null;
        CpuText = "—";
        MemoryText = "—";
        History = Array.Empty<HistorySample>();
        HistoryWindow = SampleHistory.Retention;
        CpuThresholdPercent = SystemMonitorModule.DefaultCpuThresholdPercent;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
