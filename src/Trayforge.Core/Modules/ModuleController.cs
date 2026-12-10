using Trayforge.Core.Settings;

namespace Trayforge.Core.Modules;

/// <summary>
/// Saves a settings change and then asks the host to load, unload, or refresh the module.
/// This is the sequence the tray menu and the settings window both use.
/// </summary>
public sealed class ModuleController
{
    private readonly ModuleHost _host;
    private readonly ISettingsService _settings;

    public ModuleController(ModuleHost host, ISettingsService settings)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(settings);
        _host = host;
        _settings = settings;
    }

    public event EventHandler? Changed;

    public IReadOnlyList<string> UnknownEnabledModules => _host.UnknownEnabledModules;

    public IReadOnlyList<ModuleSnapshot> GetSnapshots() => _host.GetSnapshots();

    public void SetEnabled(string moduleId, bool enabled)
    {
        _settings.SetModuleEnabled(moduleId, enabled);
        _settings.Save();
        _host.Apply();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Starts <paramref name="moduleId"/> when it is enabled and not loaded, then notifies listeners.
    /// A module that is off or already running is left alone, and so is every other module.
    /// </summary>
    public void Retry(string moduleId)
    {
        _host.Retry(moduleId);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void SetBoolean(string moduleId, string key, bool value)
    {
        _settings.SetBoolean(moduleId, key, value);
        _settings.Save();
        _host.NotifySettingsChanged(moduleId);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void SetInteger(string moduleId, string key, int value)
    {
        _settings.SetInteger(moduleId, key, value);
        _settings.Save();
        _host.NotifySettingsChanged(moduleId);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void SetString(string moduleId, string key, string value)
    {
        _settings.SetString(moduleId, key, value);
        _settings.Save();
        _host.NotifySettingsChanged(moduleId);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Runs a settings-section action. A loaded module handles it; otherwise the factory does,
    /// so the action still works while the module is off. Returns false when the module or the action is unknown.
    /// </summary>
    public bool RunAction(string moduleId, string key)
    {
        var ran = _host.RunAction(moduleId, key);
        if (ran)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }

        return ran;
    }

    /// <summary>
    /// Replaces the running settings with <paramref name="json"/> after it validates,
    /// saves them, and starts, stops, or refreshes modules to match.
    /// </summary>
    public void ImportDocument(string json)
    {
        var alreadyRunning = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var snapshot in _host.GetSnapshots())
        {
            if (snapshot.IsLoaded)
            {
                alreadyRunning.Add(snapshot.Id);
            }
        }

        _settings.ImportDocument(json);
        _settings.Save();
        _host.Apply();
        foreach (var snapshot in _host.GetSnapshots())
        {
            if (snapshot.IsLoaded && alreadyRunning.Contains(snapshot.Id))
            {
                _host.NotifySettingsChanged(snapshot.Id);
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }
}
