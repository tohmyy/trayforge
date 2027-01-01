using Trayforge.Core.Modules;

namespace Trayforge.Modules.SystemMonitor;

/// <summary>
/// Samples CPU and memory a few times a second while it is on, and shows the
/// latest reading in the tray tooltip and a small flyout. Turning the module
/// off stops sampling, closes the flyout, and restores the default tooltip.
/// </summary>
public sealed class SystemMonitorModule : TrayModuleBase
{
    public const string ModuleId = "system-monitor";
    public const string DisplayName = "System monitor";
    public const string Summary = "Samples CPU and memory a few times a second and shows them in the tray tooltip and a small flyout.";

    /// <summary>Four samples a second.</summary>
    public static readonly TimeSpan SampleInterval = TimeSpan.FromMilliseconds(250);

    private readonly ISystemSampler _sampler;
    private readonly ISampleTimer _timer;
    private readonly ITrayTooltip _tooltip;
    private readonly ISystemMonitorView _view;
    private SystemMonitorSession? _session;

    public SystemMonitorModule(
        ISystemSampler sampler,
        ISampleTimer timer,
        ITrayTooltip tooltip,
        ISystemMonitorView view)
        : base(ModuleId, DisplayName, Summary)
    {
        ArgumentNullException.ThrowIfNull(sampler);
        ArgumentNullException.ThrowIfNull(timer);
        ArgumentNullException.ThrowIfNull(tooltip);
        ArgumentNullException.ThrowIfNull(view);
        _sampler = sampler;
        _timer = timer;
        _tooltip = tooltip;
        _view = view;
    }

    protected override void OnEnable(IModuleContext context)
    {
        var ready = false;
        try
        {
            _session = new SystemMonitorSession(_sampler, _timer, _tooltip, context.Log, Id);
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

    private void StopSession()
    {
        var session = _session;
        _session = null;
        session?.Stop();
    }
}
