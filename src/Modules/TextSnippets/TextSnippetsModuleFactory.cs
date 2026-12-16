using Trayforge.Core.Modules;

namespace Trayforge.Modules.TextSnippets;

public sealed class TextSnippetsModuleFactory : IModuleFactory
{
    private readonly TextSnippetStore _store;

    public TextSnippetsModuleFactory(TextSnippetStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
    }

    public string Id => TextSnippetsModule.ModuleId;

    public string Name => TextSnippetsModule.DisplayName;

    public string Description => TextSnippetsModule.Summary;

    public ModuleSettingsSection SettingsSection { get; } = new("Snippets", Array.Empty<SettingField>());

    public ITrayModule Create() => new TextSnippetsModule(_store);
}
