using Trayforge.Core.Modules;

namespace Trayforge.Modules.SystemMonitor;

/// <summary>
/// Samples CPU and memory on each timer tick, then writes the latest reading
/// to the tooltip and the flyout model. Recent samples stay in memory for the
/// sparkline. A sustained CPU reading over the threshold shows one tray notification.
/// Stopping the session stops the timer and restores the default tooltip.
/// </summary>
public sealed class SystemMonitorSession
{
    private readonly ISystemSampler _sampler;
    private readonly ISampleTimer _timer;
    private readonly ITrayTooltip _tooltip;
    private readonly ITrayNotification _notification;
    private readonly IMonitorClock _clock;
    private readonly SampleHistory _history;
    private readonly CpuThreshold _threshold;
    private readonly IModuleLog? _log;
    private readonly string _moduleId;
    private readonly object _gate = new();
    private bool _running;

    public SystemMonitorSession(
        ISystemSampler sampler,
        ISampleTimer timer,
        ITrayTooltip tooltip,
        ITrayNotification notification,
        IMonitorClock clock,
        IModuleLog? log = null,
        string moduleId = SystemMonitorModule.ModuleId,
        int cpuThresholdPercent = SystemMonitorModule.DefaultCpuThresholdPercent,
        int cpuThresholdSeconds = SystemMonitorModule.DefaultCpuThresholdSeconds)
    {
        ArgumentNullException.ThrowIfNull(sampler);
        ArgumentNullException.ThrowIfNull(timer);
        ArgumentNullException.ThrowIfNull(tooltip);
        ArgumentNullException.ThrowIfNull(notification);
        ArgumentNullException.ThrowIfNull(clock);
        _sampler = sampler;
        _timer = timer;
        _tooltip = tooltip;
        _notification = notification;
        _clock = clock;
        _log = log;
        _moduleId = moduleId;
        _history = new SampleHistory();
        _threshold = new CpuThreshold(
            SystemMonitorModule.ClampCpuThresholdPercent(cpuThresholdPercent),
            TimeSpan.FromSeconds(SystemMonitorModule.ClampCpuThresholdSeconds(cpuThresholdSeconds)));
    }

    public SystemMonitorViewModel ViewModel { get; } = new();

    public SystemSample? Latest { get; private set; }

    public string TooltipText { get; private set; } = string.Empty;

    public SampleHistory History => _history;

    public CpuThreshold Threshold => _threshold;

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

    public void ApplyThreshold(int percent, int seconds)
    {
        _threshold.Configure(
            SystemMonitorModule.ClampCpuThresholdPercent(percent),
            TimeSpan.FromSeconds(SystemMonitorModule.ClampCpuThresholdSeconds(seconds)));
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
        _history.Clear();
        _threshold.Reset();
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

        var at = _clock.UtcNow;
        Latest = sample;
        TooltipText = SystemMonitorText.Tooltip(sample);
        _history.Add(at, sample);
        var history = _history.Snapshot();
        ViewModel.Apply(sample, history, _history.Window, _threshold.Percent);
        _tooltip.Show(TooltipText);

        if (_threshold.Observe(sample.CpuPercent, at))
        {
            NotifyThreshold(sample);
        }

        if (!IsRunning)
        {
            Latest = null;
            TooltipText = string.Empty;
            _history.Clear();
            _threshold.Reset();
            ViewModel.Clear();
            _tooltip.Clear();
        }
    }

    private void NotifyThreshold(SystemSample sample)
    {
        try
        {
            _notification.Show(
                SystemMonitorText.CpuThresholdTitle(),
                SystemMonitorText.CpuThresholdMessage(_threshold.Percent, _threshold.Duration, sample.CpuPercent));
        }
#pragma warning disable CA1031 // A notification failure must not stop later samples.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            _log?.ReportError(_moduleId, "Couldn't show the CPU notification.", ex);
        }
    }
}
