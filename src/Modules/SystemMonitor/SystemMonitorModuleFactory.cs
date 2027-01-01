using Trayforge.Core.Modules;

namespace Trayforge.Modules.SystemMonitor;

public sealed class SystemMonitorModuleFactory : IModuleFactory
{
    private readonly ISystemSampler _sampler;
    private readonly ISampleTimer _timer;
    private readonly ITrayTooltip _tooltip;
    private readonly ISystemMonitorView _view;

    public SystemMonitorModuleFactory(
        ISystemSampler sampler,
        ISampleTimer timer,
        ITrayTooltip tooltip,
        ISystemMonitorView view)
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

    public string Id => SystemMonitorModule.ModuleId;

    public string Name => SystemMonitorModule.DisplayName;

    public string Description => SystemMonitorModule.Summary;

    public ModuleSettingsSection SettingsSection { get; } = new("System monitor", Array.Empty<SettingField>());

    public ITrayModule Create() => new SystemMonitorModule(_sampler, _timer, _tooltip, _view);
}
