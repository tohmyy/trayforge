using System.Text.Json;
using System.Text.Json.Nodes;

namespace Trayforge.Core.Settings;

/// <summary>
/// Migrates a version 2 document into schema 3.
/// Schema 3 stores <c>startWithWindows</c>. A missing or non-boolean value is
/// left unset so the setting stays off. Every other property is kept.
/// </summary>
public sealed class StartWithWindowsMigration : ISettingsMigration
{
    public const string PropertyName = "startWithWindows";

    public int FromVersion => 2;

    public int ToVersion => 3;

    public JsonObject Apply(JsonObject document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var result = (JsonObject)document.DeepClone();
        result["schemaVersion"] = ToVersion;
        Coerce(result);
        return result;
    }

    /// <summary>
    /// Keeps <c>startWithWindows</c> only when it is a JSON boolean.
    /// Anything else is removed so an older or hand-edited file still loads, off.
    /// </summary>
    internal static void Coerce(JsonObject document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.TryGetPropertyValue(PropertyName, out var node) || node is null || !IsBoolean(node))
        {
            document.Remove(PropertyName);
        }
    }

    private static bool IsBoolean(JsonNode node)
        => node is JsonValue value
            && value.TryGetValue<JsonElement>(out var element)
            && element.ValueKind is JsonValueKind.True or JsonValueKind.False;
}
