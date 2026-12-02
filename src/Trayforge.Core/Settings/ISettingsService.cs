using Trayforge.Core.Modules;

namespace Trayforge.Core.Settings;

public interface ISettingsService : ISettingsReader
{
    string Location { get; }

    int SchemaVersion { get; }

    void Load();

    void Save();

    void SetModuleEnabled(string moduleId, bool enabled);

    void SetBoolean(string moduleId, string key, bool value);

    void SetString(string moduleId, string key, string value);
}
