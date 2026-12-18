using Trayforge.Core.Modules;

namespace Trayforge.Modules.UrlCleaner;

public sealed class UrlCleanerModuleFactory : IModuleFactory
{
    private readonly IClipboard _clipboard;
    private readonly IClipboardChangeSource _changes;
    private readonly UrlCleanerPreviewStore _preview;

    public UrlCleanerModuleFactory(IClipboard clipboard, IClipboardChangeSource changes, UrlCleanerPreviewStore preview)
    {
        ArgumentNullException.ThrowIfNull(clipboard);
        ArgumentNullException.ThrowIfNull(changes);
        ArgumentNullException.ThrowIfNull(preview);
        _clipboard = clipboard;
        _changes = changes;
        _preview = preview;
    }

    public string Id => UrlCleanerModule.ModuleId;

    public string Name => UrlCleanerModule.DisplayName;

    public string Description => UrlCleanerModule.Summary;

    public ModuleSettingsSection SettingsSection { get; } = new(
        "Links",
        new[]
        {
            new SettingField(
                UrlCleanerModule.StripParametersSetting,
                "Also strip",
                "Extra query parameter names to remove, in addition to utm_source, utm_medium, utm_campaign, utm_term, utm_content, gclid, and fbclid. Separate names with commas, semicolons, spaces, or new lines. Matching ignores case and is exact, so utm does not remove utm_source.",
                SettingKind.Text,
                stringDefault: ""),
            new SettingField(
                UrlCleanerModule.KeepParametersSetting,
                "Always keep",
                "Query parameter names to leave on the link. Separate names with commas, semicolons, spaces, or new lines. A name here stays even when it is in the built-in list or in Also strip. Matching ignores case.",
                SettingKind.Text,
                stringDefault: "")
        });

    public ITrayModule Create() => new UrlCleanerModule(_clipboard, _changes, _preview);
}
