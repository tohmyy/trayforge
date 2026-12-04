using System.Text.Json.Nodes;
using Trayforge.Core.Modules;

namespace Trayforge.Core.Settings;

/// <summary>
/// Migrates a version 1 document into schema 2.
/// Schema 2 stores <c>lastSelectedModuleId</c>, the module the settings window
/// had selected. A missing or unusable value is left unset so the window can
/// fall back to the first module. Every other property is kept.
/// </summary>
public sealed class LastSelectedModuleMigration : ISettingsMigration
{
    public const string PropertyName = "lastSelectedModuleId";

    public int FromVersion => 1;

    public int ToVersion => 2;

    public JsonObject Apply(JsonObject document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var result = (JsonObject)document.DeepClone();
        result["schemaVersion"] = ToVersion;
        Coerce(result);
        return result;
    }

    /// <summary>
    /// Keeps <c>lastSelectedModuleId</c> only when it is a module id.
    /// Anything else is removed so an older or hand-edited file still loads.
    /// </summary>
    internal static void Coerce(JsonObject document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.TryGetPropertyValue(PropertyName, out var node) || node is null)
        {
            document.Remove(PropertyName);
            return;
        }

        if (node is JsonValue value
            && value.TryGetValue<string>(out var id)
            && ModuleIds.IsValid(id))
        {
            return;
        }

        document.Remove(PropertyName);
    }
}
