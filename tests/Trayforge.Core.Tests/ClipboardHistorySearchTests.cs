using Trayforge.Modules.ClipboardHistory;

namespace Trayforge.Core.Tests;

public class ClipboardHistorySearchTests
{
    private static readonly DateTimeOffset When = new(2026, 12, 11, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Empty_query_returns_every_entry_in_order()
    {
        var entries = new[]
        {
            Entry("Alpha"),
            Entry("beta"),
            Entry("Gamma")
        };
        var search = new ClipboardHistorySearch();

        Assert.Equal(new[] { "Alpha", "beta", "Gamma" }, Texts(search.Filter(entries, "")));
        Assert.Equal(new[] { "Alpha", "beta", "Gamma" }, Texts(search.Filter(entries, "   ")));
        Assert.Equal(new[] { "Alpha", "beta", "Gamma" }, Texts(search.Filter(entries, null)));
        Assert.Empty(search.Filter(Array.Empty<ClipboardHistoryEntry>(), ""));
    }

    [Fact]
    public void Filter_matches_text_case_insensitively_and_keeps_order()
    {
        var entries = new[]
        {
            Entry("Hello World"),
            Entry("notes"),
            Entry("say HELLO"),
            Entry("a hello there")
        };

        var search = new ClipboardHistorySearch();
        var expected = new[] { "Hello World", "say HELLO", "a hello there" };

        Assert.Equal(expected, Texts(search.Filter(entries, "HeLLo")));
        Assert.Equal(expected, Texts(search.Filter(entries, "  hello  ")));
    }

    [Fact]
    public void No_match_returns_an_empty_list()
    {
        var entries = new[]
        {
            Entry("Alpha"),
            Entry("beta")
        };

        var matches = new ClipboardHistorySearch().Filter(entries, "missing");

        Assert.Empty(matches);
        Assert.Empty(new ClipboardHistorySearch().Filter(Array.Empty<ClipboardHistoryEntry>(), "hello"));
    }

    [Fact]
    public void Up_and_down_move_the_highlight_and_stop_at_the_ends()
    {
        var entries = new[]
        {
            Entry("one"),
            Entry("two"),
            Entry("three")
        };
        var search = new ClipboardHistorySearch();
        var visible = search.Filter(entries, "");

        Assert.Equal(0, search.HighlightIndex);
        Assert.Equal(visible[0].Id, search.Highlighted?.Id);
        Assert.False(search.MoveUp());
        Assert.Equal(0, search.HighlightIndex);

        Assert.True(search.MoveDown());
        Assert.Equal(1, search.HighlightIndex);
        Assert.Equal("two", search.Highlighted?.Text);

        Assert.True(search.MoveDown());
        Assert.Equal(2, search.HighlightIndex);
        Assert.Equal("three", search.Highlighted?.Text);
        Assert.False(search.MoveDown());
        Assert.Equal(2, search.HighlightIndex);

        Assert.True(search.MoveUp());
        Assert.Equal(1, search.HighlightIndex);
        Assert.Equal("two", search.Highlighted?.Text);
    }

    [Fact]
    public void An_empty_result_clears_the_highlight()
    {
        var search = new ClipboardHistorySearch();
        search.Filter(new[] { Entry("alpha"), Entry("beta") }, "");
        search.MoveDown();

        var matches = search.Filter(new[] { Entry("alpha"), Entry("beta") }, "missing");

        Assert.Empty(matches);
        Assert.Equal(-1, search.HighlightIndex);
        Assert.Null(search.Highlighted);
        Assert.False(search.MoveDown());
        Assert.False(search.MoveUp());
        Assert.Equal(-1, search.HighlightIndex);
    }

    [Fact]
    public void Filter_highlights_the_first_match()
    {
        var entries = new[]
        {
            Entry("alpha"),
            Entry("beta"),
            Entry("alphabet")
        };
        var search = new ClipboardHistorySearch();
        search.Filter(entries, "");
        search.MoveDown();
        search.MoveDown();

        var matches = search.Filter(entries, "alpha");

        Assert.Equal(new[] { "alpha", "alphabet" }, Texts(matches));
        Assert.Equal(0, search.HighlightIndex);
        Assert.Equal("alpha", search.Highlighted?.Text);
    }

    [Fact]
    public void ReplaceEntries_keeps_the_highlighted_entry_when_the_list_grows()
    {
        var alpha = Entry("alpha");
        var beta = Entry("beta");
        var gamma = Entry("gamma");
        var search = new ClipboardHistorySearch();
        search.Filter(new[] { alpha, beta, gamma }, "");
        Assert.True(search.MoveDown());

        var newer = Entry("newer");
        var visible = search.ReplaceEntries(new[] { newer, alpha, beta, gamma }, "");

        Assert.Equal(new[] { "newer", "alpha", "beta", "gamma" }, Texts(visible));
        Assert.Equal(2, search.HighlightIndex);
        Assert.Equal(beta.Id, search.Highlighted?.Id);
    }

    [Fact]
    public void ReplaceEntries_highlights_the_first_match_when_the_highlighted_entry_is_hidden()
    {
        var one = Entry("one");
        var two = Entry("two");
        var three = Entry("three");
        var search = new ClipboardHistorySearch();
        search.Filter(new[] { one, two, three }, "");
        search.MoveDown();
        search.MoveDown();

        var visible = search.ReplaceEntries(new[] { one, two, three }, "o");

        Assert.Equal(new[] { "one", "two" }, Texts(visible));
        Assert.Equal(0, search.HighlightIndex);
        Assert.Equal(one.Id, search.Highlighted?.Id);
    }

    [Fact]
    public void A_null_entry_list_is_rejected()
    {
        var search = new ClipboardHistorySearch();

        var filter = Assert.Throws<ArgumentNullException>(() => search.Filter(null!, ""));
        Assert.Equal("entries", filter.ParamName);

        var replace = Assert.Throws<ArgumentNullException>(() => search.ReplaceEntries(null!, ""));
        Assert.Equal("entries", replace.ParamName);
    }

    [Fact]
    public void TryHighlight_moves_to_an_entry_and_rejects_an_unknown_id()
    {
        var one = Entry("one");
        var two = Entry("two");
        var search = new ClipboardHistorySearch();
        search.Filter(new[] { one, two }, "");

        Assert.True(search.TryHighlight(two.Id));
        Assert.Equal(1, search.HighlightIndex);
        Assert.Equal(two.Id, search.Highlighted?.Id);
        Assert.False(search.TryHighlight(two.Id));
        Assert.False(search.TryHighlight(Guid.NewGuid()));
        Assert.Equal(1, search.HighlightIndex);
    }

    private static string[] Texts(IReadOnlyList<ClipboardHistoryEntry> entries)
        => entries.Select(entry => entry.Text).ToArray();

    private static ClipboardHistoryEntry Entry(string text) => new(Guid.NewGuid(), text, When);
}
