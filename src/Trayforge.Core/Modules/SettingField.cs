using System.Text.RegularExpressions;

namespace Trayforge.Core.Modules;

public enum SettingKind
{
    Boolean = 0,
    Text = 1
}

/// <summary>
/// One labeled option in a module's settings section. The key is the JSON property
/// stored under that module's <c>settings</c> object.
/// </summary>
public sealed class SettingField
{
    public SettingField(
        string key,
        string label,
        string? description,
        SettingKind kind,
        bool boolDefault = false,
        string? stringDefault = null)
    {
        SettingKeys.ThrowIfInvalid(key);
        if (string.IsNullOrWhiteSpace(label))
        {
            throw new ArgumentException("A setting needs a label.", nameof(label));
        }

        Key = key;
        Label = label.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        Kind = kind;
        BoolDefault = boolDefault;
        StringDefault = stringDefault;
    }

    public string Key { get; }

    public string Label { get; }

    public string? Description { get; }

    public SettingKind Kind { get; }

    public bool BoolDefault { get; }

    public string? StringDefault { get; }
}

/// <summary>
/// The block of options a module contributes to the settings window.
/// An empty field list means the module can be turned on and off and has no further options.
/// </summary>
public sealed class ModuleSettingsSection
{
    public static ModuleSettingsSection Empty { get; } = new("Options", Array.Empty<SettingField>());

    public ModuleSettingsSection(string title, IReadOnlyList<SettingField> fields)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException("A settings section needs a title.", nameof(title));
        }

        ArgumentNullException.ThrowIfNull(fields);
        Title = title.Trim();
        Fields = fields;

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var field in fields)
        {
            ArgumentNullException.ThrowIfNull(field);
            if (!seen.Add(field.Key))
            {
                throw new ArgumentException($"Setting key '{field.Key}' is declared more than once.", nameof(fields));
            }
        }
    }

    public string Title { get; }

    public IReadOnlyList<SettingField> Fields { get; }
}

public static partial class SettingKeys
{
    [GeneratedRegex("^[A-Za-z][A-Za-z0-9]*$", RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();

    public static bool IsValid(string? key) => key is not null && Pattern().IsMatch(key);

    public static void ThrowIfInvalid(string key)
    {
        if (!IsValid(key))
        {
            throw new ArgumentException(
                $"Setting key '{key}' must start with a letter and contain only letters and digits.",
                nameof(key));
        }
    }
}
