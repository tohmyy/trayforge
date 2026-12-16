using System.Text;

namespace Trayforge.Modules.TextSnippets;

/// <summary>
/// Watches a sequence of typed characters and replaces a token such as <c>;addr</c>
/// with the matching snippet. A blank prefix turns expansion off.
/// The callbacks are read on each character and must not call back into this expander.
/// </summary>
public sealed class SnippetExpander
{
    public const int MaxPrefixLength = 16;

    private readonly object _gate = new();
    private readonly Func<IReadOnlyList<TextSnippet>> _snippets;
    private readonly Func<string?> _prefix;
    private readonly StringBuilder _buffer = new();

    public SnippetExpander(Func<IReadOnlyList<TextSnippet>> snippets, Func<string?> prefix)
    {
        ArgumentNullException.ThrowIfNull(snippets);
        ArgumentNullException.ThrowIfNull(prefix);
        _snippets = snippets;
        _prefix = prefix;
    }

    /// <summary>
    /// Accepts the next typed character.
    /// Returns a replacement when the character completes a known token, otherwise null.
    /// </summary>
    public SnippetReplacement? Accept(char character)
    {
        lock (_gate)
        {
            var prefix = NormalizePrefix(_prefix());
            if (prefix is null)
            {
                _buffer.Clear();
                return null;
            }

            var snippets = _snippets();
            ArgumentNullException.ThrowIfNull(snippets);
            _buffer.Append(character);
            return Resolve(prefix, snippets);
        }
    }

    /// <summary>Drops the last typed character from the token being matched.</summary>
    public void Backspace()
    {
        lock (_gate)
        {
            if (_buffer.Length > 0)
            {
                _buffer.Length--;
            }
        }
    }

    /// <summary>Forgets the token in progress. A non-character key calls this.</summary>
    public void Reset()
    {
        lock (_gate)
        {
            _buffer.Clear();
        }
    }

    /// <summary>
    /// The prefix used for matching, or null when expansion is off.
    /// Blank, whitespace, an internal space, and a prefix longer than <see cref="MaxPrefixLength"/> are off.
    /// </summary>
    public static string? NormalizePrefix(string? prefix)
    {
        if (string.IsNullOrWhiteSpace(prefix))
        {
            return null;
        }

        var trimmed = prefix.Trim();
        if (trimmed.Length == 0 || trimmed.Length > MaxPrefixLength)
        {
            return null;
        }

        foreach (var character in trimmed)
        {
            if (char.IsWhiteSpace(character))
            {
                return null;
            }
        }

        return trimmed;
    }

    private SnippetReplacement? Resolve(string prefix, IReadOnlyList<TextSnippet> snippets)
    {
        // Keep the recent keystrokes, including a typo, so Backspace can repair the token.
        TrimBuffer(prefix, snippets);
        var text = _buffer.ToString();
        var exact = LongestExactMatch(text, prefix, snippets);
        if (exact is not null)
        {
            _buffer.Clear();
            return new SnippetReplacement(prefix + exact.Name, exact.Text);
        }

        if (text.Length == 0)
        {
            return null;
        }

        var following = text[^1];
        var boundary = LongestBoundaryMatch(text[..^1], following, prefix, snippets);
        if (boundary is null)
        {
            return null;
        }

        RememberFollowing(following, prefix);
        return new SnippetReplacement(prefix + boundary.Name, boundary.Text) { Following = following };
    }

    private void TrimBuffer(string prefix, IReadOnlyList<TextSnippet> snippets)
    {
        var limit = prefix.Length + 8;
        foreach (var snippet in snippets)
        {
            var span = prefix.Length + snippet.Name.Length + 8;
            if (span > limit)
            {
                limit = span;
            }
        }

        if (_buffer.Length > limit)
        {
            _buffer.Remove(0, _buffer.Length - limit);
        }
    }

    private void RememberFollowing(char following, string prefix)
    {
        _buffer.Clear();
        if (prefix.Length > 0 && prefix[0] == following)
        {
            _buffer.Append(following);
        }
    }

    private static TextSnippet? LongestExactMatch(
        string text,
        string prefix,
        IReadOnlyList<TextSnippet> snippets)
    {
        TextSnippet? best = null;
        foreach (var snippet in snippets)
        {
            if (snippet.Name.Length == 0)
            {
                continue;
            }

            if (!text.EndsWith(prefix + snippet.Name, StringComparison.Ordinal))
            {
                continue;
            }

            if (HasLongerName(snippets, snippet.Name))
            {
                continue;
            }

            if (best is null || snippet.Name.Length > best.Name.Length)
            {
                best = snippet;
            }
        }

        return best;
    }

    private static TextSnippet? LongestBoundaryMatch(
        string head,
        char following,
        string prefix,
        IReadOnlyList<TextSnippet> snippets)
    {
        TextSnippet? best = null;
        foreach (var snippet in snippets)
        {
            if (snippet.Name.Length == 0 || !HasLongerName(snippets, snippet.Name))
            {
                continue;
            }

            if (!head.EndsWith(prefix + snippet.Name, StringComparison.Ordinal))
            {
                continue;
            }

            // The next character is still the start of a longer snippet name.
            if (HasLongerName(snippets, snippet.Name + following))
            {
                continue;
            }

            if (best is null || snippet.Name.Length > best.Name.Length)
            {
                best = snippet;
            }
        }

        return best;
    }

    private static bool HasLongerName(IReadOnlyList<TextSnippet> snippets, string token)
    {
        foreach (var snippet in snippets)
        {
            var name = snippet.Name;
            if (name.Length > token.Length && name.StartsWith(token, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
