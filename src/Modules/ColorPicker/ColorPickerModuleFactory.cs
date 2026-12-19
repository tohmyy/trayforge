using Trayforge.Core.Modules;

namespace Trayforge.Modules.ColorPicker;

public sealed class ColorPickerModuleFactory : IModuleFactory
{
    private readonly ColorPickerCommands _commands;
    private readonly ColorPickerStore _store;

    public ColorPickerModuleFactory(ColorPickerCommands commands, ColorPickerStore store)
    {
        ArgumentNullException.ThrowIfNull(commands);
        ArgumentNullException.ThrowIfNull(store);
        _commands = commands;
        _store = store;
    }

    public string Id => ColorPickerModule.ModuleId;

    public string Name => ColorPickerModule.DisplayName;

    public string Description => ColorPickerModule.Summary;

    public ModuleSettingsSection SettingsSection { get; } = new("Colors", Array.Empty<SettingField>());

    public ITrayModule Create() => new ColorPickerModule(_commands, _store);
}
