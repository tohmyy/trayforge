using Trayforge.Core.Modules;

namespace Trayforge.Modules.PastePlainText;

public sealed class PastePlainTextModuleFactory : IModuleFactory
{
    private readonly PastePlainTextCommands _commands;

    public PastePlainTextModuleFactory(PastePlainTextCommands commands)
    {
        ArgumentNullException.ThrowIfNull(commands);
        _commands = commands;
    }

    public string Id => PastePlainTextModule.ModuleId;

    public string Name => PastePlainTextModule.DisplayName;

    public string Description => PastePlainTextModule.Summary;

    public ModuleSettingsSection SettingsSection { get; } = new("Paste", Array.Empty<SettingField>());

    public ITrayModule Create() => new PastePlainTextModule(_commands);
}
