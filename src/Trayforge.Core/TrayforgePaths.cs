namespace Trayforge.Core;

/// <summary>
/// Locations Trayforge uses under the operating system's application-data folder.
/// On Windows that folder is <c>%APPDATA%</c>, so settings live in
/// <c>%APPDATA%\Trayforge\settings.json</c>.
/// </summary>
public static class TrayforgePaths
{
    public const string AppDirectoryName = "Trayforge";
    public const string SettingsFileName = "settings.json";
    public const string ModuleStorageDirectoryName = "modules";

    public static string AppDirectory(string? applicationDataRoot = null)
    {
        var root = string.IsNullOrWhiteSpace(applicationDataRoot)
            ? Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)
            : applicationDataRoot;
        if (string.IsNullOrWhiteSpace(root))
        {
            throw new InvalidOperationException("The application data folder is not available.");
        }

        return Path.Combine(root, AppDirectoryName);
    }

    public static string SettingsFile(string? applicationDataRoot = null)
        => Path.Combine(AppDirectory(applicationDataRoot), SettingsFileName);

    public static string ModuleStorageRoot(string? applicationDataRoot = null)
        => Path.Combine(AppDirectory(applicationDataRoot), ModuleStorageDirectoryName);
}
