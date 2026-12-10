using System.Globalization;
using Trayforge.Core.Modules;
using Trayforge.Core.Settings;
using Trayforge.Core.Tests.Support;
using Trayforge.Modules.ClipboardHistory;

namespace Trayforge.Core.Tests;

public class ClipboardHistoryModuleTests
{
    [Fact]
    public void Factory_metadata_matches_the_module()
    {
        var factory = new ClipboardHistoryModuleFactory(new FakeClipboard(), new FakeClipboardChanges(), new RecordingHistoryView());

        using var module = factory.Create();

        Assert.Equal(ClipboardHistoryModule.ModuleId, factory.Id);
        Assert.Equal("clipboard-history", module.Id);
        Assert.Equal(factory.Name, module.Name);
        Assert.Equal(factory.Description, module.Description);
        Assert.Equal("History", factory.SettingsSection.Title);
        Assert.Equal(
            new[] { ClipboardHistoryModule.MaxEntriesSetting, ClipboardHistoryModule.PausedSetting },
            factory.SettingsSection.Fields.Select(field => field.Key).ToArray());

        var maximum = factory.SettingsSection.Fields[0];
        Assert.Equal(SettingKind.Number, maximum.Kind);
        Assert.Equal(ClipboardHistoryModule.DefaultMaxEntries, maximum.IntDefault);
        Assert.Equal(ClipboardHistoryModule.MinimumMaxEntries, maximum.IntMinimum);
        Assert.Equal(ClipboardHistoryModule.MaximumMaxEntries, maximum.IntMaximum);

        var pause = factory.SettingsSection.Fields[1];
        Assert.Equal(SettingKind.Boolean, pause.Kind);
        Assert.False(pause.BoolDefault);

        var clear = Assert.Single(factory.SettingsSection.Actions);
        Assert.Equal(ClipboardHistoryModule.ClearAction, clear.Key);
        Assert.Equal("Clear history", clear.Label);
        Assert.Equal("Clear every saved clipboard entry? This cannot be undone.", clear.Confirmation);
    }

    [Fact]
    public void Enable_records_plain_text_into_the_storage_directory()
    {
        using var fixture = new Fixture();
        var history = fixture.EnableAndCapture("first line", "second line");

        Assert.Equal(1, fixture.Changes.StartCount);
        Assert.Equal(1, fixture.View.ShowCount);
        Assert.True(fixture.Module.IsActive);
        AssertTexts(history, "second line", "first line");
        Assert.Contains(fixture.Log.Infos, entry => entry.Message.Contains("Watching", StringComparison.Ordinal));

        var path = Path.Combine(fixture.Temp.Path, ClipboardHistoryStore.FileName);
        var saved = File.ReadAllText(path);
        Assert.Contains("second line", saved, StringComparison.Ordinal);
        Assert.Contains("first line", saved, StringComparison.Ordinal);

        fixture.Module.Dispose();
        fixture.Module.Dispose();
        Assert.Equal(1, fixture.Changes.StopCount);
        Assert.Equal(1, fixture.View.CloseCount);
        Assert.False(fixture.Module.IsActive);
    }

    [Fact]
    public void Non_text_and_empty_clipboard_values_are_ignored()
    {
        using var fixture = new Fixture();
        var history = fixture.EnableAndCapture(null, string.Empty, "kept", "   ");

        AssertTexts(history, "   ", "kept");
        Assert.Empty(fixture.Log.Errors);
    }

    [Fact]
    public void Consecutive_duplicate_text_is_skipped_and_an_older_repeat_is_kept()
    {
        using var fixture = new Fixture();
        var history = fixture.EnableAndCapture("Alpha", "alpha", "alpha", "beta");

        AssertTexts(history, "beta", "alpha", "Alpha");
    }

    [Fact]
    public void Choosing_an_entry_copies_it_back_without_duplicating_the_row()
    {
        using var fixture = new Fixture();
        var history = fixture.EnableAndCapture("one", "two");
        var older = history.Entries.Single(entry => entry.Text == "one");
        var newer = history.Entries.Single(entry => entry.Text == "two");

        Assert.True(history.Copy(older.Id));
        Assert.Equal("one", fixture.Clipboard.Text);
        Assert.Equal(new[] { "one" }, fixture.Clipboard.Writes.ToArray());
        AssertTexts(history, "one", "two");
        Assert.Equal(older.Id, history.Entries[0].Id);

        fixture.Changes.Raise();
        AssertTexts(history, "one", "two");

        Assert.True(history.Copy(newer.Id));
        Assert.Equal("two", fixture.Clipboard.Text);
        fixture.Changes.Raise();
        AssertTexts(history, "two", "one");
        Assert.Equal(newer.Id, history.Entries[0].Id);
        Assert.Equal(older.Id, history.Entries[1].Id);

        var top = history.Entries[0];
        Assert.True(history.Copy(top.Id));
        fixture.Changes.Raise();
        Assert.Equal(2, history.Entries.Count);
        Assert.Equal(top.Id, history.Entries[0].Id);
    }

    [Fact]
    public void Choosing_an_unknown_entry_leaves_the_clipboard_unchanged()
    {
        using var fixture = new Fixture();
        var history = fixture.EnableAndCapture("kept");
        fixture.Clipboard.Writes.Clear();

        Assert.False(history.Copy(Guid.NewGuid()));

        Assert.Empty(fixture.Clipboard.Writes);
        Assert.Equal("kept", fixture.Clipboard.Text);
        AssertTexts(history, "kept");
    }

    [Fact]
    public void Disable_stops_listening_and_a_later_change_is_ignored()
    {
        using var fixture = new Fixture();
        var history = fixture.EnableAndCapture("before");

        fixture.Module.Disable();
        fixture.Clipboard.Text = "after";
        fixture.Changes.Raise();

        Assert.Equal(1, fixture.Changes.StopCount);
        Assert.Equal(1, fixture.View.CloseCount);
        Assert.False(fixture.Module.IsActive);
        AssertTexts(history, "before");
    }

    [Fact]
    public void History_reloads_when_the_module_is_enabled_again()
    {
        using var fixture = new Fixture();
        var multiline = "line1\r\nline2\t\"quoted\"";
        var first = fixture.EnableAndCapture("one", multiline);
        var copied = first.Entries.Single(entry => entry.Text == "one");
        Assert.True(first.Copy(copied.Id));
        var ids = first.Entries.Select(entry => entry.Id).ToArray();
        var texts = first.Entries.Select(entry => entry.Text).ToArray();

        fixture.Module.Dispose();

        using var again = new ClipboardHistoryModule(fixture.Clipboard, fixture.Changes, fixture.View);
        again.Enable(fixture.Context());

        Assert.NotNull(fixture.View.History);
        Assert.Equal(ids, fixture.View.History.Entries.Select(entry => entry.Id).ToArray());
        Assert.Equal(texts, fixture.View.History.Entries.Select(entry => entry.Text).ToArray());
        Assert.Contains(fixture.View.History.Entries, entry => entry.Text == multiline);
    }

    [Fact]
    public void An_unreadable_history_file_does_not_stop_the_module()
    {
        using var fixture = new Fixture();
        var path = Path.Combine(fixture.Temp.Path, ClipboardHistoryStore.FileName);
        Directory.CreateDirectory(fixture.Temp.Path);
        File.WriteAllText(path, "{not json");

        fixture.Enable();

        Assert.True(fixture.Module.IsActive);
        Assert.NotNull(fixture.View.History);
        Assert.Empty(fixture.View.History.Entries);
        Assert.Contains(fixture.Log.Errors, entry => entry.Message.Contains("saved clipboard history", StringComparison.Ordinal));
        var quarantined = Path.Combine(fixture.Temp.Path, ClipboardHistoryStore.UnreadableFileName);
        Assert.Equal("{not json", File.ReadAllText(quarantined));

        fixture.Clipboard.Text = "recovered";
        fixture.Changes.Raise();
        AssertTexts(fixture.View.History, "recovered");
        var reloaded = ClipboardHistoryStore.Load(fixture.Temp.Path, fixture.Clipboard);
        AssertTexts(reloaded, "recovered");
    }

    [Fact]
    public void A_partial_history_file_keeps_the_readable_entries()
    {
        using var fixture = new Fixture();
        var kept = Guid.NewGuid();
        var json = """
            {
              "version": 1,
              "entries": [
                { "id": "KEPT", "text": "kept", "capturedAt": "2026-12-09T00:00:00.0000000+00:00" },
                { "id": "00000000-0000-0000-0000-000000000000", "text": "blank-id" },
                { "text": "" },
                { "note": "not an entry" }
              ]
            }
            """.Replace("KEPT", kept.ToString("D"), StringComparison.Ordinal);
        Directory.CreateDirectory(fixture.Temp.Path);
        File.WriteAllText(Path.Combine(fixture.Temp.Path, ClipboardHistoryStore.FileName), json);

        fixture.Enable();

        Assert.NotNull(fixture.View.History);
        Assert.Equal(2, fixture.View.History.Entries.Count);
        Assert.Equal(kept, fixture.View.History.Entries[0].Id);
        Assert.Equal("kept", fixture.View.History.Entries[0].Text);
        Assert.Equal(new DateTimeOffset(2026, 12, 9, 0, 0, 0, TimeSpan.Zero), fixture.View.History.Entries[0].CapturedAt);
        Assert.Equal("blank-id", fixture.View.History.Entries[1].Text);
        Assert.NotEqual(Guid.Empty, fixture.View.History.Entries[1].Id);
        Assert.Empty(fixture.Log.Errors);
    }

    [Fact]
    public void A_clipboard_read_failure_is_reported_and_listening_continues()
    {
        using var fixture = new Fixture();
        fixture.Enable();
        fixture.Clipboard.ReadError = new InvalidOperationException("clipboard busy");

        fixture.Changes.Raise();

        Assert.NotNull(fixture.View.History);
        Assert.Empty(fixture.View.History.Entries);
        Assert.True(fixture.Module.IsActive);
        Assert.True(fixture.Changes.IsStarted);
        Assert.Contains(fixture.Log.Errors, entry => entry.Message.Contains("Couldn't record the clipboard", StringComparison.Ordinal));

        fixture.Clipboard.ReadError = null;
        fixture.Clipboard.Text = "later";
        fixture.Changes.Raise();
        AssertTexts(fixture.View.History, "later");
    }

    [Fact]
    public void The_host_starts_the_module_only_while_it_is_enabled()
    {
        using var temp = new TempDirectory();
        var clipboard = new FakeClipboard();
        var changes = new FakeClipboardChanges();
        var view = new RecordingHistoryView();
        var registry = new ModuleRegistry();
        registry.Register(new ClipboardHistoryModuleFactory(clipboard, changes, view));
        var (settings, _) = SettingsFactory.Create();
        using var host = new ModuleHost(registry, settings, new ListModuleLog(), temp.Path);
        var controller = new ModuleController(host, settings);

        Assert.Equal(0, changes.StartCount);
        Assert.False(host.GetSnapshots().Single().IsLoaded);

        controller.SetEnabled(ClipboardHistoryModule.ModuleId, true);
        clipboard.Text = "from the host";
        changes.Raise();

        var historyPath = Path.Combine(temp.Path, ClipboardHistoryModule.ModuleId, ClipboardHistoryStore.FileName);
        Assert.Equal(1, changes.StartCount);
        Assert.Equal(1, view.ShowCount);
        Assert.True(host.GetSnapshots().Single().IsActive);
        Assert.Contains("from the host", File.ReadAllText(historyPath), StringComparison.Ordinal);

        controller.SetEnabled(ClipboardHistoryModule.ModuleId, false);
        Assert.Equal(1, changes.StopCount);
        Assert.Equal(1, view.CloseCount);
        Assert.False(host.GetSnapshots().Single().IsLoaded);
    }

    [Fact]
    public void A_failed_clipboard_write_does_not_leave_the_entry_moved()
    {
        using var fixture = new Fixture();
        var history = fixture.EnableAndCapture("one", "two");
        var older = history.Entries.Single(entry => entry.Text == "one");
        fixture.Clipboard.WriteError = new InvalidOperationException("clipboard busy");

        var error = Assert.Throws<InvalidOperationException>(() => history.Copy(older.Id));

        Assert.Equal("clipboard busy", error.Message);
        AssertTexts(history, "two", "one");
        Assert.Equal("two", fixture.Clipboard.Text);
    }

    [Fact]
    public void Pause_ignores_new_copies_until_recording_resumes()
    {
        using var fixture = new Fixture();
        fixture.Settings.SetBoolean(ClipboardHistoryModule.ModuleId, ClipboardHistoryModule.PausedSetting, true);
        var history = fixture.EnableAndCapture("ignored");

        Assert.Empty(history.Entries);
        Assert.True(fixture.Module.IsActive);
        Assert.True(fixture.Changes.IsStarted);
        Assert.Contains(fixture.Log.Infos, entry => entry.Message.Contains("paused", StringComparison.Ordinal));

        fixture.Settings.SetBoolean(ClipboardHistoryModule.ModuleId, ClipboardHistoryModule.PausedSetting, false);
        fixture.Module.OnSettingsChanged();
        fixture.Clipboard.Text = "kept";
        fixture.Changes.Raise();
        AssertTexts(history, "kept");

        fixture.Settings.SetBoolean(ClipboardHistoryModule.ModuleId, ClipboardHistoryModule.PausedSetting, true);
        fixture.Module.OnSettingsChanged();
        fixture.Clipboard.Text = "while paused";
        fixture.Changes.Raise();
        AssertTexts(history, "kept");

        var saved = File.ReadAllText(Path.Combine(fixture.Temp.Path, ClipboardHistoryStore.FileName));
        Assert.Contains("kept", saved, StringComparison.Ordinal);
        Assert.DoesNotContain("while paused", saved, StringComparison.Ordinal);
        Assert.DoesNotContain("ignored", saved, StringComparison.Ordinal);
    }

    [Fact]
    public void Maximum_entry_count_drops_the_oldest_entries()
    {
        using var fixture = new Fixture();
        fixture.Settings.SetInteger(
            ClipboardHistoryModule.ModuleId,
            ClipboardHistoryModule.MaxEntriesSetting,
            2);
        var history = fixture.EnableAndCapture("one", "two");
        var newest = history.Entries[0];
        var older = history.Entries[1];
        AssertTexts(history, "two", "one");

        fixture.Clipboard.Text = "three";
        fixture.Changes.Raise();
        AssertTexts(history, "three", "two");
        Assert.Equal(newest.Id, history.Entries[1].Id);
        Assert.DoesNotContain(history.Entries, entry => entry.Id == older.Id);

        fixture.Clipboard.Text = "three";
        fixture.Changes.Raise();
        Assert.Equal(2, history.Entries.Count);

        fixture.Settings.SetInteger(
            ClipboardHistoryModule.ModuleId,
            ClipboardHistoryModule.MaxEntriesSetting,
            1);
        fixture.Module.OnSettingsChanged();
        AssertTexts(history, "three");

        var reloaded = ClipboardHistoryStore.Load(fixture.Temp.Path, fixture.Clipboard);
        AssertTexts(reloaded, "three");
    }

    [Fact]
    public void An_out_of_range_maximum_uses_the_default_and_still_drops_the_oldest()
    {
        using var fixture = new Fixture();
        fixture.Settings.SetInteger(
            ClipboardHistoryModule.ModuleId,
            ClipboardHistoryModule.MaxEntriesSetting,
            ClipboardHistoryModule.MinimumMaxEntries - 1);

        var count = ClipboardHistoryModule.DefaultMaxEntries + 1;
        var values = new string[count];
        for (var index = 0; index < count; index++)
        {
            values[index] = "item-" + index.ToString(CultureInfo.InvariantCulture);
        }

        var history = fixture.EnableAndCapture(values);
        Assert.Equal(ClipboardHistoryModule.DefaultMaxEntries, history.Entries.Count);
        Assert.Equal(values[^1], history.Entries[0].Text);
        Assert.Equal(values[1], history.Entries[^1].Text);

        fixture.Settings.SetInteger(
            ClipboardHistoryModule.ModuleId,
            ClipboardHistoryModule.MaxEntriesSetting,
            ClipboardHistoryModule.MaximumMaxEntries + 1);
        fixture.Module.OnSettingsChanged();
        fixture.Clipboard.Text = "overflow";
        fixture.Changes.Raise();

        Assert.Equal(ClipboardHistoryModule.DefaultMaxEntries, history.Entries.Count);
        Assert.Equal("overflow", history.Entries[0].Text);
        Assert.Equal(values[2], history.Entries[^1].Text);
        Assert.DoesNotContain(history.Entries, entry => entry.Text == values[1]);
    }

    [Fact]
    public void Clear_removes_the_saved_history_and_recording_can_continue()
    {
        using var fixture = new Fixture();
        var history = fixture.EnableAndCapture("one", "two");

        Assert.False(fixture.Module.TryRunAction("notAnAction"));
        AssertTexts(history, "two", "one");

        Assert.True(fixture.Module.TryRunAction(ClipboardHistoryModule.ClearAction));
        Assert.Empty(history.Entries);
        Assert.Contains(
            fixture.Log.Infos,
            entry => entry.Message.Contains("cleared", StringComparison.Ordinal));

        var path = Path.Combine(fixture.Temp.Path, ClipboardHistoryStore.FileName);
        var saved = File.ReadAllText(path);
        Assert.DoesNotContain("one", saved, StringComparison.Ordinal);
        Assert.DoesNotContain("two", saved, StringComparison.Ordinal);
        Assert.Empty(ClipboardHistoryStore.Load(fixture.Temp.Path, fixture.Clipboard).Entries);

        fixture.Clipboard.Text = "after";
        fixture.Changes.Raise();
        AssertTexts(history, "after");
    }

    [Fact]
    public void The_controller_applies_pause_maximum_and_clear()
    {
        using var temp = new TempDirectory();
        var clipboard = new FakeClipboard();
        var changes = new FakeClipboardChanges();
        var view = new RecordingHistoryView();
        var registry = new ModuleRegistry();
        registry.Register(new ClipboardHistoryModuleFactory(clipboard, changes, view));
        var (settings, _) = SettingsFactory.Create();
        var log = new ListModuleLog();
        using var host = new ModuleHost(registry, settings, log, temp.Path);
        var controller = new ModuleController(host, settings);
        var moduleDirectory = Path.Combine(temp.Path, ClipboardHistoryModule.ModuleId);

        Assert.False(controller.RunAction("keep-awake", ClipboardHistoryModule.ClearAction));

        controller.SetEnabled(ClipboardHistoryModule.ModuleId, true);
        clipboard.Text = "one";
        changes.Raise();
        clipboard.Text = "two";
        changes.Raise();
        clipboard.Text = "three";
        changes.Raise();

        var history = view.History ?? throw new InvalidOperationException("The history window was not given a list.");
        AssertTexts(history, "three", "two", "one");

        controller.SetInteger(ClipboardHistoryModule.ModuleId, ClipboardHistoryModule.MaxEntriesSetting, 2);
        AssertTexts(history, "three", "two");
        Assert.Equal(2, settings.GetInteger(ClipboardHistoryModule.ModuleId, ClipboardHistoryModule.MaxEntriesSetting, 0));

        Assert.False(controller.RunAction(ClipboardHistoryModule.ModuleId, "notAnAction"));
        controller.SetBoolean(ClipboardHistoryModule.ModuleId, ClipboardHistoryModule.PausedSetting, true);
        clipboard.Text = "paused-copy";
        changes.Raise();
        AssertTexts(history, "three", "two");

        Assert.True(controller.RunAction(ClipboardHistoryModule.ModuleId, ClipboardHistoryModule.ClearAction));
        Assert.Empty(history.Entries);
        Assert.Empty(ClipboardHistoryStore.Load(moduleDirectory, clipboard).Entries);

        controller.SetEnabled(ClipboardHistoryModule.ModuleId, false);
        Assert.False(controller.RunAction(ClipboardHistoryModule.ModuleId, "notAnAction"));

        controller.SetBoolean(ClipboardHistoryModule.ModuleId, ClipboardHistoryModule.PausedSetting, false);
        controller.SetEnabled(ClipboardHistoryModule.ModuleId, true);
        clipboard.Text = "stored";
        changes.Raise();
        controller.SetEnabled(ClipboardHistoryModule.ModuleId, false);

        var historyPath = Path.Combine(moduleDirectory, ClipboardHistoryStore.FileName);
        Assert.Contains("stored", File.ReadAllText(historyPath), StringComparison.Ordinal);
        Assert.True(controller.RunAction(ClipboardHistoryModule.ModuleId, ClipboardHistoryModule.ClearAction));
        Assert.Empty(ClipboardHistoryStore.Load(moduleDirectory, clipboard).Entries);
        Assert.DoesNotContain("stored", File.ReadAllText(historyPath), StringComparison.Ordinal);
        Assert.Contains(log.Infos, entry => entry.Message.Contains("cleared", StringComparison.Ordinal));
        Assert.Contains(log.Infos, entry => entry.Message.Contains("paused", StringComparison.Ordinal));
    }

    private static void AssertTexts(ClipboardHistoryStore history, params string[] newestFirst)
    {
        Assert.Equal(newestFirst, history.Entries.Select(entry => entry.Text).ToArray());
    }

    private sealed class Fixture : IDisposable
    {
        private readonly ISettingsService _settings;

        public Fixture()
        {
            Temp = new TempDirectory();
            Clipboard = new FakeClipboard();
            Changes = new FakeClipboardChanges();
            View = new RecordingHistoryView();
            Log = new ListModuleLog();
            (_settings, _) = SettingsFactory.Create();
            Module = new ClipboardHistoryModule(Clipboard, Changes, View);
        }

        public TempDirectory Temp { get; }

        public FakeClipboard Clipboard { get; }

        public FakeClipboardChanges Changes { get; }

        public RecordingHistoryView View { get; }

        public ListModuleLog Log { get; }

        public ISettingsService Settings => _settings;

        public ClipboardHistoryModule Module { get; }

        public void Enable() => Module.Enable(Context());

        public ModuleContext Context()
            => new(ClipboardHistoryModule.ModuleId, _settings, Log, Temp.Path);

        public ClipboardHistoryStore EnableAndCapture(params string?[] values)
        {
            Enable();
            foreach (var value in values)
            {
                Clipboard.Text = value;
                Changes.Raise();
            }

            var history = View.History ?? throw new InvalidOperationException("The history window was not given a list.");
            return history;
        }

        public void Dispose()
        {
            Module.Dispose();
            Temp.Dispose();
        }
    }

    private sealed class FakeClipboard : IClipboard
    {
        public string? Text { get; set; }

        public List<string> Writes { get; } = new();

        public Exception? ReadError { get; set; }

        public Exception? WriteError { get; set; }

        public string? ReadText()
        {
            if (ReadError is not null)
            {
                throw ReadError;
            }

            return Text;
        }

        public void WriteText(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            if (WriteError is not null)
            {
                throw WriteError;
            }

            Writes.Add(text);
            Text = text;
        }
    }

    private sealed class FakeClipboardChanges : IClipboardChangeSource
    {
        public int StartCount { get; private set; }

        public int StopCount { get; private set; }

        public bool IsStarted { get; private set; }

        public event EventHandler? Changed;

        public void Start()
        {
            StartCount++;
            IsStarted = true;
        }

        public void StopListening()
        {
            StopCount++;
            IsStarted = false;
        }

        public void Raise() => Changed?.Invoke(this, EventArgs.Empty);
    }

    private sealed class RecordingHistoryView : IClipboardHistoryView
    {
        public ClipboardHistoryStore? History { get; private set; }

        public int ShowCount { get; private set; }

        public int CloseCount { get; private set; }

        public void Show(ClipboardHistoryStore history)
        {
            ArgumentNullException.ThrowIfNull(history);
            History = history;
            ShowCount++;
        }

        public void Close() => CloseCount++;
    }
}
