namespace Trayforge.Core.Modules;

/// <summary>
/// A tray module. Trayforge creates an instance only while the module is enabled,
/// then calls <see cref="Enable"/>. Turning it off calls <see cref="Disable"/> and disposes it.
/// </summary>
public interface ITrayModule : IDisposable
{
    string Id { get; }

    string Name { get; }

    string Description { get; }

    /// <summary>True after <see cref="Enable"/> has succeeded and before <see cref="Disable"/>.</summary>
    bool IsActive { get; }

    void Enable(IModuleContext context);

    void Disable();

    /// <summary>
    /// Called when the module is active and its saved settings have changed.
    /// Implementations re-read settings from <see cref="IModuleContext.Settings"/>.
    /// </summary>
    void OnSettingsChanged();

    /// <summary>
    /// Runs a settings-section action while this module is active.
    /// Returns false when <paramref name="key"/> is not one of this module's actions.
    /// </summary>
    bool TryRunAction(string key) => false;
}

/// <summary>
/// Describes a module and creates it on demand. The host calls <see cref="Create"/>
/// only when the module is enabled, so a disabled module is never instantiated.
/// </summary>
public interface IModuleFactory
{
    string Id { get; }

    string Name { get; }

    string Description { get; }

    ModuleSettingsSection SettingsSection { get; }

    ITrayModule Create();

    /// <summary>
    /// Runs a settings-section action while this module is not loaded.
    /// Returns false when <paramref name="key"/> is not one of this module's actions.
    /// The host calls this instead of <see cref="ITrayModule.TryRunAction"/> so the action
    /// still works after the module has been turned off.
    /// </summary>
    bool TryRunAction(string key, IModuleContext context) => false;
}

/// <summary>
/// Services handed to a module for the time it is enabled.
/// <see cref="Settings"/> is the live store: later reads see later edits.
/// </summary>
public interface IModuleContext
{
    string ModuleId { get; }

    ISettingsReader Settings { get; }

    IModuleLog Log { get; }

    /// <summary>Directory reserved for this module. The directory is not created yet.</summary>
    string StorageDirectory { get; }

    /// <summary>Creates <see cref="StorageDirectory"/> and returns it.</summary>
    string PrepareStorageDirectory();
}

public interface IModuleLog
{
    void Info(string moduleId, string message);

    void ReportError(string moduleId, string message, Exception? exception = null);
}

/// <summary>Read-only view of saved settings used by running modules.</summary>
public interface ISettingsReader
{
    bool IsModuleEnabled(string moduleId);

    IReadOnlyCollection<string> GetEnabledModuleIds();

    bool GetBoolean(string moduleId, string key, bool defaultValue);

    int GetInteger(string moduleId, string key, int defaultValue);

    string? GetString(string moduleId, string key);
}
