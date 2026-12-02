using System.Text.Json.Nodes;
using Trayforge.Core.Modules;

namespace Trayforge.Core.Settings;

/// <summary>
/// Migrates a version 0 document into schema 1.
/// Version 0 stored <c>enabledModules</c> as an array of ids and <c>moduleSettings</c>
/// as an object keyed by id. Schema 1 stores both under <c>modules</c>.
/// </summary>
public sealed class LegacyEnabledModulesMigration : ISettingsMigration
{
    public int FromVersion => 0;

    public int ToVersion => 1;

    public JsonObject Apply(JsonObject document)
    {
        ArgumentNullException.ThrowIfNull(document);

        var modules = new JsonObject();
        if (document["modules"] is JsonObject existing)
        {
            foreach (var pair in existing)
            {
                if (pair.Value is not null)
                {
                    modules[pair.Key] = pair.Value.DeepClone();
                }
            }
        }

        MergeLegacySettings(modules, document["moduleSettings"] as JsonObject);
        foreach (var id in ReadEnabledIds(document["enabledModules"] as JsonArray))
        {
            var entry = GetOrCreateEntry(modules, id);
            entry["enabled"] = true;
            entry["settings"] ??= new JsonObject();
        }

        NormalizeEntries(modules);

        var result = new JsonObject
        {
            ["schemaVersion"] = 1,
            ["modules"] = modules
        };

        foreach (var pair in document)
        {
            if (pair.Key is "schemaVersion" or "modules" or "enabledModules" or "moduleSettings")
            {
                continue;
            }

            if (pair.Value is not null)
            {
                result[pair.Key] = pair.Value.DeepClone();
            }
        }

        return result;
    }

    private static List<string> ReadEnabledIds(JsonArray? array)
    {
        var ids = new List<string>();
        if (array is null)
        {
            return ids;
        }

        foreach (var item in array)
        {
            if (item is JsonValue value
                && value.TryGetValue<string>(out var id)
                && ModuleIds.IsValid(id)
                && !ids.Contains(id, StringComparer.Ordinal))
            {
                ids.Add(id);
            }
        }

        return ids;
    }

    private static void MergeLegacySettings(JsonObject modules, JsonObject? moduleSettings)
    {
        if (moduleSettings is null)
        {
            return;
        }

        foreach (var pair in moduleSettings)
        {
            if (!ModuleIds.IsValid(pair.Key) || pair.Value is not JsonObject settings)
            {
                continue;
            }

            var entry = GetOrCreateEntry(modules, pair.Key);
            entry["settings"] = settings.DeepClone();
            entry["enabled"] ??= false;
        }
    }

    private static void NormalizeEntries(JsonObject modules)
    {
        foreach (var key in modules.Select(pair => pair.Key).ToArray())
        {
            if (!ModuleIds.IsValid(key) || modules[key] is not JsonObject entry)
            {
                modules.Remove(key);
                continue;
            }

            if (entry["enabled"] is JsonValue enabledValue && enabledValue.TryGetValue<bool>(out var enabled))
            {
                entry["enabled"] = enabled;
            }
            else
            {
                entry["enabled"] = false;
            }

            if (entry["settings"] is not JsonObject)
            {
                entry["settings"] = new JsonObject();
            }
        }
    }

    private static JsonObject GetOrCreateEntry(JsonObject modules, string id)
    {
        if (modules[id] is JsonObject entry)
        {
            return entry;
        }

        entry = new JsonObject();
        modules[id] = entry;
        return entry;
    }
}
