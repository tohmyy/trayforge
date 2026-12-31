using Trayforge.Core.Modules;

namespace Trayforge.Modules.WindowSnapping;

public sealed class WindowSnappingModuleFactory : IModuleFactory
{
    private readonly WindowSnappingCommands _commands;
    private readonly ISnapHotkeys _hotkeys;

    public WindowSnappingModuleFactory(WindowSnappingCommands commands, ISnapHotkeys hotkeys)
    {
        ArgumentNullException.ThrowIfNull(commands);
        ArgumentNullException.ThrowIfNull(hotkeys);
        _commands = commands;
        _hotkeys = hotkeys;
    }

    public string Id => WindowSnappingModule.ModuleId;

    public string Name => WindowSnappingModule.DisplayName;

    public string Description => WindowSnappingModule.Summary;

    public ModuleSettingsSection SettingsSection { get; } = new("Window snapping", Array.Empty<SettingField>());

    public ITrayModule Create() => new WindowSnappingModule(_commands, _hotkeys);
}
