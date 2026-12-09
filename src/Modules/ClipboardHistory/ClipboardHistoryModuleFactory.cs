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

    public ModuleSettingsSection SettingsSection { get; } = new("History", Array.Empty<SettingField>());

    public ITrayModule Create() => new ClipboardHistoryModule(_clipboard, _changes, _view);
}
