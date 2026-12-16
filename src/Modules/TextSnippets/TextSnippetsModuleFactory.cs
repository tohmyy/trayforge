using Trayforge.Core.Modules;

namespace Trayforge.Modules.TextSnippets;

public sealed class TextSnippetsModuleFactory : IModuleFactory
{
    private readonly TextSnippetStore _store;
    private readonly IKeyboardHook _keyboard;

    public TextSnippetsModuleFactory(TextSnippetStore store, IKeyboardHook keyboard)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(keyboard);
        _store = store;
        _keyboard = keyboard;
    }

    public string Id => TextSnippetsModule.ModuleId;

    public string Name => TextSnippetsModule.DisplayName;

    public string Description => TextSnippetsModule.Summary;

    public ModuleSettingsSection SettingsSection { get; } = new(
        "Expansion",
        new[]
        {
            new SettingField(
                TextSnippetsModule.ExpansionPrefixSetting,
                "Expansion prefix",
                FormattableString.Invariant(
                    $"Typed in front of a snippet name while this module is on. ;addr replaces that token with the snippet named addr. Leave this blank to turn expansion off. Use 1 to {SnippetExpander.MaxPrefixLength} characters and no spaces."),
                SettingKind.Text,
                stringDefault: "")
        });

    public ITrayModule Create() => new TextSnippetsModule(_store, _keyboard);
}
