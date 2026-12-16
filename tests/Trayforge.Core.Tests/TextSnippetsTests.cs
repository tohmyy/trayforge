using System.Text.Json;
using Trayforge.Core.Modules;
using Trayforge.Core.Tests.Support;
using Trayforge.Modules.TextSnippets;

namespace Trayforge.Core.Tests;

public class TextSnippetsTests
{
    [Fact]
    public void Create_persists_a_snippet_as_json()
    {
        using var temp = new TempDirectory();
        var clipboard = new FakeSnippetClipboard();
        var store = TextSnippetStore.Load(temp.Path, clipboard);
        var text = "line1\r\nline2\t\"quoted\" <tag> café";

        var created = store.Create("  Home address  ", text);

        Assert.Equal("Home address", created.Name);
        Assert.Equal(text, created.Text);
        Assert.Equal(new[] { "Home address" }, Names(store));
        Assert.Empty(Directory.GetFiles(temp.Path, "*.tmp"));

        var path = Path.Combine(temp.Path, TextSnippetStore.FileName);
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        Assert.Equal(1, document.RootElement.GetProperty("version").GetInt32());

        var loaded = TextSnippetStore.Load(temp.Path, clipboard);
        var snippet = Assert.Single(loaded.Snippets);
        Assert.Equal(created.Id, snippet.Id);
        Assert.Equal("Home address", snippet.Name);
        Assert.Equal(text, snippet.Text);
        Assert.Null(loaded.LoadProblem);
    }

    [Fact]
    public void Create_rejects_a_blank_name_or_blank_text()
    {
        using var temp = new TempDirectory();
        var store = TextSnippetStore.Load(temp.Path, new FakeSnippetClipboard());

        Assert.Throws<ArgumentException>(() => store.Create("  ", "text"));
        Assert.Throws<ArgumentException>(() => store.Create("addr\nline", "text"));
        Assert.Throws<ArgumentException>(() => store.Create("addr", ""));

        Assert.Empty(store.Snippets);
        Assert.False(File.Exists(Path.Combine(temp.Path, TextSnippetStore.FileName)));
    }

    [Fact]
    public void Rename_updates_the_saved_name()
    {
        using var temp = new TempDirectory();
        var clipboard = new FakeSnippetClipboard();
        var store = TextSnippetStore.Load(temp.Path, clipboard);
        var created = store.Create("addr", "123 Main");
        store.Create("city", "Portland");

        Assert.True(store.Rename(created.Id, "  address  "));

        Assert.Equal(new[] { "address", "city" }, Names(store));
        var renamed = store.Snippets[0];
        Assert.Equal(created.Id, renamed.Id);
        Assert.Equal("123 Main", renamed.Text);

        var loaded = TextSnippetStore.Load(temp.Path, clipboard);
        Assert.Equal(new[] { "address", "city" }, Names(loaded));
        Assert.Equal(created.Id, loaded.Snippets[0].Id);
        Assert.Equal("123 Main", loaded.Snippets[0].Text);

        var duplicate = Assert.Throws<ArgumentException>(() => store.Rename(created.Id, "city"));
        Assert.Contains("already saved", duplicate.Message, StringComparison.Ordinal);
        Assert.Equal("address", TextSnippetStore.Load(temp.Path, clipboard).Snippets[0].Name);
        Assert.False(store.Rename(Guid.NewGuid(), "missing"));
    }

    [Fact]
    public void Update_changes_the_saved_text()
    {
        using var temp = new TempDirectory();
        var clipboard = new FakeSnippetClipboard();
        var store = TextSnippetStore.Load(temp.Path, clipboard);
        var created = store.Create("addr", "old");

        Assert.True(store.Update(created.Id, "addr", "new\r\nline"));

        var loaded = TextSnippetStore.Load(temp.Path, clipboard);
        var snippet = Assert.Single(loaded.Snippets);
        Assert.Equal(created.Id, snippet.Id);
        Assert.Equal("addr", snippet.Name);
        Assert.Equal("new\r\nline", snippet.Text);
    }

    [Fact]
    public void Delete_removes_the_snippet_from_disk()
    {
        using var temp = new TempDirectory();
        var clipboard = new FakeSnippetClipboard();
        var store = TextSnippetStore.Load(temp.Path, clipboard);
        var first = store.Create("keep", "stay");
        var second = store.Create("drop", "gone");

        Assert.True(store.Delete(second.Id));
        Assert.False(store.Delete(second.Id));

        var loaded = TextSnippetStore.Load(temp.Path, clipboard);
        var snippet = Assert.Single(loaded.Snippets);
        Assert.Equal(first.Id, snippet.Id);
        Assert.Equal("keep", snippet.Name);
        var saved = File.ReadAllText(Path.Combine(temp.Path, TextSnippetStore.FileName));
        Assert.DoesNotContain("drop", saved, StringComparison.Ordinal);
        Assert.DoesNotContain("gone", saved, StringComparison.Ordinal);

        Assert.True(store.Delete(first.Id));
        Assert.Empty(TextSnippetStore.Load(temp.Path, clipboard).Snippets);
    }

    [Fact]
    public void Reload_reads_snippets_saved_on_disk()
    {
        using var temp = new TempDirectory();
        var clipboard = new FakeSnippetClipboard();
        var store = TextSnippetStore.Load(temp.Path, clipboard);
        var created = store.Create("one", "Hello");

        var other = TextSnippetStore.Load(temp.Path, clipboard);
        Assert.Equal(created.Id, Assert.Single(other.Snippets).Id);
        Assert.True(other.Rename(created.Id, "two"));
        other.Create("three", "More");

        store.Reload();

        Assert.Equal(new[] { "two", "three" }, Names(store));
        Assert.Equal(created.Id, store.Snippets[0].Id);
        Assert.Equal("Hello", store.Snippets[0].Text);
        Assert.Null(store.LoadProblem);
    }

    [Fact]
    public void Missing_file_loads_an_empty_list()
    {
        using var temp = new TempDirectory();
        var missing = Path.Combine(temp.Path, "not-created");
        var store = TextSnippetStore.Load(missing, new FakeSnippetClipboard());

        Assert.Empty(store.Snippets);
        Assert.Null(store.LoadProblem);
        Assert.False(Directory.Exists(missing));
        Assert.False(File.Exists(Path.Combine(missing, TextSnippetStore.FileName)));
    }

    [Fact]
    public void Corrupt_file_loads_an_empty_list_without_throwing()
    {
        using var temp = new TempDirectory();
        var clipboard = new FakeSnippetClipboard();
        var path = Path.Combine(temp.Path, TextSnippetStore.FileName);
        File.WriteAllText(path, "{not json");

        var store = TextSnippetStore.Load(temp.Path, clipboard);

        Assert.Empty(store.Snippets);
        Assert.NotNull(store.LoadProblem);
        Assert.Contains("kept aside", store.LoadProblem, StringComparison.Ordinal);
        Assert.False(File.Exists(path));
        var quarantined = Path.Combine(temp.Path, TextSnippetStore.UnreadableFileName);
        Assert.Equal("{not json", File.ReadAllText(quarantined));

        var created = store.Create("recovered", "back");
        var loaded = TextSnippetStore.Load(temp.Path, clipboard);
        var snippet = Assert.Single(loaded.Snippets);
        Assert.Equal(created.Id, snippet.Id);
        Assert.Equal("recovered", snippet.Name);
        Assert.Equal("back", snippet.Text);
        Assert.Equal("{not json", File.ReadAllText(quarantined));
    }

    [Fact]
    public void A_partial_file_keeps_the_readable_snippets()
    {
        using var temp = new TempDirectory();
        var kept = Guid.NewGuid();
        var json = """
            {
              "version": 1,
              "snippets": [
                { "name": "skip-me" },
                { "id": "PLACEHOLDER", "name": "addr", "text": "123 Main" },
                { "id": "PLACEHOLDER", "name": "addr", "text": "duplicate" },
                "nope"
              ]
            }
            """;
        json = json.Replace("PLACEHOLDER", kept.ToString("D"), StringComparison.Ordinal);
        File.WriteAllText(Path.Combine(temp.Path, TextSnippetStore.FileName), json);

        var store = TextSnippetStore.Load(temp.Path, new FakeSnippetClipboard());

        var snippet = Assert.Single(store.Snippets);
        Assert.Equal(kept, snippet.Id);
        Assert.Equal("addr", snippet.Name);
        Assert.Equal("123 Main", snippet.Text);
        Assert.Null(store.LoadProblem);
    }

    [Fact]
    public void Copy_puts_the_snippet_text_on_the_clipboard()
    {
        using var temp = new TempDirectory();
        var clipboard = new FakeSnippetClipboard();
        var store = TextSnippetStore.Load(temp.Path, clipboard);
        var created = store.Create("addr", "123 Main");
        var before = File.ReadAllText(Path.Combine(temp.Path, TextSnippetStore.FileName));

        Assert.True(store.Copy(created.Id));
        Assert.False(store.Copy(Guid.NewGuid()));

        Assert.Equal(new[] { "123 Main" }, clipboard.Writes.ToArray());
        Assert.Equal("123 Main", clipboard.Text);
        Assert.Equal(before, File.ReadAllText(Path.Combine(temp.Path, TextSnippetStore.FileName)));
        Assert.Equal(new[] { "addr" }, Names(store));
    }

    [Fact]
    public void Factory_metadata_matches_the_module()
    {
        using var temp = new TempDirectory();
        var factory = new TextSnippetsModuleFactory(
            TextSnippetStore.Load(temp.Path, new FakeSnippetClipboard()),
            new FakeKeyboardHook());

        using var module = factory.Create();

        Assert.Equal(TextSnippetsModule.ModuleId, factory.Id);
        Assert.Equal("text-snippets", module.Id);
        Assert.Equal("Text snippets", module.Name);
        Assert.Equal(factory.Name, module.Name);
        Assert.Equal(factory.Description, module.Description);
        Assert.Equal("Expansion", factory.SettingsSection.Title);
        var prefix = Assert.Single(factory.SettingsSection.Fields);
        Assert.Equal(TextSnippetsModule.ExpansionPrefixSetting, prefix.Key);
        Assert.Equal(SettingKind.Text, prefix.Kind);
        Assert.Equal(string.Empty, prefix.StringDefault);
        Assert.Empty(factory.SettingsSection.Actions);
    }

    [Fact]
    public void Enable_reloads_saved_snippets_and_disable_leaves_them_on_disk()
    {
        using var temp = new TempDirectory();
        var clipboard = new FakeSnippetClipboard();
        var created = TextSnippetStore.Load(temp.Path, clipboard).Create("keep", "body");
        var store = TextSnippetStore.Load(temp.Path, clipboard);
        var (settings, _) = SettingsFactory.Create();
        var log = new ListModuleLog();
        using var module = new TextSnippetsModule(store, new FakeKeyboardHook());

        module.Enable(new ModuleContext(TextSnippetsModule.ModuleId, settings, log, temp.Path));

        Assert.True(module.IsActive);
        Assert.Equal(created.Id, Assert.Single(store.Snippets).Id);
        Assert.Contains(log.Infos, entry => entry.Message.Contains("Settings", StringComparison.Ordinal));
        Assert.Empty(log.Errors);

        module.Disable();

        Assert.False(module.IsActive);
        var loaded = TextSnippetStore.Load(temp.Path, clipboard);
        Assert.Equal("keep", Assert.Single(loaded.Snippets).Name);
        Assert.Equal(created.Id, loaded.Snippets[0].Id);
    }

    [Fact]
    public void Enable_keeps_running_when_the_snippet_file_is_corrupt()
    {
        using var temp = new TempDirectory();
        var clipboard = new FakeSnippetClipboard();
        var store = TextSnippetStore.Load(temp.Path, clipboard);
        File.WriteAllText(Path.Combine(temp.Path, TextSnippetStore.FileName), "{not json");
        var (settings, _) = SettingsFactory.Create();
        var log = new ListModuleLog();
        using var module = new TextSnippetsModule(store, new FakeKeyboardHook());

        module.Enable(new ModuleContext(TextSnippetsModule.ModuleId, settings, log, temp.Path));

        Assert.True(module.IsActive);
        Assert.Empty(store.Snippets);
        Assert.Contains(log.Errors, entry => entry.Message.Contains("kept aside", StringComparison.Ordinal));
        Assert.Equal(
            "{not json",
            File.ReadAllText(Path.Combine(temp.Path, TextSnippetStore.UnreadableFileName)));
    }

    private static string[] Names(TextSnippetStore store)
        => store.Snippets.Select(snippet => snippet.Name).ToArray();

    private sealed class FakeSnippetClipboard : ISnippetClipboard
    {
        public List<string> Writes { get; } = new();

        public string? Text { get; private set; }

        public void WriteText(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            Writes.Add(text);
            Text = text;
        }
    }
}
