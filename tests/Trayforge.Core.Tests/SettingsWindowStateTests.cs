using Trayforge.Core;
using Trayforge.Core.Settings;
using Trayforge.Core.Shell;
using Trayforge.Core.Tests.Support;

namespace Trayforge.Core.Tests;

public class SettingsWindowStateTests
{
    [Fact]
    public void The_last_selected_module_is_remembered_and_restored_on_the_next_open()
    {
        using var temp = new TempDirectory();
        var path = TrayforgePaths.SettingsFile(temp.Path);
        var settings = new SettingsService(new JsonSettingsStore(path));
        settings.Load();
        settings.SetModuleEnabled("keep-awake", true);
        settings.SetString("keep-awake", "label", "desk");
        settings.Save();

        var modules = new[] { "keep-awake", "clipboard-history", "snippets" };
        var state = new SettingsWindowState(settings, new RecordingExplorer());
        Assert.Equal("keep-awake", state.RestoreSelection(modules));

        state.RememberSelection("clipboard-history");
        Assert.Equal("clipboard-history", settings.LastSelectedModuleId);
        Assert.Equal("snippets", state.RestoreSelection(modules, "snippets"));
        Assert.Contains("\"lastSelectedModuleId\": \"clipboard-history\"", File.ReadAllText(path), StringComparison.Ordinal);
        Assert.Contains("\"label\": \"desk\"", File.ReadAllText(path), StringComparison.Ordinal);

        var written = File.ReadAllText(path);
        state.RememberSelection("clipboard-history");
        Assert.Equal(written, File.ReadAllText(path));

        var reloaded = new SettingsService(new JsonSettingsStore(path));
        reloaded.Load();
        var nextOpen = new SettingsWindowState(reloaded, new RecordingExplorer());

        Assert.Equal("clipboard-history", nextOpen.RestoreSelection(modules));
        Assert.Equal("clipboard-history", reloaded.LastSelectedModuleId);
        Assert.True(reloaded.IsModuleEnabled("keep-awake"));
        Assert.Equal("desk", reloaded.GetString("keep-awake", "label"));
    }

    [Fact]
    public void An_unknown_or_missing_module_id_falls_back_to_the_first_module()
    {
        var modules = new[] { "keep-awake", "clipboard-history" };

        var (missing, missingStore) = SettingsFactory.Create();
        var missingState = new SettingsWindowState(missing, new RecordingExplorer());
        Assert.Null(missing.LastSelectedModuleId);
        Assert.Equal("keep-awake", missingState.RestoreSelection(modules));
        Assert.Null(missingState.RestoreSelection(Array.Empty<string>()));
        Assert.Equal(0, missingStore.WriteCount);

        var (unknown, _) = SettingsFactory.Create();
        unknown.SetLastSelectedModuleId("not-installed");
        var unknownState = new SettingsWindowState(unknown, new RecordingExplorer());
        Assert.Equal("not-installed", unknown.LastSelectedModuleId);
        Assert.Equal("keep-awake", unknownState.RestoreSelection(modules));

        const string stored = """
            {
              "schemaVersion": 2,
              "lastSelectedModuleId": "retired-module",
              "modules": {}
            }
            """;
        var (loaded, loadedStore) = SettingsFactory.Create(stored);
        Assert.Equal(0, loadedStore.WriteCount);
        Assert.Equal("retired-module", loaded.LastSelectedModuleId);
        Assert.Equal(
            "keep-awake",
            new SettingsWindowState(loaded, new RecordingExplorer()).RestoreSelection(modules));

        var (omitted, _) = SettingsFactory.Create("""
            {
              "schemaVersion": 2,
              "modules": {
                "keep-awake": { "enabled": true, "settings": {} }
              }
            }
            """);
        Assert.Null(omitted.LastSelectedModuleId);
        Assert.Equal(
            "keep-awake",
            new SettingsWindowState(omitted, new RecordingExplorer()).RestoreSelection(modules));
    }

    [Fact]
    public void Open_folder_asks_explorer_to_select_the_settings_file()
    {
        using var temp = new TempDirectory();
        var file = TrayforgePaths.SettingsFile(temp.Path);
        var settings = new SettingsService(new JsonSettingsStore(file));
        settings.Load();
        var explorer = new RecordingExplorer();
        var state = new SettingsWindowState(settings, explorer);

        state.OpenSettingsFolder();

        var call = Assert.Single(explorer.Calls);
        Assert.Equal(Path.GetFullPath(TrayforgePaths.AppDirectory(temp.Path)), call.FolderPath);
        Assert.Equal(Path.GetFullPath(file), call.FilePath);
        Assert.Equal(TrayforgePaths.SettingsFileName, Path.GetFileName(call.FilePath));
        Assert.Equal(call.FolderPath, Path.GetDirectoryName(call.FilePath));
        Assert.Equal(Path.GetFullPath(file), settings.Location);
    }

    private sealed class RecordingExplorer : IFileExplorer
    {
        public List<(string FolderPath, string FilePath)> Calls { get; } = new();

        public void OpenFolderWithFileSelected(string folderPath, string filePath)
            => Calls.Add((folderPath, filePath));
    }
}
