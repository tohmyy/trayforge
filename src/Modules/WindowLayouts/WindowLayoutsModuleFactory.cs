using Trayforge.Core.Modules;

namespace Trayforge.Modules.WindowLayouts;

public sealed class WindowLayoutsModuleFactory : IModuleFactory
{
    private readonly WindowLayoutsCommands _commands;
    private readonly WindowLayoutStore _store;

    public WindowLayoutsModuleFactory(WindowLayoutsCommands commands, WindowLayoutStore store)
    {
        ArgumentNullException.ThrowIfNull(commands);
        ArgumentNullException.ThrowIfNull(store);
        _commands = commands;
        _store = store;
    }

    public string Id => WindowLayoutsModule.ModuleId;

    public string Name => WindowLayoutsModule.DisplayName;

    public string Description => WindowLayoutsModule.Summary;

    public ModuleSettingsSection SettingsSection { get; } = new("Window layouts", Array.Empty<SettingField>());

    public ITrayModule Create() => new WindowLayoutsModule(_commands, _store);
}
