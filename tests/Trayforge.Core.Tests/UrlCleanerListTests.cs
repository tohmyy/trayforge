using System.Text.Json;
using Trayforge.Core.Modules;
using Trayforge.Core.Settings;
using Trayforge.Core.Tests.Support;
using Trayforge.Modules.UrlCleaner;

namespace Trayforge.Core.Tests;

public class UrlCleanerListTests
{
    [Theory]
    [InlineData(true, false, false, true)]
    [InlineData(true, false, true, false)]
    [InlineData(false, true, false, true)]
    [InlineData(false, true, true, false)]
    [InlineData(true, true, true, false)]
    [InlineData(false, false, false, false)]
    [InlineData(false, false, true, false)]
    public void A_kept_name_wins_and_an_extra_name_is_stripped(bool builtIn, bool strip, bool keep, bool removed)
    {
        var name = builtIn ? "utm_source" : "mc_eid";
        var rules = UrlParameterRules.Parse(strip ? name : null, keep ? name : null);

        Assert.Equal(removed, rules.ShouldRemove(name));
        Assert.Equal(removed, rules.ShouldRemove(name.ToUpperInvariant()));
    }

    [Fact]
    public void Parse_keeps_the_first_spelling_and_drops_names_that_are_not_one_parameter()
    {
        var rules = UrlParameterRules.Parse(
            " mc_eid, MC_EID; bad=name\nutm , café &nope, , igshid ",
            " UTM_SOURCE, fbclid, fbclid ");

        Assert.Equal(new[] { "mc_eid", "utm", "café", "igshid" }, rules.ExtraStrip);
        Assert.Equal(new[] { "UTM_SOURCE", "fbclid" }, rules.Keep);
        Assert.False(rules.ShouldRemove(""));
        Assert.False(rules.ShouldRemove("utm_source_id"));
    }

    [Fact]
    public void A_kept_built_in_parameter_stays_and_other_tracking_parameters_go()
    {
        var rules = UrlParameterRules.Parse(stripText: null, keepText: "UTM_SOURCE");

        Assert.Equal(
            "https://example.com/a?utm_source=news&id=1",
            UrlCleaner.Clean("https://example.com/a?utm_source=news&fbclid=z&id=1", rules));
        Assert.Null(UrlCleaner.Clean("https://example.com/a?utm_source=news&id=1", rules));
        Assert.Equal(
            UrlCleaner.Clean("https://example.com/a?utm_medium=email&id=1"),
            UrlCleaner.Clean("https://example.com/a?utm_medium=email&id=1", UrlParameterRules.BuiltInOnly));
    }

    [Fact]
    public void An_extra_parameter_is_removed_unless_keep_also_names_it()
    {
        var stripped = UrlParameterRules.Parse("mc_eid, igshid", keepText: null);
        Assert.Equal(
            "https://example.com/a?id=1",
            UrlCleaner.Clean("https://example.com/a?mc_eid=1&id=1&IGSHID=2", stripped));
        Assert.Equal(
            "https://example.com/a?id=1",
            UrlCleaner.Clean("https://example.com/a?mc_eid&id=1", stripped));

        var kept = UrlParameterRules.Parse("mc_eid, igshid", "mc_eid");
        Assert.Equal(
            "https://example.com/a?Mc_Eid=1&id=1",
            UrlCleaner.Clean("https://example.com/a?Mc_Eid=1&id=1&igshid=2", kept));
    }

    [Fact]
    public void Keep_wins_over_the_built_in_list_and_over_the_extra_strip_list()
    {
        var rules = UrlParameterRules.Parse("utm_source, mc_eid", "UTM_SOURCE");

        Assert.Equal(
            "https://example.com/a?utm_source=news&id=1#mc_eid=stay",
            UrlCleaner.Clean(
                "https://example.com/a?utm_source=news&mc_eid=1&utm_medium=x&id=1#mc_eid=stay",
                rules));
        Assert.Null(UrlCleaner.Clean("see https://example.com/a?mc_eid=1", rules));
        Assert.Null(UrlCleaner.Clean("https://example.com/a#mc_eid=1", rules));
    }

    [Fact]
    public void An_extra_name_does_not_remove_a_longer_parameter()
    {
        var rules = UrlParameterRules.Parse("mc", keepText: null);

        Assert.Equal(
            "https://example.com/a?mc_eid=1",
            UrlCleaner.Clean("https://example.com/a?mc=1&mc_eid=1", rules));
        Assert.Equal(
            "https://example.com/a#mc=1",
            UrlCleaner.Clean("https://example.com/a?mc=1#mc=1", rules));
    }

    [Fact]
    public void Rewrite_reports_the_trimmed_link_and_the_cleaned_link()
    {
        var rewrite = UrlCleaner.Rewrite(
            "  https://example.com/a?mc_eid=1&id=2\r\n",
            UrlParameterRules.Parse("mc_eid", keepText: null));

        Assert.NotNull(rewrite);
        Assert.Equal("https://example.com/a?mc_eid=1&id=2", rewrite.Before);
        Assert.Equal("https://example.com/a?id=2", rewrite.After);
        Assert.Null(UrlCleaner.Rewrite("https://example.com/a?id=2", UrlParameterRules.Parse("mc_eid", null)));
    }

    [Fact]
    public void The_last_cleaned_link_is_reloaded_from_disk()
    {
        using var temp = new TempDirectory();
        var store = UrlCleanerPreviewStore.Load(temp.Path);
        var raised = 0;
        store.Changed += (_, _) => raised++;

        Assert.Null(store.Last);
        Assert.Null(store.LoadProblem);
        Assert.False(File.Exists(Path.Combine(temp.Path, UrlCleanerPreviewStore.FileName)));

        var before = "https://example.com/a?utm_source=news&id=1";
        var after = "https://example.com/a?id=1";
        store.Remember(before, after);

        Assert.Equal(1, raised);
        Assert.Equal(new UrlCleanerPreview(before, after), store.Last);
        Assert.Empty(Directory.GetFiles(temp.Path, "*.tmp"));

        var path = Path.Combine(temp.Path, UrlCleanerPreviewStore.FileName);
        using (var document = JsonDocument.Parse(File.ReadAllText(path)))
        {
            Assert.Equal(1, document.RootElement.GetProperty("version").GetInt32());
            Assert.Equal(before, document.RootElement.GetProperty("before").GetString());
            Assert.Equal(after, document.RootElement.GetProperty("after").GetString());
        }

        store.Remember(before, after);
        Assert.Equal(1, raised);

        var loaded = UrlCleanerPreviewStore.Load(temp.Path);
        Assert.Equal(store.Last, loaded.Last);
        Assert.Null(loaded.LoadProblem);

        store.Remember("https://example.com/b?gclid=1", "https://example.com/b");
        Assert.Equal(2, raised);
        Assert.Equal("https://example.com/b", UrlCleanerPreviewStore.Load(temp.Path).Last?.After);
    }

    [Fact]
    public void A_missing_preview_file_loads_nothing_and_a_partial_file_is_left_in_place()
    {
        using var temp = new TempDirectory();
        var missing = Path.Combine(temp.Path, "not-created");
        var store = UrlCleanerPreviewStore.Load(missing);

        Assert.Null(store.Last);
        Assert.Null(store.LoadProblem);
        Assert.False(Directory.Exists(missing));

        var path = Path.Combine(temp.Path, UrlCleanerPreviewStore.FileName);
        File.WriteAllText(path, """{ "version": 2 }""");
        var partial = UrlCleanerPreviewStore.Load(temp.Path);

        Assert.Null(partial.Last);
        Assert.Null(partial.LoadProblem);
        Assert.Equal("""{ "version": 2 }""", File.ReadAllText(path));
    }

    [Fact]
    public void A_corrupt_preview_file_is_kept_aside_and_the_next_clean_replaces_it()
    {
        using var temp = new TempDirectory();
        var path = Path.Combine(temp.Path, UrlCleanerPreviewStore.FileName);
        File.WriteAllText(path, "{not json");

        var store = UrlCleanerPreviewStore.Load(temp.Path);

        Assert.Null(store.Last);
        Assert.Contains("kept aside", store.LoadProblem, StringComparison.Ordinal);
        Assert.False(File.Exists(path));
        var quarantined = Path.Combine(temp.Path, UrlCleanerPreviewStore.UnreadableFileName);
        Assert.Equal("{not json", File.ReadAllText(quarantined));

        store.Reload();
        Assert.Contains("kept aside", store.LoadProblem, StringComparison.Ordinal);

        store.Remember("https://example.com/a?utm_source=1", "https://example.com/a");

        Assert.Null(store.LoadProblem);
        Assert.Equal("https://example.com/a", store.Last?.After);
        Assert.Equal("{not json", File.ReadAllText(quarantined));
        var loaded = UrlCleanerPreviewStore.Load(temp.Path);
        Assert.Equal("https://example.com/a?utm_source=1", loaded.Last?.Before);
        Assert.Null(loaded.LoadProblem);
    }

    [Fact]
    public void Remember_leaves_the_previous_preview_when_the_folder_cannot_be_created()
    {
        using var temp = new TempDirectory();
        var blocked = Path.Combine(temp.Path, "blocked");
        File.WriteAllText(blocked, "not a directory");
        var store = UrlCleanerPreviewStore.Load(blocked);
        var raised = 0;
        store.Changed += (_, _) => raised++;

        Assert.Throws<IOException>(() => store.Remember("https://example.com/a?utm_source=1", "https://example.com/a"));

        Assert.Equal(0, raised);
        Assert.Null(store.Last);
        Assert.Null(store.LoadProblem);
    }

    [Fact]
    public void The_running_module_applies_keep_and_strip_and_remembers_the_link()
    {
        using var fixture = new Fixture();
        fixture.Settings.SetString(UrlCleanerModule.ModuleId, UrlCleanerModule.StripParametersSetting, "mc_eid, utm_source");
        fixture.Settings.SetString(UrlCleanerModule.ModuleId, UrlCleanerModule.KeepParametersSetting, "utm_source");
        fixture.Enable();

        Assert.Contains(fixture.Log.Infos, entry => entry.Message.Contains("Also stripping mc_eid, utm_source.", StringComparison.Ordinal));
        Assert.Contains(fixture.Log.Infos, entry => entry.Message.Contains("Always keeping utm_source.", StringComparison.Ordinal));

        var copied = "https://example.com/a?utm_source=news&mc_eid=1&utm_medium=x&id=2#mc_eid=stay";
        fixture.Copy(copied);

        var cleaned = "https://example.com/a?utm_source=news&id=2#mc_eid=stay";
        Assert.Equal(cleaned, fixture.Clipboard.Text);
        Assert.Equal(new UrlCleanerPreview(copied, cleaned), fixture.Preview.Last);

        fixture.Copy("notes, not a link");
        Assert.Equal("notes, not a link", fixture.Clipboard.Text);
        Assert.Equal(new UrlCleanerPreview(copied, cleaned), fixture.Preview.Last);

        var loaded = UrlCleanerPreviewStore.Load(fixture.Directory);
        Assert.Equal(fixture.Preview.Last, loaded.Last);

        fixture.Module.Disable();
        fixture.Copy("https://example.com/a?utm_source=again");
        Assert.Equal("https://example.com/a?utm_source=again", fixture.Clipboard.Text);
        Assert.Equal(cleaned, UrlCleanerPreviewStore.Load(fixture.Directory).Last?.After);
    }

    [Fact]
    public void Clearing_keep_lets_the_built_in_parameter_be_removed_on_the_next_copy()
    {
        using var fixture = new Fixture();
        fixture.Settings.SetString(UrlCleanerModule.ModuleId, UrlCleanerModule.KeepParametersSetting, "utm_source");
        fixture.Enable();
        fixture.Copy("https://example.com/a?utm_source=news&fbclid=z");
        Assert.Equal("https://example.com/a?utm_source=news", fixture.Clipboard.Text);

        fixture.Settings.SetString(UrlCleanerModule.ModuleId, UrlCleanerModule.KeepParametersSetting, "");
        fixture.Module.OnSettingsChanged();

        Assert.Contains(
            fixture.Log.Infos,
            entry => entry.Message.Contains("No parameters to always keep.", StringComparison.Ordinal));

        fixture.Copy("https://example.com/b?utm_source=news&id=1");
        Assert.Equal("https://example.com/b?id=1", fixture.Clipboard.Text);
        Assert.Equal("https://example.com/b?id=1", fixture.Preview.Last?.After);
    }

    [Fact]
    public void A_corrupt_preview_does_not_stop_cleaning()
    {
        using var temp = new TempDirectory();
        File.WriteAllText(Path.Combine(temp.Path, UrlCleanerPreviewStore.FileName), "{not json");
        var preview = UrlCleanerPreviewStore.Load(temp.Path);
        var clipboard = new FakeClipboard();
        var changes = new FakeClipboardChanges();
        var log = new ListModuleLog();
        using var module = new UrlCleanerModule(clipboard, changes, preview);
        var (settings, _) = SettingsFactory.Create();

        module.Enable(new ModuleContext(UrlCleanerModule.ModuleId, settings, log, temp.Path));
        clipboard.Text = "https://example.com/a?utm_source=news&id=4";
        changes.Raise();

        Assert.True(module.IsActive);
        Assert.Equal("https://example.com/a?id=4", clipboard.Text);
        Assert.Contains(log.Errors, entry => entry.Message.Contains("kept aside", StringComparison.Ordinal));
        Assert.Equal("https://example.com/a?id=4", preview.Last?.After);
        Assert.Null(preview.LoadProblem);
        Assert.Equal(
            "{not json",
            File.ReadAllText(Path.Combine(temp.Path, UrlCleanerPreviewStore.UnreadableFileName)));
    }

    [Fact]
    public void A_preview_that_cannot_be_saved_leaves_the_cleaned_link_on_the_clipboard()
    {
        using var temp = new TempDirectory();
        var blocked = Path.Combine(temp.Path, "blocked");
        File.WriteAllText(blocked, "not a directory");
        var preview = UrlCleanerPreviewStore.Load(blocked);
        var clipboard = new FakeClipboard();
        var changes = new FakeClipboardChanges();
        var log = new ListModuleLog();
        using var module = new UrlCleanerModule(clipboard, changes, preview);
        var (settings, _) = SettingsFactory.Create();
        module.Enable(new ModuleContext(UrlCleanerModule.ModuleId, settings, log, temp.Path));

        clipboard.Text = "https://example.com/a?utm_source=news";
        changes.Raise();

        Assert.Equal("https://example.com/a", clipboard.Text);
        Assert.Null(preview.Last);
        Assert.True(module.IsActive);
        Assert.Contains(log.Errors, entry => entry.Message.Contains("last cleaned link", StringComparison.Ordinal));
        Assert.DoesNotContain(log.Errors, entry => entry.Message.Contains("copied link", StringComparison.Ordinal));
    }

    private sealed class Fixture : IDisposable
    {
        private readonly TempDirectory _storage = new();

        public Fixture()
        {
            Clipboard = new FakeClipboard();
            Changes = new FakeClipboardChanges();
            Log = new ListModuleLog();
            (Settings, _) = SettingsFactory.Create();
            Preview = UrlCleanerPreviewStore.Load(_storage.Path);
            Module = new UrlCleanerModule(Clipboard, Changes, Preview);
        }

        public string Directory => _storage.Path;

        public FakeClipboard Clipboard { get; }

        public FakeClipboardChanges Changes { get; }

        public ListModuleLog Log { get; }

        public SettingsService Settings { get; }

        public UrlCleanerPreviewStore Preview { get; }

        public UrlCleanerModule Module { get; }

        public void Enable()
            => Module.Enable(new ModuleContext(UrlCleanerModule.ModuleId, Settings, Log, Directory));

        public void Copy(string text)
        {
            Clipboard.Text = text;
            Changes.Raise();
        }

        public void Dispose()
        {
            Module.Dispose();
            _storage.Dispose();
        }
    }

    private sealed class FakeClipboard : IClipboard
    {
        public string? Text { get; set; }

        public string? ReadText() => Text;

        public void WriteText(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            Text = text;
        }
    }

    private sealed class FakeClipboardChanges : IClipboardChangeSource
    {
        public event EventHandler? Changed;

        public void Start()
        {
        }

        public void StopListening()
        {
        }

        public void Raise() => Changed?.Invoke(this, EventArgs.Empty);
    }
}
