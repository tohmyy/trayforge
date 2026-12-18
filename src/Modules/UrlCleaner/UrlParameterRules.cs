namespace Trayforge.Modules.UrlCleaner;

/// <summary>
/// Extra query names to remove and names to always leave on a link.
/// A kept name wins over the built-in tracking list and over the extra strip list.
/// Matching is case-insensitive and exact, so <c>utm</c> does not remove <c>utm_source</c>.
/// </summary>
public sealed class UrlParameterRules
{
    private static readonly HashSet<string> BuiltIn = new(UrlCleaner.TrackingParameters, StringComparer.OrdinalIgnoreCase);
    private static readonly char[] Separators = { ',', ';', ' ', '\t', '\r', '\n' };

    private readonly HashSet<string> _strip;
    private readonly HashSet<string> _keep;

    private UrlParameterRules(string? stripText, string? keepText)
    {
        ExtraStrip = ParseNames(stripText);
        Keep = ParseNames(keepText);
        _strip = new HashSet<string>(ExtraStrip, StringComparer.OrdinalIgnoreCase);
        _keep = new HashSet<string>(Keep, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Built-in tracking parameters only. Nothing extra is stripped and nothing is kept.</summary>
    public static UrlParameterRules BuiltInOnly { get; } = new(null, null);

    /// <summary>Extra names to strip, in the order they were written, without duplicates.</summary>
    public IReadOnlyList<string> ExtraStrip { get; }

    /// <summary>Names to always keep, in the order they were written, without duplicates.</summary>
    public IReadOnlyList<string> Keep { get; }

    /// <summary>
    /// Reads the two settings strings. Null, blank, and names that are not a single parameter
    /// are ignored. Separators are commas, semicolons, spaces, and new lines.
    /// The first spelling of a repeated name is the one that is kept.
    /// </summary>
    public static UrlParameterRules Parse(string? stripText, string? keepText) => new(stripText, keepText);

    /// <summary>
    /// True when this query name should be removed.
    /// A name in <see cref="Keep"/> stays, even if it is a built-in tracking parameter
    /// or it is also listed in <see cref="ExtraStrip"/>.
    /// </summary>
    public bool ShouldRemove(string name)
    {
        if (name.Length == 0 || _keep.Contains(name))
        {
            return false;
        }

        return BuiltIn.Contains(name) || _strip.Contains(name);
    }

    private static string[] ParseNames(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return Array.Empty<string>();
        }

        var parts = text.Split(Separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var names = new List<string>(parts.Length);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var part in parts)
        {
            if (!IsParameterName(part) || !seen.Add(part))
            {
                continue;
            }

            names.Add(part);
        }

        return names.ToArray();
    }

    private static bool IsParameterName(string name)
    {
        if (name.Length is 0 or > 256)
        {
            return false;
        }

        foreach (var character in name)
        {
            if (char.IsWhiteSpace(character) || char.IsControl(character))
            {
                return false;
            }

            switch (character)
            {
                case '=':
                case '&':
                case '?':
                case '#':
                case '/':
                case '\\':
                case '<':
                case '>':
                case '"':
                case '\'':
                case '%':
                    return false;
            }
        }

        return true;
    }
}
