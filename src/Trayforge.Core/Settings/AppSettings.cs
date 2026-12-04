using System.Text.Json;
using System.Text.Json.Serialization;

namespace Trayforge.Core.Settings;

public sealed class AppSettings
{
    public int SchemaVersion { get; set; } = SettingsSchema.Current;

    public string? LastSelectedModuleId { get; set; }

    public Dictionary<string, ModuleSettingsEntry> Modules { get; set; } =
        new(StringComparer.OrdinalIgnoreCase);

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

public sealed class ModuleSettingsEntry
{
    public bool Enabled { get; set; }

    public JsonElement Settings { get; set; } = SettingsJson.EmptyObject();

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}
