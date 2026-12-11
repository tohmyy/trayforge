namespace Trayforge.Modules.ClipboardHistory;

/// <summary>
/// Filters clipboard history by a search query and tracks the highlighted entry
/// for keyboard navigation. Matching is a case-insensitive substring of the entry text.
/// A null, empty, or whitespace query keeps every entry, in the same order.
/// The class does not touch the clipboard or any window.
/// </summary>
public sealed class ClipboardHistorySearch
{
    private IReadOnlyList<ClipboardHistoryEntry> _visible = Array.Empty<ClipboardHistoryEntry>();
    private int _highlight = -1;

    /// <summary>Index of the highlighted visible entry, or -1 when nothing is highlighted.</summary>
    public int HighlightIndex => _highlight;

    /// <summary>The highlighted entry, or null when the visible list is empty.</summary>
    public ClipboardHistoryEntry? Highlighted
    {
        get
        {
            if (_highlight < 0 || _highlight >= _visible.Count)
            {
                return null;
            }

            return _visible[_highlight];
        }
    }

    /// <summary>
    /// Returns the entries whose text contains <paramref name="query"/>, and highlights the first match.
    /// An empty query returns every entry. No match returns an empty list and clears the highlight.
    /// </summary>
    public IReadOnlyList<ClipboardHistoryEntry> Filter(IReadOnlyList<ClipboardHistoryEntry> entries, string? query)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var visible = Match(entries, query);
        _visible = visible;
        _highlight = visible.Count == 0 ? -1 : 0;
        return visible;
    }

    /// <summary>
    /// Filters <paramref name="entries"/> with the same rules as <see cref="Filter"/>
    /// and keeps the highlight on the same entry when that entry is still visible.
    /// When it is not, the first remaining match is highlighted.
    /// </summary>
    public IReadOnlyList<ClipboardHistoryEntry> ReplaceEntries(IReadOnlyList<ClipboardHistoryEntry> entries, string? query)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var previousId = Highlighted?.Id;
        var visible = Match(entries, query);
        _visible = visible;
        if (visible.Count == 0)
        {
            _highlight = -1;
            return visible;
        }

        if (previousId is Guid id)
        {
            for (var index = 0; index < visible.Count; index++)
            {
                if (visible[index].Id == id)
                {
                    _highlight = index;
                    return visible;
                }
            }
        }

        _highlight = 0;
        return visible;
    }

    /// <summary>
    /// Highlights the visible entry with <paramref name="id"/>.
    /// Returns false when that entry is not in the current list or it is already highlighted.
    /// </summary>
    public bool TryHighlight(Guid id)
    {
        for (var index = 0; index < _visible.Count; index++)
        {
            if (_visible[index].Id != id)
            {
                continue;
            }

            if (_highlight == index)
            {
                return false;
            }

            _highlight = index;
            return true;
        }

        return false;
    }

    /// <summary>Moves the highlight up one entry. Stays on the first entry.</summary>
    public bool MoveUp()
    {
        if (_highlight <= 0)
        {
            return false;
        }

        _highlight--;
        return true;
    }

    /// <summary>Moves the highlight down one entry. Stays on the last entry.</summary>
    public bool MoveDown()
    {
        if (_highlight < 0 || _highlight >= _visible.Count - 1)
        {
            return false;
        }

        _highlight++;
        return true;
    }

    private static List<ClipboardHistoryEntry> Match(IReadOnlyList<ClipboardHistoryEntry> entries, string? query)
    {
        var matches = new List<ClipboardHistoryEntry>(entries.Count);
        if (string.IsNullOrWhiteSpace(query))
        {
            foreach (var entry in entries)
            {
                ArgumentNullException.ThrowIfNull(entry);
                matches.Add(entry);
            }

            return matches;
        }

        var needle = query.Trim();
        foreach (var entry in entries)
        {
            ArgumentNullException.ThrowIfNull(entry);
            if (entry.Text.Contains(needle, StringComparison.OrdinalIgnoreCase))
            {
                matches.Add(entry);
            }
        }

        return matches;
    }
}
