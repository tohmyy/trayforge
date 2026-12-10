using System.Text.Json;
using Trayforge.Core.Settings;
using Trayforge.Core.Tests.Support;

namespace Trayforge.Core.Tests;

public class SettingsServiceTests
{
    [Fact]
    public void Missing_file_loads_defaults_and_does_not_write()
    {
        var (settings, store) = SettingsFactory.Create();

        Assert.Equal(SettingsSchema.Current, settings.SchemaVersion);
        Assert.False(settings.IsModuleEnabled("keep-awake"));
        Assert.Empty(settings.GetEnabledModuleIds());
        Assert.Equal(0, store.WriteCount);
    }

    [Fact]
    public void Save_then_load_round_trips_enabled_flag_and_both_setting_kinds()
    {
        using var temp = new TempDirectory();
        var path = Path.Combine(temp.Path, "nested", "settings.json");
        var first = new SettingsService(new JsonSettingsStore(path));
        first.Load();
        first.SetModuleEnabled("keep-awake", true);
        first.SetBoolean("keep-awake", "keepDisplayOn", true);
        first.SetString("keep-awake", "label", "don't sleep");
        first.Save();

        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(path)!, "*.tmp"));

        var second = new SettingsService(new JsonSettingsStore(path));
        second.Load();

        Assert.True(second.IsModuleEnabled("keep-awake"));
        Assert.True(second.GetBoolean("keep-awake", "keepDisplayOn", false));
        Assert.Equal("don't sleep", second.GetString("keep-awake", "label"));
        Assert.Equal(new[] { "keep-awake" }, second.GetEnabledModuleIds().ToArray());
    }

    [Fact]
    public void Boolean_and_string_writes_do_not_clobber_each_other_or_enable_the_module()
    {
        var (settings, store) = SettingsFactory.Create();

        settings.SetBoolean("keep-awake", "keepDisplayOn", false);
        settings.SetString("keep-awake", "label", "desk");

        Assert.False(settings.IsModuleEnabled("keep-awake"));
        Assert.False(settings.GetBoolean("keep-awake", "keepDisplayOn", true));
        Assert.Equal("desk", settings.GetString("keep-awake", "label"));
        settings.Save();
        Assert.Contains("\"keepDisplayOn\": false", store.Contents, StringComparison.Ordinal);
        Assert.Contains("\"label\": \"desk\"", store.Contents, StringComparison.Ordinal);
    }

    [Fact]
    public void A_value_of_the_wrong_json_kind_falls_back_to_the_default()
    {
        var (settings, _) = SettingsFactory.Create();
        settings.SetString("keep-awake", "keepDisplayOn", "yes");

        Assert.False(settings.GetBoolean("keep-awake", "keepDisplayOn", false));
        Assert.Equal("yes", settings.GetString("keep-awake", "keepDisplayOn"));
        Assert.Null(settings.GetString("keep-awake", "missing"));
        Assert.Equal(4, settings.GetInteger("keep-awake", "keepDisplayOn", 4));
    }

    [Fact]
    public void Integer_setting_round_trips_as_a_json_number()
    {
        using var temp = new TempDirectory();
        var path = Path.Combine(temp.Path, "settings.json");
        var first = new SettingsService(new JsonSettingsStore(path));
        first.Load();
        first.SetInteger("clipboard-history", "maxEntries", 25);
        first.SetBoolean("clipboard-history", "paused", true);
        first.Save();

        Assert.False(first.IsModuleEnabled("clipboard-history"));

        var second = new SettingsService(new JsonSettingsStore(path));
        second.Load();

        Assert.Equal(25, second.GetInteger("clipboard-history", "maxEntries", 50));
        Assert.True(second.GetBoolean("clipboard-history", "paused", false));
        Assert.Equal(50, second.GetInteger("clipboard-history", "missing", 50));
        Assert.Equal(7, second.GetInteger("clipboard-history", "paused", 7));
        Assert.Contains("\"maxEntries\": 25", File.ReadAllText(path), StringComparison.Ordinal);

        second.SetString("clipboard-history", "maxEntries", "25");
        Assert.Equal(40, second.GetInteger("clipboard-history", "maxEntries", 40));
    }

    [Fact]
    public void Invalid_ids_and_use_before_load_are_rejected()
    {
        var store = new MemorySettingsStore();
        var settings = new SettingsService(store);

        Assert.Throws<InvalidOperationException>(() => settings.IsModuleEnabled("keep-awake"));
        Assert.Throws<InvalidOperationException>(() => settings.LastSelectedModuleId);
        Assert.Throws<InvalidOperationException>(() => settings.StartWithWindows);
        Assert.Throws<InvalidOperationException>(() => settings.SetStartWithWindows(true));
        settings.Load();
        Assert.Throws<ArgumentException>(() => settings.SetModuleEnabled("Not Valid", true));
        Assert.Throws<ArgumentException>(() => settings.SetBoolean("keep-awake", "bad-key", true));
        Assert.Throws<ArgumentException>(() => settings.SetInteger("keep-awake", "bad-key", 1));
        Assert.Throws<ArgumentException>(() => settings.GetInteger("keep-awake", "bad-key", 1));
        Assert.Throws<ArgumentException>(() => settings.SetLastSelectedModuleId("Not Valid"));
    }

    [Fact]
    public void Corrupt_json_throws_and_leaves_the_file_unchanged()
    {
        using var temp = new TempDirectory();
        var path = Path.Combine(temp.Path, "settings.json");
        File.WriteAllText(path, "{");
        var settings = new SettingsService(new JsonSettingsStore(path));

        var error = Assert.Throws<SettingsLoadException>(() => settings.Load());

        Assert.IsNotType<SettingsVersionException>(error);
        Assert.Equal("{", File.ReadAllText(path));
    }

    [Fact]
    public void An_empty_file_is_rejected()
    {
        var (thrown, _) = LoadFailure("   \n");
        Assert.IsType<SettingsLoadException>(thrown);
        Assert.Contains("empty", thrown.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void A_future_schema_throws_and_does_not_rewrite_the_file()
    {
        const string json = """
            {
              "schemaVersion": 9,
              "modules": {}
            }
            """;
        var store = new MemorySettingsStore { Contents = json };

        var error = Assert.Throws<SettingsVersionException>(() => new SettingsService(store).Load());

        Assert.Equal(9, error.FileVersion);
        Assert.Equal(SettingsSchema.Current, error.SupportedVersion);
        Assert.Equal(json, store.Contents);
        Assert.Equal(0, store.WriteCount);
    }

    [Fact]
    public void Loading_the_current_schema_does_not_rewrite_the_file()
    {
        const string json = """
            {
              "schemaVersion": 3,
              "lastSelectedModuleId": "keep-awake",
              "startWithWindows": true,
              "modules": {
                "keep-awake": {
                  "enabled": true,
                  "settings": {
                    "keepDisplayOn": false
                  }
                }
              }
            }
            """;
        var store = new MemorySettingsStore { Contents = json };
        var settings = new SettingsService(store);

        settings.Load();

        Assert.Equal(0, store.WriteCount);
        Assert.Equal(json, store.Contents);
        Assert.Equal("keep-awake", settings.LastSelectedModuleId);
        Assert.True(settings.StartWithWindows);
        Assert.True(settings.IsModuleEnabled("keep-awake"));
        Assert.False(settings.GetBoolean("keep-awake", "keepDisplayOn", true));
    }

    [Fact]
    public void Save_preserves_unknown_properties()
    {
        const string json = """
            {
              "schemaVersion": 2,
              "theme": "forge",
              "lastSelectedModuleId": "keep-awake",
              "modules": {
                "keep-awake": {
                  "enabled": true,
                  "note": "desk",
                  "settings": {
                    "keepDisplayOn": false
                  }
                }
              }
            }
            """;
        var (settings, store) = SettingsFactory.Create(json);
        settings.SetBoolean("keep-awake", "keepDisplayOn", true);
        settings.Save();

        using var document = JsonDocument.Parse(store.Contents!);
        Assert.Equal("forge", document.RootElement.GetProperty("theme").GetString());
        Assert.Equal("keep-awake", document.RootElement.GetProperty("lastSelectedModuleId").GetString());
        var module = document.RootElement.GetProperty("modules").GetProperty("keep-awake");
        Assert.Equal("desk", module.GetProperty("note").GetString());
        Assert.True(module.GetProperty("enabled").GetBoolean());
        Assert.True(module.GetProperty("settings").GetProperty("keepDisplayOn").GetBoolean());
    }

    [Fact]
    public void A_store_failure_is_wrapped_and_the_previous_file_stays()
    {
        using var temp = new TempDirectory();
        var blocked = Path.Combine(temp.Path, "not-a-directory");
        File.WriteAllText(blocked, "file");
        var settings = new SettingsService(new JsonSettingsStore(Path.Combine(blocked, "settings.json")));
        settings.Load();
        settings.SetModuleEnabled("keep-awake", true);

        var error = Assert.Throws<SettingsStoreException>(() => settings.Save());

        Assert.IsType<IOException>(error.InnerException);
        Assert.Equal("file", File.ReadAllText(blocked));
    }

    [Fact]
    public void Legacy_document_is_migrated_on_load_and_written_back()
    {
        var store = new MemorySettingsStore
        {
            Contents = """
                {
                  "theme": "forge",
                  "enabledModules": ["keep-awake", "clipboard-history"],
                  "moduleSettings": {
                    "keep-awake": { "keepDisplayOn": true }
                  }
                }
                """
        };
        var settings = new SettingsService(store);

        settings.Load();

        Assert.True(settings.IsModuleEnabled("keep-awake"));
        Assert.True(settings.IsModuleEnabled("clipboard-history"));
        Assert.True(settings.GetBoolean("keep-awake", "keepDisplayOn", false));
        Assert.Contains("\"schemaVersion\": 3", store.Contents, StringComparison.Ordinal);
        Assert.False(settings.StartWithWindows);
        Assert.Null(settings.LastSelectedModuleId);
        Assert.DoesNotContain("enabledModules", store.Contents, StringComparison.Ordinal);
        Assert.Contains("\"theme\": \"forge\"", store.Contents, StringComparison.Ordinal);
    }

    [Fact]
    public void A_schema_v1_file_is_migrated_on_load_and_written_back()
    {
        var store = new MemorySettingsStore
        {
            Contents = """
                {
                  "schemaVersion": 1,
                  "theme": "forge",
                  "lastSelectedModuleId": "clipboard-history",
                  "modules": {
                    "keep-awake": {
                      "enabled": true,
                      "settings": { "keepDisplayOn": true }
                    }
                  }
                }
                """
        };
        var settings = new SettingsService(store);

        settings.Load();

        Assert.Equal(1, store.WriteCount);
        Assert.Equal(SettingsSchema.Current, settings.SchemaVersion);
        Assert.Equal("clipboard-history", settings.LastSelectedModuleId);
        Assert.True(settings.IsModuleEnabled("keep-awake"));
        Assert.True(settings.GetBoolean("keep-awake", "keepDisplayOn", false));
        using var saved = JsonDocument.Parse(store.Contents!);
        Assert.Equal(3, saved.RootElement.GetProperty("schemaVersion").GetInt32());
        Assert.False(settings.StartWithWindows);
        Assert.False(saved.RootElement.GetProperty("startWithWindows").GetBoolean());
        Assert.Equal("forge", saved.RootElement.GetProperty("theme").GetString());
        Assert.Equal("clipboard-history", saved.RootElement.GetProperty("lastSelectedModuleId").GetString());
        Assert.True(saved.RootElement.GetProperty("modules").GetProperty("keep-awake").GetProperty("enabled").GetBoolean());
    }

    [Fact]
    public void A_current_file_with_an_unusable_selection_loads_and_is_not_rewritten()
    {
        const string json = """
            {
              "schemaVersion": 3,
              "lastSelectedModuleId": "Not Valid",
              "modules": {}
            }
            """;
        var store = new MemorySettingsStore { Contents = json };
        var settings = new SettingsService(store);

        settings.Load();

        Assert.Equal(0, store.WriteCount);
        Assert.Equal(json, store.Contents);
        Assert.Null(settings.LastSelectedModuleId);
        Assert.False(settings.StartWithWindows);
    }

    [Fact]
    public void Start_with_windows_is_off_by_default_and_round_trips()
    {
        var (settings, store) = SettingsFactory.Create();
        Assert.False(settings.StartWithWindows);
        Assert.Equal(0, store.WriteCount);

        settings.SetStartWithWindows(true);
        settings.Save();

        Assert.Contains("\"startWithWindows\": true", store.Contents, StringComparison.Ordinal);
        var (reloaded, _) = SettingsFactory.Create(store.Contents);
        Assert.True(reloaded.StartWithWindows);
    }

    [Fact]
    public void A_schema_v2_file_is_migrated_and_start_with_windows_defaults_off()
    {
        var store = new MemorySettingsStore
        {
            Contents = """
                {
                  "schemaVersion": 2,
                  "theme": "forge",
                  "lastSelectedModuleId": "keep-awake",
                  "modules": {
                    "keep-awake": { "enabled": true, "settings": {} }
                  }
                }
                """
        };
        var settings = new SettingsService(store);

        settings.Load();

        Assert.Equal(1, store.WriteCount);
        Assert.Equal(SettingsSchema.Current, settings.SchemaVersion);
        Assert.False(settings.StartWithWindows);
        Assert.Equal("keep-awake", settings.LastSelectedModuleId);
        Assert.True(settings.IsModuleEnabled("keep-awake"));
        using var saved = JsonDocument.Parse(store.Contents!);
        Assert.Equal(3, saved.RootElement.GetProperty("schemaVersion").GetInt32());
        Assert.False(saved.RootElement.GetProperty("startWithWindows").GetBoolean());
        Assert.Equal("forge", saved.RootElement.GetProperty("theme").GetString());
        Assert.Equal("keep-awake", saved.RootElement.GetProperty("lastSelectedModuleId").GetString());
    }

    [Fact]
    public void A_current_file_with_an_unusable_start_with_windows_value_loads_off_and_is_not_rewritten()
    {
        const string json = """
            {
              "schemaVersion": 3,
              "startWithWindows": "yes",
              "modules": {}
            }
            """;
        var store = new MemorySettingsStore { Contents = json };
        var settings = new SettingsService(store);

        settings.Load();

        Assert.Equal(0, store.WriteCount);
        Assert.Equal(json, store.Contents);
        Assert.False(settings.StartWithWindows);
    }

    private static (Exception Error, MemorySettingsStore Store) LoadFailure(string json)
    {
        var store = new MemorySettingsStore { Contents = json };
        var error = Assert.ThrowsAny<Exception>(() => new SettingsService(store).Load());
        return (error, store);
    }
}
