namespace Trayforge.Core.Settings;

public static class SettingsSchema
{
    /// <summary>
    /// The schema this build writes. Older documents are migrated up to this version on load.
    /// Version 2 adds <c>lastSelectedModuleId</c>, the module the settings window had selected.
    /// Version 3 adds <c>startWithWindows</c>, whether Trayforge registers itself to start at sign-in.
    /// </summary>
    public const int Current = 3;
}
