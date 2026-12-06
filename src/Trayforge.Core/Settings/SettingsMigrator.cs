using System.Text.Json;
using System.Text.Json.Nodes;

namespace Trayforge.Core.Settings;

public readonly record struct MigrationResult(JsonObject Document, bool Upgraded);

/// <summary>
/// Walks a settings document from its declared schema version up to
/// <see cref="SettingsSchema.Current"/>, one version at a time.
/// A document with no <c>schemaVersion</c> is treated as version 0.
/// </summary>
public sealed class SettingsMigrator
{
    private readonly int _currentVersion;
    private readonly Dictionary<int, ISettingsMigration> _byFrom;

    public SettingsMigrator()
        : this(SettingsSchema.Current, new ISettingsMigration[]
        {
            new LegacyEnabledModulesMigration(),
            new LastSelectedModuleMigration(),
            new StartWithWindowsMigration()
        })
    {
    }

    public SettingsMigrator(int currentVersion, IEnumerable<ISettingsMigration> migrations)
    {
        if (currentVersion < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(currentVersion), "The current schema version must be at least 1.");
        }

        ArgumentNullException.ThrowIfNull(migrations);
        _currentVersion = currentVersion;
        _byFrom = new Dictionary<int, ISettingsMigration>();
        foreach (var migration in migrations)
        {
            ArgumentNullException.ThrowIfNull(migration);
            if (migration.ToVersion != migration.FromVersion + 1)
            {
                throw new ArgumentException(
                    $"The migration from version {migration.FromVersion} must advance to version {migration.FromVersion + 1}.",
                    nameof(migrations));
            }

            if (!_byFrom.TryAdd(migration.FromVersion, migration))
            {
                throw new ArgumentException(
                    $"More than one migration starts at version {migration.FromVersion}.",
                    nameof(migrations));
            }
        }

        for (var version = 0; version < currentVersion; version++)
        {
            if (!_byFrom.ContainsKey(version))
            {
                throw new InvalidOperationException($"Missing a settings migration from version {version}.");
            }
        }
    }

    public MigrationResult Migrate(JsonNode? document)
    {
        if (document is null)
        {
            throw new SettingsLoadException("Settings document is empty.");
        }

        if (document is not JsonObject root)
        {
            throw new SettingsLoadException("Settings document must be a JSON object.");
        }

        var version = ReadVersion(root);
        if (version > _currentVersion)
        {
            throw new SettingsVersionException(
                $"Settings file uses schema version {version}, and this build of Trayforge reads version {_currentVersion}. Update Trayforge, or replace the file with one from this version.",
                version,
                _currentVersion);
        }

        var current = root;
        var upgraded = version < _currentVersion;
        while (version < _currentVersion)
        {
            if (!_byFrom.TryGetValue(version, out var step))
            {
                throw new SettingsLoadException($"No migration is available from settings schema version {version}.");
            }

            current = step.Apply(current) ?? throw new SettingsLoadException(
                $"The migration from version {step.FromVersion} returned an empty document.");
            var advanced = ReadVersion(current);
            if (advanced != step.ToVersion)
            {
                throw new SettingsLoadException(
                    $"The migration from version {step.FromVersion} did not advance the schema to version {step.ToVersion}.");
            }

            version = advanced;
        }

        return new MigrationResult(current, upgraded);
    }

    private static int ReadVersion(JsonObject document)
    {
        if (!document.TryGetPropertyValue("schemaVersion", out var node) || node is null)
        {
            return 0;
        }

        if (TryReadInt(node, out var version) && version >= 0)
        {
            return version;
        }

        throw new SettingsLoadException("schemaVersion must be a non-negative integer.");
    }

    private static bool TryReadInt(JsonNode node, out int version)
    {
        version = 0;
        if (node is not JsonValue value)
        {
            return false;
        }

        if (value.TryGetValue<int>(out version))
        {
            return true;
        }

        if (value.TryGetValue<JsonElement>(out var element)
            && element.ValueKind == JsonValueKind.Number
            && element.TryGetInt32(out version))
        {
            return true;
        }

        return false;
    }
}
