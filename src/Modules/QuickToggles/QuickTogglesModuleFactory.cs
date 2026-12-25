using Trayforge.Core.Modules;

namespace Trayforge.Modules.QuickToggles;

public sealed class QuickTogglesModuleFactory : IModuleFactory
{
    private readonly QuickTogglesCommands _commands;

    public QuickTogglesModuleFactory(QuickTogglesCommands commands)
    {
        ArgumentNullException.ThrowIfNull(commands);
        _commands = commands;
    }

    public string Id => QuickTogglesModule.ModuleId;

    public string Name => QuickTogglesModule.DisplayName;

    public string Description => QuickTogglesModule.Summary;

    public ModuleSettingsSection SettingsSection { get; } = new("Quick toggles", Array.Empty<SettingField>());

    public ITrayModule Create() => new QuickTogglesModule(_commands);
}
