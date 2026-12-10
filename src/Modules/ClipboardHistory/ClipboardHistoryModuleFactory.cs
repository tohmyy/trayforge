using Trayforge.Core.Modules;

namespace Trayforge.Modules.ClipboardHistory;

public sealed class ClipboardHistoryModuleFactory : IModuleFactory
{
    private readonly IClipboard _clipboard;
    private readonly IClipboardChangeSource _changes;
    private readonly IClipboardHistoryView _view;

    public ClipboardHistoryModuleFactory(IClipboard clipboard, IClipboardChangeSource changes, IClipboardHistoryView view)
    {
        ArgumentNullException.ThrowIfNull(clipboard);
        ArgumentNullException.ThrowIfNull(changes);
        ArgumentNullException.ThrowIfNull(view);
        _clipboard = clipboard;
        _changes = changes;
        _view = view;
    }

    public string Id => ClipboardHistoryModule.ModuleId;

    public string Name => ClipboardHistoryModule.DisplayName;

    public string Description => ClipboardHistoryModule.Summary;

    public ModuleSettingsSection SettingsSection { get; } = new(
        "History",
        new[]
        {
            new SettingField(
                ClipboardHistoryModule.MaxEntriesSetting,
                "Maximum entries",
                FormattableString.Invariant(
                    $"Oldest entries are dropped after this many. Use a whole number from {ClipboardHistoryModule.MinimumMaxEntries} to {ClipboardHistoryModule.MaximumMaxEntries}. The default is {ClipboardHistoryModule.DefaultMaxEntries}."),
                SettingKind.Number,
                intDefault: ClipboardHistoryModule.DefaultMaxEntries,
                intMinimum: ClipboardHistoryModule.MinimumMaxEntries,
                intMaximum: ClipboardHistoryModule.MaximumMaxEntries),
            new SettingField(
                ClipboardHistoryModule.PausedSetting,
                "Pause recording",
                "New copies are ignored until you turn this off. Entries already saved stay in the list.",
                SettingKind.Boolean)
        },
        new[]
        {
            new SettingAction(
                ClipboardHistoryModule.ClearAction,
                "Clear history",
                "Removes every saved entry from this machine.",
                "Clear every saved clipboard entry? This cannot be undone.")
        });

    public ITrayModule Create() => new ClipboardHistoryModule(_clipboard, _changes, _view);

    public bool TryRunAction(string key, IModuleContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!string.Equals(key, ClipboardHistoryModule.ClearAction, StringComparison.Ordinal))
        {
            return false;
        }

        ClipboardHistoryStore.ClearFile(context.StorageDirectory);
        context.Log.Info(Id, "Clipboard history cleared.");
        return true;
    }
}
