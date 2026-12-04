using Trayforge.Core.Modules;
using Trayforge.Core.Settings;

namespace Trayforge.Core.Shell;

/// <summary>
/// Shell preferences for the settings window: which module was selected last,
/// and the request to show the settings file in File Explorer.
/// </summary>
public sealed class SettingsWindowState
{
    private readonly ISettingsService _settings;
    private readonly IFileExplorer _explorer;

    public SettingsWindowState(ISettingsService settings, IFileExplorer explorer)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(explorer);
        _settings = settings;
        _explorer = explorer;
    }

    /// <summary>
    /// The module to show. <paramref name="currentSelection"/> wins when it is still
    /// in <paramref name="moduleIds"/>. Otherwise the id stored in settings is used.
    /// An unknown or missing id falls back to the first module. An empty list selects nothing.
    /// </summary>
    public string? RestoreSelection(IReadOnlyList<string> moduleIds, string? currentSelection = null)
    {
        ArgumentNullException.ThrowIfNull(moduleIds);
        var preferred = string.IsNullOrEmpty(currentSelection)
            ? _settings.LastSelectedModuleId
            : currentSelection;
        return Resolve(preferred, moduleIds);
    }

    /// <summary>
    /// Saves <paramref name="moduleId"/> when it is not already the stored selection.
    /// </summary>
    public void RememberSelection(string moduleId)
    {
        ModuleIds.ThrowIfInvalid(moduleId);
        if (string.Equals(_settings.LastSelectedModuleId, moduleId, StringComparison.Ordinal))
        {
            return;
        }

        _settings.SetLastSelectedModuleId(moduleId);
        _settings.Save();
    }

    /// <summary>
    /// Asks File Explorer to open the settings folder with the settings file selected.
    /// </summary>
    public void OpenSettingsFolder()
    {
        var filePath = Path.GetFullPath(_settings.Location);
        var folderPath = Path.GetDirectoryName(filePath);
        if (string.IsNullOrEmpty(folderPath))
        {
            throw new InvalidOperationException($"The settings file '{filePath}' is not in a folder.");
        }

        _explorer.OpenFolderWithFileSelected(folderPath, filePath);
    }

    private static string? Resolve(string? storedId, IReadOnlyList<string> moduleIds)
    {
        if (moduleIds.Count == 0)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(storedId))
        {
            foreach (var id in moduleIds)
            {
                if (string.Equals(id, storedId, StringComparison.Ordinal))
                {
                    return id;
                }
            }
        }

        return moduleIds[0];
    }
}
