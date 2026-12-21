using Trayforge.Core.Modules;

namespace Trayforge.Modules.Screenshot;

public sealed class ScreenshotModuleFactory : IModuleFactory
{
    private readonly ScreenshotCommands _commands;

    public ScreenshotModuleFactory(ScreenshotCommands commands)
    {
        ArgumentNullException.ThrowIfNull(commands);
        _commands = commands;
    }

    public string Id => ScreenshotModule.ModuleId;

    public string Name => ScreenshotModule.DisplayName;

    public string Description => ScreenshotModule.Summary;

    public ModuleSettingsSection SettingsSection { get; } = new("Screenshot", Array.Empty<SettingField>());

    public ITrayModule Create() => new ScreenshotModule(_commands);
}
