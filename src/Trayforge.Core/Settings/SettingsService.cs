using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Trayforge.Core.Modules;

namespace Trayforge.Core.Settings;

public sealed class SettingsService : ISettingsService
{
    private readonly object _gate = new();
    private readonly ISettingsStore _store;
    private readonly SettingsMigrator _migrator;
    private AppSettings? _current;

    public SettingsService(ISettingsStore store, SettingsMigrator? migrator = null)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
        _migrator = migrator ?? new SettingsMigrator();
    }

    public string Location => _store.Location;

    public int SchemaVersion
    {
        get
        {
            lock (_gate)
            {
                return Current.SchemaVersion;
            }
        }
    }

    public string? LastSelectedModuleId
    {
        get
        {
            lock (_gate)
            {
                return Current.LastSelectedModuleId;
            }
        }
    }

    public void SetLastSelectedModuleId(string moduleId)
    {
        ModuleIds.ThrowIfInvalid(moduleId);
        lock (_gate)
        {
            Current.LastSelectedModuleId = moduleId;
        }
    }

    public bool StartWithWindows
    {
        get
        {
            lock (_gate)
            {
                return Current.StartWithWindows;
            }
        }
    }

    public void SetStartWithWindows(bool enabled)
    {
        lock (_gate)
        {
            Current.StartWithWindows = enabled;
        }
    }

    public void Load()
    {
        var raw = _store.Read();
        if (raw is null)
        {
            lock (_gate)
            {
                _current = NewDefaults();
            }

            return;
        }

        var parsed = Parse(raw);
        lock (_gate)
        {
            _current = parsed.Settings;
        }

        if (parsed.Upgraded)
        {
            Save();
        }
    }

    public void Save()
    {
        string json;
        lock (_gate)
        {
            json = SerializeCurrent();
        }

        try
        {
            _store.Write(json);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new SettingsStoreException($"Couldn't save settings to {_store.Location}.", ex);
        }
    }

    public string ExportDocument()
    {
        lock (_gate)
        {
            return SerializeCurrent();
        }
    }

    public void ValidateImport(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        _ = Parse(json);
    }

    public void ImportDocument(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        var parsed = Parse(json);
        lock (_gate)
        {
            _current = parsed.Settings;
        }
    }

    public bool IsModuleEnabled(string moduleId)
    {
        ModuleIds.ThrowIfInvalid(moduleId);
        lock (_gate)
        {
            return Current.Modules.TryGetValue(moduleId, out var entry) && entry.Enabled;
        }
    }

    public IReadOnlyCollection<string> GetEnabledModuleIds()
    {
        lock (_gate)
        {
            return Current.Modules
                .Where(pair => pair.Value.Enabled)
                .Select(pair => pair.Key)
                .ToArray();
        }
    }

    public void SetModuleEnabled(string moduleId, bool enabled)
    {
        ModuleIds.ThrowIfInvalid(moduleId);
        lock (_gate)
        {
            GetOrCreate(moduleId).Enabled = enabled;
        }
    }

    public bool GetBoolean(string moduleId, string key, bool defaultValue)
    {
        ModuleIds.ThrowIfInvalid(moduleId);
        SettingKeys.ThrowIfInvalid(key);
        lock (_gate)
        {
            if (!TryGetProperty(moduleId, key, out var value))
            {
                return defaultValue;
            }

            return value.ValueKind switch
            {
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                _ => defaultValue
            };
        }
    }

    public void SetBoolean(string moduleId, string key, bool value)
        => SetProperty(moduleId, key, value ? "true" : "false");

    public int GetInteger(string moduleId, string key, int defaultValue)
    {
        ModuleIds.ThrowIfInvalid(moduleId);
        SettingKeys.ThrowIfInvalid(key);
        lock (_gate)
        {
            if (!TryGetProperty(moduleId, key, out var value)
                || value.ValueKind != JsonValueKind.Number
                || !value.TryGetInt32(out var number))
            {
                return defaultValue;
            }

            return number;
        }
    }

    public void SetInteger(string moduleId, string key, int value)
        => SetProperty(moduleId, key, value.ToString(CultureInfo.InvariantCulture));

    public string? GetString(string moduleId, string key)
    {
        ModuleIds.ThrowIfInvalid(moduleId);
        SettingKeys.ThrowIfInvalid(key);
        lock (_gate)
        {
            if (!TryGetProperty(moduleId, key, out var value) || value.ValueKind != JsonValueKind.String)
            {
                return null;
            }

            return value.GetString();
        }
    }

    public void SetString(string moduleId, string key, string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        SetProperty(moduleId, key, JsonValue.Create(value)?.ToJsonString()
            ?? throw new InvalidOperationException("Couldn't encode the setting value."));
    }

    private void SetProperty(string moduleId, string key, string jsonLiteral)
    {
        ModuleIds.ThrowIfInvalid(moduleId);
        SettingKeys.ThrowIfInvalid(key);
        lock (_gate)
        {
            var entry = GetOrCreate(moduleId);
            var settings = ReadSettingsObject(entry);
            settings[key] = JsonNode.Parse(jsonLiteral);
            entry.Settings = SettingsJson.FromJson(settings.ToJsonString());
        }
    }

    private bool TryGetProperty(string moduleId, string key, out JsonElement value)
    {
        value = default;
        if (!Current.Modules.TryGetValue(moduleId, out var entry) || entry.Settings.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        return entry.Settings.TryGetProperty(key, out value);
    }

    private static JsonObject ReadSettingsObject(ModuleSettingsEntry entry)
    {
        if (entry.Settings.ValueKind == JsonValueKind.Object)
        {
            var parsed = JsonNode.Parse(entry.Settings.GetRawText());
            if (parsed is JsonObject settings)
            {
                return settings;
            }
        }

        return new JsonObject();
    }

    private ModuleSettingsEntry GetOrCreate(string moduleId)
    {
        if (!Current.Modules.TryGetValue(moduleId, out var entry))
        {
            entry = new ModuleSettingsEntry { Settings = SettingsJson.EmptyObject() };
            Current.Modules[moduleId] = entry;
        }

        return entry;
    }

    private Parsed Parse(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            throw new SettingsLoadException("Settings file is empty.");
        }

        JsonNode? node;
        try
        {
            node = JsonNode.Parse(raw);
        }
        catch (JsonException ex)
        {
            throw new SettingsLoadException("Settings file is not valid JSON.", ex);
        }

        var migrated = _migrator.Migrate(node);
        LastSelectedModuleMigration.Coerce(migrated.Document);
        StartWithWindowsMigration.Coerce(migrated.Document);
        AppSettings? settings;
        try
        {
            settings = migrated.Document.Deserialize<AppSettings>(SettingsJson.Options);
        }
        catch (JsonException ex)
        {
            throw new SettingsLoadException("Settings file could not be read into the current schema.", ex);
        }

        if (settings is null)
        {
            throw new SettingsLoadException("Settings file could not be read into the current schema.");
        }

        return new Parsed(Normalize(settings), migrated.Upgraded);
    }

    private static AppSettings Normalize(AppSettings settings)
    {
        var modules = new Dictionary<string, ModuleSettingsEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in settings.Modules ?? new Dictionary<string, ModuleSettingsEntry>())
        {
            if (string.IsNullOrWhiteSpace(pair.Key) || pair.Value is null)
            {
                continue;
            }

            if (pair.Value.Settings.ValueKind != JsonValueKind.Object)
            {
                pair.Value.Settings = SettingsJson.EmptyObject();
            }

            modules[pair.Key] = pair.Value;
        }

        settings.Modules = modules;
        settings.SchemaVersion = SettingsSchema.Current;
        if (!ModuleIds.IsValid(settings.LastSelectedModuleId))
        {
            settings.LastSelectedModuleId = null;
        }

        return settings;
    }

    private static AppSettings NewDefaults() => new()
    {
        SchemaVersion = SettingsSchema.Current,
        Modules = new Dictionary<string, ModuleSettingsEntry>(StringComparer.OrdinalIgnoreCase)
    };

    private string SerializeCurrent()
    {
        Current.SchemaVersion = SettingsSchema.Current;
        return JsonSerializer.Serialize(Current, SettingsJson.Options) + Environment.NewLine;
    }

    private AppSettings Current => _current ?? throw new InvalidOperationException("Settings have not been loaded.");

    private readonly record struct Parsed(AppSettings Settings, bool Upgraded);
}
