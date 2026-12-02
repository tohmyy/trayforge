using System.Text.RegularExpressions;

namespace Trayforge.Core.Modules;

/// <summary>
/// Module ids are lowercase kebab-case so they are safe as JSON keys and as folder names.
/// </summary>
public static partial class ModuleIds
{
    [GeneratedRegex("^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();

    public static bool IsValid(string? moduleId) => moduleId is not null && Pattern().IsMatch(moduleId);

    public static void ThrowIfInvalid(string moduleId)
    {
        if (!IsValid(moduleId))
        {
            throw new ArgumentException(
                $"Module id '{moduleId}' must be kebab-case: lowercase letters, digits, and single hyphens.",
                nameof(moduleId));
        }
    }
}
