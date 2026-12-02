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

    public void SetBoolean(string moduleId, string key, bool value)
    {
        _settings.SetBoolean(moduleId, key, value);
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
}
