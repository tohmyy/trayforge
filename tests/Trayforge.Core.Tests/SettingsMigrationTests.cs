using System.Text.Json.Nodes;
using Trayforge.Core.Settings;

namespace Trayforge.Core.Tests;

public class SettingsMigrationTests
{
    [Fact]
    public void Legacy_lists_become_the_current_schema_and_invalid_entries_are_dropped()
    {
        var document = JsonNode.Parse("""
            {
              "theme": "forge",
              "enabledModules": ["keep-awake", "NOT VALID", 3, "clipboard-history", "keep-awake"],
              "moduleSettings": {
                "keep-awake": { "keepDisplayOn": true, "note": "desk" },
                "snippets": { "sort": "newest" },
                "bad": "nope"
              }
            }
            """)!.AsObject();

        var result = new SettingsMigrator().Migrate(document);

        Assert.True(result.Upgraded);
        Assert.Equal(SettingsSchema.Current, result.Document["schemaVersion"]!.GetValue<int>());
        Assert.Null(result.Document["lastSelectedModuleId"]);
        Assert.Null(result.Document["startWithWindows"]);
        Assert.Equal("forge", result.Document["theme"]!.GetValue<string>());
        Assert.Null(result.Document["enabledModules"]);
        Assert.Null(result.Document["moduleSettings"]);

        var modules = result.Document["modules"]!.AsObject();
        Assert.True(modules["keep-awake"]!["enabled"]!.GetValue<bool>());
        Assert.True(modules["keep-awake"]!["settings"]!["keepDisplayOn"]!.GetValue<bool>());
        Assert.Equal("desk", modules["keep-awake"]!["settings"]!["note"]!.GetValue<string>());
        Assert.True(modules["clipboard-history"]!["enabled"]!.GetValue<bool>());
        Assert.False(modules["snippets"]!["enabled"]!.GetValue<bool>());
        Assert.Equal("newest", modules["snippets"]!["settings"]!["sort"]!.GetValue<string>());
        Assert.Null(modules["bad"]);
        Assert.Null(modules["NOT VALID"]);
    }

    [Fact]
    public void An_already_current_document_is_not_marked_upgraded()
    {
        var document = JsonNode.Parse("""
            {
              "schemaVersion": 3,
              "theme": "forge",
              "lastSelectedModuleId": "keep-awake",
              "startWithWindows": false,
              "modules": {
                "keep-awake": { "enabled": false, "settings": { "keepDisplayOn": true } }
              }
            }
            """)!.AsObject();

        var result = new SettingsMigrator().Migrate(document);

        Assert.False(result.Upgraded);
        Assert.Equal("forge", result.Document["theme"]!.GetValue<string>());
        Assert.Equal("keep-awake", result.Document["lastSelectedModuleId"]!.GetValue<string>());
        Assert.False(result.Document["startWithWindows"]!.GetValue<bool>());
        Assert.True(result.Document["modules"]!["keep-awake"]!["settings"]!["keepDisplayOn"]!.GetValue<bool>());
    }

    [Fact]
    public void Schema_v1_keeps_a_valid_selection_and_the_rest_of_the_document()
    {
        var document = JsonNode.Parse("""
            {
              "schemaVersion": 1,
              "theme": "forge",
              "lastSelectedModuleId": "clipboard-history",
              "modules": {
                "keep-awake": { "enabled": true, "settings": { "keepDisplayOn": true } }
              }
            }
            """)!.AsObject();

        var result = new SettingsMigrator().Migrate(document);

        Assert.True(result.Upgraded);
        Assert.Equal(3, result.Document["schemaVersion"]!.GetValue<int>());
        Assert.Equal("forge", result.Document["theme"]!.GetValue<string>());
        Assert.Equal("clipboard-history", result.Document["lastSelectedModuleId"]!.GetValue<string>());
        Assert.Null(result.Document["startWithWindows"]);
        Assert.True(result.Document["modules"]!["keep-awake"]!["enabled"]!.GetValue<bool>());
        Assert.True(result.Document["modules"]!["keep-awake"]!["settings"]!["keepDisplayOn"]!.GetValue<bool>());
    }

    [Fact]
    public void Schema_v2_keeps_start_with_windows_when_it_is_a_boolean()
    {
        var document = JsonNode.Parse("""
            {
              "schemaVersion": 2,
              "theme": "forge",
              "lastSelectedModuleId": "keep-awake",
              "startWithWindows": true,
              "modules": {
                "keep-awake": { "enabled": true, "settings": { "keepDisplayOn": false } }
              }
            }
            """)!.AsObject();

        var result = new SettingsMigrator().Migrate(document);

        Assert.True(result.Upgraded);
        Assert.Equal(3, result.Document["schemaVersion"]!.GetValue<int>());
        Assert.Equal("forge", result.Document["theme"]!.GetValue<string>());
        Assert.Equal("keep-awake", result.Document["lastSelectedModuleId"]!.GetValue<string>());
        Assert.True(result.Document["startWithWindows"]!.GetValue<bool>());
        Assert.True(result.Document["modules"]!["keep-awake"]!["enabled"]!.GetValue<bool>());
        Assert.False(result.Document["modules"]!["keep-awake"]!["settings"]!["keepDisplayOn"]!.GetValue<bool>());
    }

    [Theory]
    [InlineData("""{ "schemaVersion": 2, "startWithWindows": "yes", "modules": {} }""")]
    [InlineData("""{ "schemaVersion": 2, "startWithWindows": 1, "modules": {} }""")]
    [InlineData("""{ "schemaVersion": 2, "startWithWindows": null, "modules": {} }""")]
    [InlineData("""{ "schemaVersion": 2, "modules": {} }""")]
    public void Schema_v2_without_a_boolean_start_with_windows_stays_unset(string json)
    {
        var result = new SettingsMigrator().Migrate(JsonNode.Parse(json));

        Assert.True(result.Upgraded);
        Assert.Equal(3, result.Document["schemaVersion"]!.GetValue<int>());
        Assert.Null(result.Document["startWithWindows"]);
        Assert.NotNull(result.Document["modules"]);
    }

    [Theory]
    [InlineData("""{ "schemaVersion": 1, "lastSelectedModuleId": 4, "modules": {} }""")]
    [InlineData("""{ "schemaVersion": 1, "lastSelectedModuleId": "Not Valid", "modules": {} }""")]
    [InlineData("""{ "schemaVersion": 1, "lastSelectedModuleId": null, "modules": {} }""")]
    [InlineData("""{ "schemaVersion": 1, "modules": {} }""")]
    public void Schema_v1_without_a_usable_module_id_still_migrates(string json)
    {
        var result = new SettingsMigrator().Migrate(JsonNode.Parse(json));

        Assert.True(result.Upgraded);
        Assert.Equal(SettingsSchema.Current, result.Document["schemaVersion"]!.GetValue<int>());
        Assert.Null(result.Document["lastSelectedModuleId"]);
        Assert.Null(result.Document["startWithWindows"]);
        Assert.NotNull(result.Document["modules"]);
    }

    [Fact]
    public void Migrations_run_as_a_chain_until_the_requested_version()
    {
        var migrator = new SettingsMigrator(2, new ISettingsMigration[]
        {
            new LegacyEnabledModulesMigration(),
            new StampMigration()
        });

        var result = migrator.Migrate(JsonNode.Parse("""{ "enabledModules": ["keep-awake"] }"""));

        Assert.True(result.Upgraded);
        Assert.Equal(2, result.Document["schemaVersion"]!.GetValue<int>());
        Assert.True(result.Document["stamped"]!.GetValue<bool>());
        Assert.True(result.Document["modules"]!["keep-awake"]!["enabled"]!.GetValue<bool>());
    }

    [Fact]
    public void Construction_rejects_a_gap_or_a_migration_that_skips_a_version()
    {
        Assert.Throws<InvalidOperationException>(() =>
            new SettingsMigrator(2, new ISettingsMigration[] { new LegacyEnabledModulesMigration() }));
        Assert.Throws<ArgumentException>(() =>
            new SettingsMigrator(2, new ISettingsMigration[] { new JumpMigration() }));
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("\"settings\"")]
    [InlineData("""{ "schemaVersion": "1" }""")]
    [InlineData("""{ "schemaVersion": -1 }""")]
    public void Documents_that_are_not_a_versioned_object_are_rejected(string json)
    {
        var error = Assert.Throws<SettingsLoadException>(() => new SettingsMigrator().Migrate(JsonNode.Parse(json)));
        Assert.IsNotType<SettingsVersionException>(error);
    }

    private sealed class StampMigration : ISettingsMigration
    {
        public int FromVersion => 1;

        public int ToVersion => 2;

        public JsonObject Apply(JsonObject document)
        {
            var clone = (JsonObject)document.DeepClone();
            clone["schemaVersion"] = 2;
            clone["stamped"] = true;
            return clone;
        }
    }

    private sealed class JumpMigration : ISettingsMigration
    {
        public int FromVersion => 0;

        public int ToVersion => 2;

        public JsonObject Apply(JsonObject document) => document;
    }
}
