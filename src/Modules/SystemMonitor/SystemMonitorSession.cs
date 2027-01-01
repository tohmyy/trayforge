using Trayforge.Core.Modules;

namespace Trayforge.Modules.SystemMonitor;

/// <summary>
/// Samples CPU and memory on each timer tick, then writes the latest reading
/// to the tooltip and the flyout model. Stopping the session stops the timer
/// and restores the default tooltip.
/// </summary>
public sealed class SystemMonitorSession
{
    private readonly ISystemSampler _sampler;
    private readonly ISampleTimer _timer;
    private readonly ITrayTooltip _tooltip;
    private readonly IModuleLog? _log;
    private readonly string _moduleId;
    private readonly object _gate = new();
    private bool _running;

    public SystemMonitorSession(
        ISystemSampler sampler,
        ISampleTimer timer,
        ITrayTooltip tooltip,
        IModuleLog? log = null,
        string moduleId = SystemMonitorModule.ModuleId)
    {
        ArgumentNullException.ThrowIfNull(sampler);
        ArgumentNullException.ThrowIfNull(timer);
        ArgumentNullException.ThrowIfNull(tooltip);
        _sampler = sampler;
        _timer = timer;
        _tooltip = tooltip;
        _log = log;
        _moduleId = moduleId;
    }

    public SystemMonitorViewModel ViewModel { get; } = new();

    public SystemSample? Latest { get; private set; }

    public string TooltipText { get; private set; } = string.Empty;

    public bool IsRunning
    {
        get
        {
            lock (_gate)
            {
                return _running;
            }
        }
    }

    public void Start()
    {
        lock (_gate)
        {
            if (_running)
            {
                return;
            }

            _running = true;
            _timer.Tick += OnTick;
        }

        Capture();
        _timer.Start();
    }

    public void Stop()
    {
        lock (_gate)
        {
            if (!_running)
            {
                _timer.StopListening();
                return;
            }

            _running = false;
            _timer.Tick -= OnTick;
        }

        _timer.StopListening();
        Latest = null;
        TooltipText = string.Empty;
        ViewModel.Clear();
        _tooltip.Clear();
    }

    private void OnTick(object? sender, EventArgs e) => Capture();

    private void Capture()
    {
        if (!IsRunning)
        {
            return;
        }

        SystemSample sample;
        try
        {
            sample = _sampler.Sample();
        }
#pragma warning disable CA1031 // A sample failure must not stop later ticks.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            _log?.ReportError(_moduleId, "Couldn't read CPU or memory.", ex);
            return;
        }

        if (!IsRunning)
        {
            return;
        }

        Latest = sample;
        TooltipText = SystemMonitorText.Tooltip(sample);
        ViewModel.Apply(sample);
        _tooltip.Show(TooltipText);

        if (!IsRunning)
        {
            Latest = null;
            TooltipText = string.Empty;
            ViewModel.Clear();
            _tooltip.Clear();
        }
    }
}
