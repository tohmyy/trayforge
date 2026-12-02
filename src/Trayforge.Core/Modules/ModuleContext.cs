namespace Trayforge.Core.Modules;

public sealed class ModuleContext : IModuleContext
{
    private readonly string _storageDirectory;

    public ModuleContext(string moduleId, ISettingsReader settings, IModuleLog log, string storageDirectory)
    {
        ModuleIds.ThrowIfInvalid(moduleId);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(log);
        if (string.IsNullOrWhiteSpace(storageDirectory))
        {
            throw new ArgumentException("A storage directory is required.", nameof(storageDirectory));
        }

        ModuleId = moduleId;
        Settings = settings;
        Log = log;
        _storageDirectory = storageDirectory;
    }

    public string ModuleId { get; }

    public ISettingsReader Settings { get; }

    public IModuleLog Log { get; }

    public string StorageDirectory => _storageDirectory;

    public string PrepareStorageDirectory()
    {
        Directory.CreateDirectory(_storageDirectory);
        return _storageDirectory;
    }
}
