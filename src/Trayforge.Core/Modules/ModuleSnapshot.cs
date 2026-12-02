namespace Trayforge.Core.Modules;

/// <summary>
/// A point-in-time view of one registered module. <see cref="IsLoaded"/> is false
/// while the module is off or after a start failure, which means no instance exists.
/// </summary>
public sealed record ModuleSnapshot(
    string Id,
    string Name,
    string Description,
    bool IsEnabledInSettings,
    bool IsLoaded,
    bool IsActive,
    string? Fault,
    ModuleSettingsSection SettingsSection);
