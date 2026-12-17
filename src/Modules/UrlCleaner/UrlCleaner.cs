namespace Trayforge.Modules.UrlCleaner;

/// <summary>
/// Removes a fixed set of tracking parameters from a copied http or https URL.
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

    private static readonly HashSet<string> TrackingParameterSet = new(TrackingParameters, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The URL with built-in tracking parameters removed, or null when <paramref name="text"/>
    /// should be left on the clipboard. Null covers a non-URL, a URL that is not http or https,
    /// and an http or https URL that has none of those parameters.
    /// Surrounding whitespace is ignored. The fragment is preserved exactly.
    /// </summary>
    public static string? Clean(string? text)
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

        var cleaned = RemoveTrackingParameters(trimmed);
        if (string.Equals(cleaned, trimmed, StringComparison.Ordinal))
        {
            return null;
        }

        return cleaned;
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

    private static string RemoveTrackingParameters(string url)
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
            if (IsTrackingParameter(part))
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

    private static bool IsTrackingParameter(string part)
    {
        if (part.Length == 0)
        {
            return false;
        }

        var equals = part.IndexOf('=', StringComparison.Ordinal);
        var name = equals >= 0 ? part[..equals] : part;
        return name.Length > 0 && TrackingParameterSet.Contains(name);
    }
}
