using Trayforge.Core.Modules;

namespace Trayforge.Modules.UrlCleaner;

public sealed class UrlCleanerModuleFactory : IModuleFactory
{
    private readonly IClipboard _clipboard;
    private readonly IClipboardChangeSource _changes;

    public UrlCleanerModuleFactory(IClipboard clipboard, IClipboardChangeSource changes)
    {
        ArgumentNullException.ThrowIfNull(clipboard);
        ArgumentNullException.ThrowIfNull(changes);
        _clipboard = clipboard;
        _changes = changes;
    }

    public string Id => UrlCleanerModule.ModuleId;

    public string Name => UrlCleanerModule.DisplayName;

    public string Description => UrlCleanerModule.Summary;

    public ModuleSettingsSection SettingsSection { get; } = new("Links", Array.Empty<SettingField>());

    public ITrayModule Create() => new UrlCleanerModule(_clipboard, _changes);
}
