using System.Text.Json.Nodes;

namespace Trayforge.Core.Settings;

public interface ISettingsMigration
{
    int FromVersion { get; }

    int ToVersion { get; }

    JsonObject Apply(JsonObject document);
}
