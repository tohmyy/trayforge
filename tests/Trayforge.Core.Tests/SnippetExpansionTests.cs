using Trayforge.Core.Modules;
using Trayforge.Core.Tests.Support;
using Trayforge.Modules.TextSnippets;

namespace Trayforge.Core.Tests;

public class SnippetExpansionTests
{
    [Fact]
    public void A_typed_token_is_replaced_with_the_snippet()
    {
        var snippet = new TextSnippet(Guid.NewGuid(), "addr", "123 Main\r\nTown");
        var expander = Expander(";", snippet);

        var found = Feed(expander, "see ;addr");

        var replacement = Assert.Single(found);
        Assert.Equal(";addr", replacement.Trigger);
        Assert.Equal("123 Main\r\nTown", replacement.Text);
        Assert.Null(replacement.Following);
        Assert.Equal(4, replacement.CharactersAlreadyTyped);
        Assert.Equal("123 Main\r\nTown", replacement.InsertText);

        var trimmed = Expander(" ; ", snippet);
        Assert.Equal("123 Main\r\nTown", Assert.Single(Feed(trimmed, ";addr")).Text);

        var spaced = Expander(";", new TextSnippet(Guid.NewGuid(), "home address", "1 Road"));
        Assert.Equal("1 Road", Assert.Single(Feed(spaced, ";home address")).Text);
    }

    [Fact]
    public void Prefix_disabled_does_not_replace_a_typed_token()
    {
        var snippet = new TextSnippet(Guid.NewGuid(), "addr", "123 Main");
        string?[] disabled =
        {
            null,
            "",
            "   ",
            "a b",
            new string(';', SnippetExpander.MaxPrefixLength + 1)
        };

        foreach (var prefix in disabled)
        {
            Assert.Empty(Feed(Expander(prefix, snippet), ";addr"));
        }

        string? live = ";";
        var expander = new SnippetExpander(() => new[] { snippet }, () => live);
        Assert.Empty(Feed(expander, ";ad"));
        live = null;
        Assert.Empty(Feed(expander, "dr"));
    }

    [Fact]
    public void Unknown_token_is_not_replaced()
    {
        var snippet = new TextSnippet(Guid.NewGuid(), "addr", "123 Main");
        var expander = Expander(";", snippet);

        Assert.Empty(Feed(expander, ";nope"));
        Assert.Empty(Feed(expander, ";Addr"));
        Assert.Empty(Feed(expander, "addr"));

        var replacement = Assert.Single(Feed(expander, ";addr"));
        Assert.Equal(";addr", replacement.Trigger);
        Assert.Equal("123 Main", replacement.Text);
    }

    [Fact]
    public void A_longer_name_delays_the_shorter_token()
    {
        var shorter = new TextSnippet(Guid.NewGuid(), "ad", "short");
        var longer = new TextSnippet(Guid.NewGuid(), "addr", "long");
        var address = new TextSnippet(Guid.NewGuid(), "address", "full");
        var expander = Expander(";", shorter, longer, address);

        Assert.Empty(Feed(expander, ";addr"));

        var full = Assert.Single(Feed(expander, "ess"));
        Assert.Equal(";address", full.Trigger);
        Assert.Equal("full", full.Text);
        Assert.Null(full.Following);

        var boundary = Assert.Single(Feed(expander, ";ad "));
        Assert.Equal(";ad", boundary.Trigger);
        Assert.Equal("short", boundary.Text);
        Assert.Equal(' ', boundary.Following);
        Assert.Equal(3, boundary.CharactersAlreadyTyped);
        Assert.Equal("short ", boundary.InsertText);
    }

    [Fact]
    public void A_boundary_keeps_the_prefix_for_the_next_token()
    {
        var shorter = new TextSnippet(Guid.NewGuid(), "ad", "short");
        var longer = new TextSnippet(Guid.NewGuid(), "addr", "long");
        var expander = Expander(";", shorter, longer);

        var first = Assert.Single(Feed(expander, ";ad;"));
        Assert.Equal(";ad", first.Trigger);
        Assert.Equal("short", first.Text);
        Assert.Equal(';', first.Following);

        var second = Assert.Single(Feed(expander, "addr"));
        Assert.Equal(";addr", second.Trigger);
        Assert.Equal("long", second.Text);
    }

    [Fact]
    public void Backspace_corrects_the_token_and_a_break_clears_it()
    {
        var snippet = new TextSnippet(Guid.NewGuid(), "addr", "123 Main");
        var corrected = Expander(";", snippet);
        Assert.Empty(Feed(corrected, ";adr"));
        corrected.Backspace();
        Assert.Equal("123 Main", Assert.Single(Feed(corrected, "dr")).Text);

        var broken = Expander(";", snippet);
        Assert.Empty(Feed(broken, ";ad"));
        broken.Reset();
        Assert.Empty(Feed(broken, "dr"));
        Assert.Equal(";addr", Assert.Single(Feed(broken, ";addr")).Trigger);
    }

    [Fact]
    public void Enable_watches_the_keyboard_and_a_blank_prefix_does_not_expand()
    {
        using var temp = new TempDirectory();
        var store = TextSnippetStore.Load(temp.Path, new FakeSnippetClipboard());
        store.Create("addr", "123 Main");
        var (settings, _) = SettingsFactory.Create();
        var log = new ListModuleLog();
        var hook = new FakeKeyboardHook();
        using var module = new TextSnippetsModule(store, hook);

        module.Enable(new ModuleContext(TextSnippetsModule.ModuleId, settings, log, temp.Path));

        Assert.Equal(1, hook.StartCount);
        Assert.True(hook.IsStarted);
        Assert.Contains(log.Infos, entry => entry.Message.Contains("expansion is off", StringComparison.OrdinalIgnoreCase));
        Assert.Empty(hook.Type(";addr"));

        settings.SetString(TextSnippetsModule.ModuleId, TextSnippetsModule.ExpansionPrefixSetting, ";");
        module.OnSettingsChanged();

        Assert.Contains(log.Infos, entry => entry.Message.Contains("expansion is on", StringComparison.OrdinalIgnoreCase));
        var replacement = Assert.Single(hook.Type("xx;addr"));
        Assert.Equal(";addr", replacement.Trigger);
        Assert.Equal("123 Main", replacement.Text);

        hook.Type(";adr");
        hook.Backspace();
        Assert.Equal("123 Main", Assert.Single(hook.Type("dr")).Text);

        hook.Type(";ad");
        hook.Interrupt();
        Assert.Empty(hook.Type("dr"));

        module.Disable();
        module.Disable();

        Assert.Equal(1, hook.StopCount);
        Assert.False(hook.IsStarted);
        Assert.Empty(hook.Type(";addr"));
        Assert.False(module.IsActive);
    }

    [Fact]
    public void A_snippet_added_while_enabled_expands_on_the_next_token()
    {
        using var temp = new TempDirectory();
        var store = TextSnippetStore.Load(temp.Path, new FakeSnippetClipboard());
        var (settings, _) = SettingsFactory.Create();
        settings.SetString(TextSnippetsModule.ModuleId, TextSnippetsModule.ExpansionPrefixSetting, " ; ");
        var hook = new FakeKeyboardHook();
        using var module = new TextSnippetsModule(store, hook);

        module.Enable(new ModuleContext(TextSnippetsModule.ModuleId, settings, new ListModuleLog(), temp.Path));
        Assert.Empty(hook.Type(";addr"));

        store.Create("addr", "123 Main");

        Assert.Equal("123 Main", Assert.Single(hook.Type(";addr")).Text);
    }

    private static SnippetExpander Expander(string? prefix, params TextSnippet[] snippets)
        => new(() => snippets, () => prefix);

    private static List<SnippetReplacement> Feed(SnippetExpander expander, string sequence)
    {
        var found = new List<SnippetReplacement>();
        foreach (var character in sequence)
        {
            var replacement = expander.Accept(character);
            if (replacement is not null)
            {
                found.Add(replacement);
            }
        }

        return found;
    }

    private sealed class FakeSnippetClipboard : ISnippetClipboard
    {
        public void WriteText(string text) => ArgumentNullException.ThrowIfNull(text);
    }
}

internal sealed class FakeKeyboardHook : IKeyboardHook
{
    public int StartCount { get; private set; }

    public int StopCount { get; private set; }

    public bool IsStarted { get; private set; }

    public event EventHandler<TypedCharacterEventArgs>? CharacterTyped;

    public event EventHandler? BackspaceTyped;

    public event EventHandler? TypingInterrupted;

    public void Start()
    {
        if (IsStarted)
        {
            throw new InvalidOperationException("The keyboard hook is already started.");
        }

        IsStarted = true;
        StartCount++;
    }

    public void StopListening()
    {
        if (!IsStarted)
        {
            return;
        }

        IsStarted = false;
        StopCount++;
    }

    public List<SnippetReplacement> Type(string sequence)
    {
        var found = new List<SnippetReplacement>();
        foreach (var character in sequence)
        {
            var args = new TypedCharacterEventArgs(character);
            CharacterTyped?.Invoke(this, args);
            if (args.Replacement is not null)
            {
                found.Add(args.Replacement);
            }
        }

        return found;
    }

    public void Backspace() => BackspaceTyped?.Invoke(this, EventArgs.Empty);

    public void Interrupt() => TypingInterrupted?.Invoke(this, EventArgs.Empty);
}
