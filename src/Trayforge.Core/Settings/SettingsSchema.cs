namespace Trayforge.Core.Settings;

public static class SettingsSchema
{
    /// <summary>
    /// The schema this build writes. Older documents are migrated up to this version on load.
    /// Version 2 adds <c>lastSelectedModuleId</c>, the module the settings window had selected.
    /// </summary>
    public const int Current = 2;
}
