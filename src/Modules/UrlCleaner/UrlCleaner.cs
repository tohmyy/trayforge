namespace Trayforge.Modules.UrlCleaner;

/// <summary>
/// Removes tracking parameters from a copied http or https URL.
/// The built-in set is removed unless <see cref="UrlParameterRules"/> keeps that name.
/// Extra names are removed the same way. A kept name wins over both lists.
/// The fragment, from the first <c>#</c> to the end, is kept as it was and is not searched.
/// Anything that is not a single http or https URL is left alone.
/// </summary>
public static class UrlCleaner
{
    /// <summary>
    /// Query parameter names removed from a copied link.
    /// Matching is case-insensitive and exact, so <c>utm_source</c> does not remove <c>utm_source_id</c>.
    /// </summary>
    public static IReadOnlyList<string> TrackingParameters { get; } = new[]
    {
        "utm_source",
        "utm_medium",
        "utm_campaign",
        "utm_term",
        "utm_content",
        "gclid",
        "fbclid"
    };

    /// <summary>
    /// The URL with tracking parameters removed, or null when <paramref name="text"/>
    /// should be left on the clipboard. Null covers a non-URL, a URL that is not http or https,
    /// and an http or https URL that loses nothing under <paramref name="rules"/>.
    /// A null rules value uses the built-in list only.
    /// Surrounding whitespace is ignored. The fragment is preserved exactly.
    /// </summary>
    public static string? Clean(string? text, UrlParameterRules? rules = null)
        => Rewrite(text, rules)?.After;

    /// <summary>
    /// The copied URL and the URL that should replace it, or null when the clipboard
    /// should be left alone. See <see cref="Clean"/> for what is left alone.
    /// </summary>
    public static UrlCleanerPreview? Rewrite(string? text, UrlParameterRules? rules = null)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var trimmed = text.Trim();
        if (!IsHttpUrl(trimmed))
        {
            return null;
        }

        var effective = rules ?? UrlParameterRules.BuiltInOnly;
        var cleaned = RemoveParameters(trimmed, effective);
        if (string.Equals(cleaned, trimmed, StringComparison.Ordinal))
        {
            return null;
        }

        return new UrlCleanerPreview(trimmed, cleaned);
    }

    private static bool IsHttpUrl(string text)
    {
        if (!text.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            && !text.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (ContainsWhitespace(text))
        {
            return false;
        }

        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri))
        {
            return false;
        }

        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return uri.Host.Length > 0;
    }

    private static bool ContainsWhitespace(string text)
    {
        foreach (var character in text)
        {
            if (char.IsWhiteSpace(character))
            {
                return true;
            }
        }

        return false;
    }

    private static string RemoveParameters(string url, UrlParameterRules rules)
    {
        var fragmentStart = url.IndexOf('#', StringComparison.Ordinal);
        var beforeFragment = fragmentStart >= 0 ? url[..fragmentStart] : url;
        var fragment = fragmentStart >= 0 ? url[fragmentStart..] : string.Empty;

        var queryStart = beforeFragment.IndexOf('?', StringComparison.Ordinal);
        if (queryStart < 0)
        {
            return url;
        }

        var prefix = beforeFragment[..queryStart];
        var query = beforeFragment[(queryStart + 1)..];
        var kept = new List<string>();
        var removed = false;
        foreach (var part in query.Split('&'))
        {
            if (ShouldRemove(part, rules))
            {
                removed = true;
                continue;
            }

            if (part.Length == 0)
            {
                continue;
            }

            kept.Add(part);
        }

        if (!removed)
        {
            return url;
        }

        if (kept.Count == 0)
        {
            return prefix + fragment;
        }

        return string.Concat(prefix, "?", string.Join('&', kept), fragment);
    }

    private static bool ShouldRemove(string part, UrlParameterRules rules)
    {
        if (part.Length == 0)
        {
            return false;
        }

        var equals = part.IndexOf('=', StringComparison.Ordinal);
        var name = equals >= 0 ? part[..equals] : part;
        return name.Length > 0 && rules.ShouldRemove(name);
    }
}
