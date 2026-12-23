using Trayforge.Core.Modules;

namespace Trayforge.Modules.FileShelf;

public sealed class FileShelfModuleFactory : IModuleFactory
{
    private readonly FileShelfStore _store;
    private readonly IFileShelfView _view;

    public FileShelfModuleFactory(FileShelfStore store, IFileShelfView view)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(view);
        _store = store;
        _view = view;
    }

    public string Id => FileShelfModule.ModuleId;

    public string Name => FileShelfModule.DisplayName;

    public string Description => FileShelfModule.Summary;

    public ModuleSettingsSection SettingsSection { get; } = new("File shelf", Array.Empty<SettingField>());

    public ITrayModule Create() => new FileShelfModule(_store, _view);
}
