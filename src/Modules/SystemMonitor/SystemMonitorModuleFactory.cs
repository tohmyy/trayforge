using Trayforge.Core.Modules;

namespace Trayforge.Modules.SystemMonitor;

public sealed class SystemMonitorModuleFactory : IModuleFactory
{
    private readonly ISystemSampler _sampler;
    private readonly ISampleTimer _timer;
    private readonly ITrayTooltip _tooltip;
    private readonly ITrayNotification _notification;
    private readonly IMonitorClock _clock;
    private readonly ISystemMonitorView _view;

    public SystemMonitorModuleFactory(
        ISystemSampler sampler,
        ISampleTimer timer,
        ITrayTooltip tooltip,
        ITrayNotification notification,
        IMonitorClock clock,
        ISystemMonitorView view)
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

    public string Id => SystemMonitorModule.ModuleId;

    public string Name => SystemMonitorModule.DisplayName;

    public string Description => SystemMonitorModule.Summary;

    public ModuleSettingsSection SettingsSection { get; } = new(
        "System monitor",
        new[]
        {
            new SettingField(
                SystemMonitorModule.CpuThresholdPercentSetting,
                "CPU notification threshold",
                FormattableString.Invariant(
                    $"Show a tray notification when CPU stays over this percentage. Use a whole number from {SystemMonitorModule.MinimumCpuThresholdPercent} to {SystemMonitorModule.MaximumCpuThresholdPercent}. The default is {SystemMonitorModule.DefaultCpuThresholdPercent}."),
                SettingKind.Number,
                intDefault: SystemMonitorModule.DefaultCpuThresholdPercent,
                intMinimum: SystemMonitorModule.MinimumCpuThresholdPercent,
                intMaximum: SystemMonitorModule.MaximumCpuThresholdPercent),
            new SettingField(
                SystemMonitorModule.CpuThresholdSecondsSetting,
                "CPU notification duration",
                FormattableString.Invariant(
                    $"Seconds CPU must stay over the threshold before the notification. Use a whole number from {SystemMonitorModule.MinimumCpuThresholdSeconds} to {SystemMonitorModule.MaximumCpuThresholdSeconds}. The default is {SystemMonitorModule.DefaultCpuThresholdSeconds}. The notification does not repeat until CPU drops back under the line."),
                SettingKind.Number,
                intDefault: SystemMonitorModule.DefaultCpuThresholdSeconds,
                intMinimum: SystemMonitorModule.MinimumCpuThresholdSeconds,
                intMaximum: SystemMonitorModule.MaximumCpuThresholdSeconds)
        });

    public ITrayModule Create() => new SystemMonitorModule(_sampler, _timer, _tooltip, _notification, _clock, _view);
}
