using Trayforge.Core.Modules;

namespace Trayforge.Core.Settings;

public interface ISettingsService : ISettingsReader
{
    string Location { get; }

    int SchemaVersion { get; }

    /// <summary>
    /// The module the settings window had selected, or null when none has been stored.
    /// </summary>
    string? LastSelectedModuleId { get; }

    /// <summary>
    /// Stores <paramref name="moduleId"/> as the settings window's last selection.
    /// Does not write the store; call <see cref="Save"/>.
    /// </summary>
    void SetLastSelectedModuleId(string moduleId);

    /// <summary>
    /// Whether Trayforge should register itself to start when the user signs in to Windows.
    /// Off until the user turns it on.
    /// </summary>
    bool StartWithWindows { get; }

    /// <summary>
    /// Stores whether Trayforge should start at sign-in.
    /// Does not write the store and does not touch the Run key; call <see cref="Save"/>
    /// and apply the registration separately.
    /// </summary>
    void SetStartWithWindows(bool enabled);

    void Load();

    void Save();

    /// <summary>
    /// The current settings document, using the same JSON <see cref="Save"/> writes.
    /// </summary>
    string ExportDocument();

    /// <summary>
    /// Migrates and validates <paramref name="json"/> without changing the running settings or the store.
    /// </summary>
    void ValidateImport(string json);

    /// <summary>
    /// Replaces the in-memory settings with <paramref name="json"/> after it migrates and validates.
    /// Does not write the store. A corrupt document or a newer schema throws
    /// <see cref="SettingsLoadException"/> and leaves the running settings unchanged.
    /// </summary>
    void ImportDocument(string json);

    void SetModuleEnabled(string moduleId, bool enabled);

    void SetBoolean(string moduleId, string key, bool value);

    void SetInteger(string moduleId, string key, int value);

    void SetString(string moduleId, string key, string value);
}
