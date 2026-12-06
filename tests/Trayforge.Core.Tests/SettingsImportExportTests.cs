using System.Text.Json;
using Trayforge.Core.Modules;
using Trayforge.Core.Settings;
using Trayforge.Core.Tests.Support;

namespace Trayforge.Core.Tests;

public class SettingsImportExportTests
{
    [Fact]
    public void Export_then_import_round_trips_the_document_and_keeps_unknown_properties()
    {
        using var temp = new TempDirectory();
        var sourcePath = Path.Combine(temp.Path, "source", "settings.json");
        Directory.CreateDirectory(Path.GetDirectoryName(sourcePath)!);
        File.WriteAllText(sourcePath, """
            {
              "schemaVersion": 1,
              "theme": "forge",
              "modules": {
                "keep-awake": {
                  "enabled": true,
                  "note": "desk",
                  "settings": {
                    "keepDisplayOn": false,
                    "label": "asleep"
                  }
                }
              }
            }
            """);
        var source = new SettingsService(new JsonSettingsStore(sourcePath));
        source.Load();
        source.SetBoolean("keep-awake", "keepDisplayOn", true);
        source.SetString("keep-awake", "label", "don't sleep");

        var exportPath = Path.Combine(temp.Path, "trayforge-settings.json");
        var exported = source.ExportDocument();
        File.WriteAllText(exportPath, exported);

        var destinationPath = Path.Combine(temp.Path, "destination", "settings.json");
        var destination = new SettingsService(new JsonSettingsStore(destinationPath));
        destination.Load();
        destination.SetModuleEnabled("clipboard-history", true);
        destination.SetString("clipboard-history", "label", "clips");
        destination.Save();
        var before = File.ReadAllText(destinationPath);

        var incoming = File.ReadAllText(exportPath);
        destination.ValidateImport(incoming);
        Assert.Equal(before, File.ReadAllText(destinationPath));
        Assert.True(destination.IsModuleEnabled("clipboard-history"));
        Assert.False(destination.IsModuleEnabled("keep-awake"));

        destination.ImportDocument(incoming);

        Assert.Equal(before, File.ReadAllText(destinationPath));
        Assert.True(destination.IsModuleEnabled("keep-awake"));
        Assert.False(destination.IsModuleEnabled("clipboard-history"));
        Assert.True(destination.GetBoolean("keep-awake", "keepDisplayOn", false));
        Assert.Equal("don't sleep", destination.GetString("keep-awake", "label"));
        Assert.Equal(SettingsSchema.Current, destination.SchemaVersion);

        destination.Save();
        using var saved = JsonDocument.Parse(File.ReadAllText(destinationPath));
        Assert.Equal("forge", saved.RootElement.GetProperty("theme").GetString());
        var module = saved.RootElement.GetProperty("modules").GetProperty("keep-awake");
        Assert.Equal("desk", module.GetProperty("note").GetString());
        Assert.True(module.GetProperty("enabled").GetBoolean());
        Assert.True(module.GetProperty("settings").GetProperty("keepDisplayOn").GetBoolean());
        Assert.Equal("don't sleep", module.GetProperty("settings").GetProperty("label").GetString());

        var reloaded = new SettingsService(new JsonSettingsStore(destinationPath));
        reloaded.Load();
        Assert.Equal(exported, reloaded.ExportDocument());
    }

    [Fact]
    public void A_legacy_document_is_migrated_before_it_replaces_settings()
    {
        using var temp = new TempDirectory();
        var path = Path.Combine(temp.Path, "settings.json");
        var settings = new SettingsService(new JsonSettingsStore(path));
        settings.Load();
        settings.SetModuleEnabled("clipboard-history", true);
        settings.Save();
        var before = File.ReadAllText(path);

        settings.ImportDocument("""
            {
              "theme": "forge",
              "enabledModules": ["keep-awake"],
              "moduleSettings": {
                "keep-awake": { "keepDisplayOn": true }
              }
            }
            """);

        Assert.Equal(before, File.ReadAllText(path));
        Assert.True(settings.IsModuleEnabled("keep-awake"));
        Assert.False(settings.IsModuleEnabled("clipboard-history"));
        Assert.True(settings.GetBoolean("keep-awake", "keepDisplayOn", false));
        Assert.Equal(SettingsSchema.Current, settings.SchemaVersion);

        settings.Save();
        var saved = File.ReadAllText(path);
        Assert.Contains("\"schemaVersion\": 3", saved, StringComparison.Ordinal);
        Assert.Contains("\"startWithWindows\": false", saved, StringComparison.Ordinal);
        Assert.DoesNotContain("enabledModules", saved, StringComparison.Ordinal);
        Assert.Contains("\"theme\": \"forge\"", saved, StringComparison.Ordinal);
    }

    [Fact]
    public void A_future_schema_leaves_running_settings_and_the_file_unchanged()
    {
        using var temp = new TempDirectory();
        var path = Path.Combine(temp.Path, "settings.json");
        var settings = Loaded(path);
        var before = File.ReadAllText(path);
        const string incoming = """
            {
              "schemaVersion": 9,
              "modules": {}
            }
            """;

        var fromValidate = Assert.Throws<SettingsVersionException>(() => settings.ValidateImport(incoming));
        var fromImport = Assert.Throws<SettingsVersionException>(() => settings.ImportDocument(incoming));

        Assert.Equal(9, fromValidate.FileVersion);
        Assert.Equal(SettingsSchema.Current, fromValidate.SupportedVersion);
        Assert.Equal(9, fromImport.FileVersion);
        Assert.Equal(SettingsSchema.Current, fromImport.SupportedVersion);
        Assert.Equal(before, File.ReadAllText(path));
        Assert.True(settings.IsModuleEnabled("keep-awake"));
        Assert.True(settings.GetBoolean("keep-awake", "keepDisplayOn", false));
        Assert.Equal("desk", settings.GetString("keep-awake", "label"));
    }

    [Fact]
    public void Invalid_json_leaves_running_settings_and_the_file_unchanged()
    {
        using var temp = new TempDirectory();
        var path = Path.Combine(temp.Path, "settings.json");
        var settings = Loaded(path);
        var before = File.ReadAllText(path);

        var fromValidate = Assert.Throws<SettingsLoadException>(() => settings.ValidateImport("{"));
        var fromImport = Assert.Throws<SettingsLoadException>(() => settings.ImportDocument("{"));

        Assert.IsNotType<SettingsVersionException>(fromValidate);
        Assert.IsNotType<SettingsVersionException>(fromImport);
        Assert.Equal(before, File.ReadAllText(path));
        Assert.True(settings.IsModuleEnabled("keep-awake"));
        Assert.True(settings.GetBoolean("keep-awake", "keepDisplayOn", false));
        Assert.Equal("desk", settings.GetString("keep-awake", "label"));
    }

    [Fact]
    public void The_controller_saves_an_import_and_refreshes_modules_that_stay_running()
    {
        using var temp = new TempDirectory();
        var path = Path.Combine(temp.Path, "settings.json");
        var settings = new SettingsService(new JsonSettingsStore(path));
        settings.Load();
        settings.SetModuleEnabled("alpha", true);
        settings.SetString("alpha", "label", "old");
        settings.Save();

        var alpha = new FakeModule("alpha", "Alpha", "One.");
        var beta = new FakeModule("beta", "Beta", "Two.");
        var registry = new ModuleRegistry();
        registry.Register(new FakeFactory("alpha", "Alpha", "One.", () => alpha));
        registry.Register(new FakeFactory("beta", "Beta", "Two.", () => beta));
        using var host = new ModuleHost(registry, settings, new ListModuleLog(), temp.Path);
        host.Apply();
        var controller = new ModuleController(host, settings);
        var changed = 0;
        controller.Changed += (_, _) => changed++;

        controller.ImportDocument("""
            {
              "schemaVersion": 1,
              "modules": {
                "alpha": { "enabled": true, "settings": { "label": "new" } },
                "beta": { "enabled": true, "settings": {} }
              }
            }
            """);

        Assert.Equal("new", settings.GetString("alpha", "label"));
        Assert.True(settings.IsModuleEnabled("beta"));
        Assert.Equal(1, alpha.SettingsChangedCalls);
        Assert.True(alpha.IsActive);
        Assert.True(beta.IsActive);
        Assert.Equal(1, beta.EnableCalls);
        Assert.Equal(0, beta.SettingsChangedCalls);
        Assert.Equal(1, changed);
        Assert.Contains("\"label\": \"new\"", File.ReadAllText(path), StringComparison.Ordinal);

        var calls = alpha.SettingsChangedCalls;
        Assert.Throws<SettingsLoadException>(() => controller.ImportDocument("{"));

        Assert.Equal("new", settings.GetString("alpha", "label"));
        Assert.Equal(calls, alpha.SettingsChangedCalls);
        Assert.True(beta.IsActive);
        Assert.Equal(1, changed);
        Assert.Contains("\"label\": \"new\"", File.ReadAllText(path), StringComparison.Ordinal);
    }

    private static SettingsService Loaded(string path)
    {
        var settings = new SettingsService(new JsonSettingsStore(path));
        settings.Load();
        settings.SetModuleEnabled("keep-awake", true);
        settings.SetBoolean("keep-awake", "keepDisplayOn", true);
        settings.SetString("keep-awake", "label", "desk");
        settings.Save();
        return settings;
    }
}
