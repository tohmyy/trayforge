using System.Text.Json;
using System.Text.Json.Serialization;

namespace Trayforge.Core.Settings;

public sealed class AppSettings
{
    public int SchemaVersion { get; set; } = SettingsSchema.Current;

    public string? LastSelectedModuleId { get; set; }

    /// <summary>
    /// When true, Trayforge registers a per-user Run value so it starts at sign-in.
    /// Off until the user turns it on.
    /// </summary>
    public bool StartWithWindows { get; set; }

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
