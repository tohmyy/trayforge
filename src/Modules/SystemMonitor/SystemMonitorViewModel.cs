namespace Trayforge.Modules.SystemMonitor;

/// <summary>Latest CPU and memory text for the flyout.</summary>
public sealed class SystemMonitorViewModel
{
    public SystemSample? Latest { get; private set; }

    public string CpuText { get; private set; } = "—";

    public string MemoryText { get; private set; } = "—";

    public event EventHandler? Changed;

    public void Apply(SystemSample sample)
    {
        Latest = sample;
        CpuText = SystemMonitorText.CpuLine(sample);
        MemoryText = SystemMonitorText.MemoryLine(sample);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Clear()
    {
        Latest = null;
        CpuText = "—";
        MemoryText = "—";
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
