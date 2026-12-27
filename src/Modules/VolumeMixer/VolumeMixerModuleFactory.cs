using Trayforge.Core.Modules;

namespace Trayforge.Modules.VolumeMixer;

public sealed class VolumeMixerModuleFactory : IModuleFactory
{
    private readonly IAudioSessionCatalog _catalog;
    private readonly IVolumeMixerView _view;

    public VolumeMixerModuleFactory(IAudioSessionCatalog catalog, IVolumeMixerView view)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(view);
        _catalog = catalog;
        _view = view;
    }

    public string Id => VolumeMixerModule.ModuleId;

    public string Name => VolumeMixerModule.DisplayName;

    public string Description => VolumeMixerModule.Summary;

    public ModuleSettingsSection SettingsSection { get; } = new("Per-app volume", Array.Empty<SettingField>());

    public ITrayModule Create() => new VolumeMixerModule(_catalog, _view);
}
