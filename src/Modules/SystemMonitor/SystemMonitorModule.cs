using Trayforge.Core.Modules;

namespace Trayforge.Modules.SystemMonitor;

/// <summary>
/// Samples CPU and memory a few times a second while it is on, and shows the
/// latest reading in the tray tooltip and a small flyout. The flyout keeps a
/// few minutes of samples as a sparkline. When CPU stays over the chosen
/// percentage for the chosen duration, the module shows one tray notification
/// and waits until CPU drops back under the line before it can notify again.
/// Turning the module off stops sampling, closes the flyout, and restores the default tooltip.
/// </summary>
public sealed class SystemMonitorModule : TrayModuleBase
{
    public const string ModuleId = "system-monitor";
    public const string DisplayName = "System monitor";
    public const string Summary = "Samples CPU and memory a few times a second and shows them in the tray tooltip and a small flyout. The flyout keeps a few minutes of samples. A tray notification appears when CPU stays over a chosen percentage.";
    public const string CpuThresholdPercentSetting = "cpuThresholdPercent";
    public const string CpuThresholdSecondsSetting = "cpuThresholdSeconds";
    public const int DefaultCpuThresholdPercent = 90;
    public const int MinimumCpuThresholdPercent = 1;
    public const int MaximumCpuThresholdPercent = 100;
    public const int DefaultCpuThresholdSeconds = 30;
    public const int MinimumCpuThresholdSeconds = 1;
    public const int MaximumCpuThresholdSeconds = 300;

    /// <summary>Four samples a second.</summary>
    public static readonly TimeSpan SampleInterval = TimeSpan.FromMilliseconds(250);

    private readonly ISystemSampler _sampler;
    private readonly ISampleTimer _timer;
    private readonly ITrayTooltip _tooltip;
    private readonly ITrayNotification _notification;
    private readonly IMonitorClock _clock;
    private readonly ISystemMonitorView _view;
    private SystemMonitorSession? _session;

    public SystemMonitorModule(
        ISystemSampler sampler,
        ISampleTimer timer,
        ITrayTooltip tooltip,
        ITrayNotification notification,
        IMonitorClock clock,
        ISystemMonitorView view)
        : base(ModuleId, DisplayName, Summary)
    {
        ArgumentNullException.ThrowIfNull(sampler);
        ArgumentNullException.ThrowIfNull(timer);
        ArgumentNullException.ThrowIfNull(tooltip);
        ArgumentNullException.ThrowIfNull(notification);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(view);
        _sampler = sampler;
        _timer = timer;
        _tooltip = tooltip;
        _notification = notification;
        _clock = clock;
        _view = view;
    }

    public static int ClampCpuThresholdPercent(int value)
    {
        if (value < MinimumCpuThresholdPercent || value > MaximumCpuThresholdPercent)
        {
            return DefaultCpuThresholdPercent;
        }

        return value;
    }

    public static int ClampCpuThresholdSeconds(int value)
    {
        if (value < MinimumCpuThresholdSeconds || value > MaximumCpuThresholdSeconds)
        {
            return DefaultCpuThresholdSeconds;
        }

        return value;
    }

    protected override void OnEnable(IModuleContext context)
    {
        var ready = false;
        try
        {
            _session = new SystemMonitorSession(
                _sampler,
                _timer,
                _tooltip,
                _notification,
                _clock,
                context.Log,
                Id,
                ReadCpuThresholdPercent(context.Settings),
                ReadCpuThresholdSeconds(context.Settings));
            _session.Start();
            _view.Show(_session.ViewModel);
            context.Log.Info(Id, "Sampling CPU and memory for the tray tooltip and the flyout.");
            ready = true;
        }
        finally
        {
            if (!ready)
            {
                StopSession();
                _view.Close();
            }
        }
    }

    protected override void OnDisable()
    {
        try
        {
            StopSession();
        }
        finally
        {
            _view.Close();
        }
    }

    protected override void OnSettingsUpdated(IModuleContext context)
    {
        var session = _session;
        if (session is null)
        {
            return;
        }

        session.ApplyThreshold(
            ReadCpuThresholdPercent(context.Settings),
            ReadCpuThresholdSeconds(context.Settings));
    }

    internal static int ReadCpuThresholdPercent(ISettingsReader settings)
        => ClampCpuThresholdPercent(settings.GetInteger(ModuleId, CpuThresholdPercentSetting, DefaultCpuThresholdPercent));

    internal static int ReadCpuThresholdSeconds(ISettingsReader settings)
        => ClampCpuThresholdSeconds(settings.GetInteger(ModuleId, CpuThresholdSecondsSetting, DefaultCpuThresholdSeconds));

    private void StopSession()
    {
        var session = _session;
        _session = null;
        session?.Stop();
    }
}
