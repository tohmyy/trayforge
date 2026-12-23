using System.Text.Json;
using Trayforge.Core.Modules;
using Trayforge.Core.Tests.Support;
using Trayforge.Modules.FileShelf;

namespace Trayforge.Core.Tests;

public class FileShelfTests
{
    [Fact]
    public void Add_persists_a_path_as_json()
    {
        using var temp = new TempDirectory();
        var store = FileShelfStore.Load(temp.Path);
        var file = Path.Combine(temp.Path, "notes.txt");
        File.WriteAllText(file, "hello");

        var created = store.Add("  " + file + "  ");

        Assert.Equal(file, created.Path);
        Assert.Equal(new[] { file }, Paths(store));
        Assert.Empty(Directory.GetFiles(temp.Path, "*.tmp"));

        var path = Path.Combine(temp.Path, FileShelfStore.FileName);
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        Assert.Equal(1, document.RootElement.GetProperty("version").GetInt32());

        var loaded = FileShelfStore.Load(temp.Path);
        var entry = Assert.Single(loaded.Entries);
        Assert.Equal(created.Id, entry.Id);
        Assert.Equal(file, entry.Path);
        Assert.Null(loaded.LoadProblem);
    }

    [Fact]
    public void Add_keeps_a_missing_path_on_the_shelf()
    {
        using var temp = new TempDirectory();
        var store = FileShelfStore.Load(temp.Path);
        var missing = Path.Combine(temp.Path, "gone.txt");

        var created = store.Add(missing);

        Assert.False(File.Exists(missing));
        Assert.Equal(created.Id, Assert.Single(store.Entries).Id);
        Assert.Equal(missing, store.Entries[0].Path);

        var loaded = FileShelfStore.Load(temp.Path);
        Assert.Equal(missing, Assert.Single(loaded.Entries).Path);
        Assert.Equal(created.Id, loaded.Entries[0].Id);
    }

    [Fact]
    public void Add_rejects_a_blank_path_and_keeps_a_duplicate_in_place()
    {
        using var temp = new TempDirectory();
        var store = FileShelfStore.Load(temp.Path);
        var first = store.Add(Path.Combine(temp.Path, "one.txt"));
        store.Add(Path.Combine(temp.Path, "two.txt"));

        Assert.Throws<ArgumentException>(() => store.Add("  "));
        var again = store.Add(first.Path.ToUpperInvariant());

        Assert.Equal(first.Id, again.Id);
        Assert.Equal(new[] { first.Path, Path.Combine(temp.Path, "two.txt") }, Paths(store));
    }

    [Fact]
    public void Reorder_moves_an_entry_and_persists_the_new_order()
    {
        using var temp = new TempDirectory();
        var store = FileShelfStore.Load(temp.Path);
        var first = store.Add(Path.Combine(temp.Path, "a.txt"));
        var second = store.Add(Path.Combine(temp.Path, "b.txt"));
        var third = store.Add(Path.Combine(temp.Path, "c.txt"));

        Assert.True(store.Move(third.Id, 0));
        Assert.Equal(new[] { third.Path, first.Path, second.Path }, Paths(store));
        Assert.True(store.Move(first.Id, 2));
        Assert.Equal(new[] { third.Path, second.Path, first.Path }, Paths(store));
        Assert.True(store.Move(second.Id, 1));
        Assert.False(store.Move(Guid.NewGuid(), 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => store.Move(first.Id, 3));

        var loaded = FileShelfStore.Load(temp.Path);
        Assert.Equal(new[] { third.Id, second.Id, first.Id }, Ids(loaded));
        Assert.Equal(new[] { third.Path, second.Path, first.Path }, Paths(loaded));
    }

    [Fact]
    public void Reload_reads_entries_saved_on_disk()
    {
        using var temp = new TempDirectory();
        var store = FileShelfStore.Load(temp.Path);
        var first = store.Add(Path.Combine(temp.Path, "one.txt"));
        var missing = Path.Combine(temp.Path, "missing.txt");

        var other = FileShelfStore.Load(temp.Path);
        Assert.Equal(first.Id, Assert.Single(other.Entries).Id);
        other.Add(missing);
        other.Add(Path.Combine(temp.Path, "three.txt"));
        Assert.True(other.Move(other.Entries[2].Id, 0));

        store.Reload();

        Assert.Equal(new[] { Path.Combine(temp.Path, "three.txt"), first.Path, missing }, Paths(store));
        Assert.Equal(first.Id, store.Entries[1].Id);
        Assert.False(File.Exists(missing));
        Assert.Null(store.LoadProblem);
    }

    [Fact]
    public void Missing_file_loads_an_empty_list()
    {
        using var temp = new TempDirectory();
        var missing = Path.Combine(temp.Path, "not-created");
        var store = FileShelfStore.Load(missing);

        Assert.Empty(store.Entries);
        Assert.Null(store.LoadProblem);
        Assert.False(Directory.Exists(missing));
        Assert.False(File.Exists(Path.Combine(missing, FileShelfStore.FileName)));
    }

    [Fact]
    public void Corrupt_file_loads_an_empty_list_without_throwing()
    {
        using var temp = new TempDirectory();
        var path = Path.Combine(temp.Path, FileShelfStore.FileName);
        File.WriteAllText(path, "{not json");

        var store = FileShelfStore.Load(temp.Path);

        Assert.Empty(store.Entries);
        Assert.NotNull(store.LoadProblem);
        Assert.Contains("kept aside", store.LoadProblem, StringComparison.Ordinal);
        Assert.False(File.Exists(path));
        var quarantined = Path.Combine(temp.Path, FileShelfStore.UnreadableFileName);
        Assert.Equal("{not json", File.ReadAllText(quarantined));

        var created = store.Add(Path.Combine(temp.Path, "recovered.txt"));
        var loaded = FileShelfStore.Load(temp.Path);
        var entry = Assert.Single(loaded.Entries);
        Assert.Equal(created.Id, entry.Id);
        Assert.Equal(created.Path, entry.Path);
        Assert.Equal("{not json", File.ReadAllText(quarantined));
    }

    [Fact]
    public void A_partial_file_keeps_the_readable_paths()
    {
        using var temp = new TempDirectory();
        var kept = Guid.NewGuid();
        var json = """
            {
              "version": 1,
              "entries": [
                { "path": "" },
                { "id": "PLACEHOLDER", "path": "C:\\kept.txt" },
                { "id": "PLACEHOLDER", "path": "C:\\duplicate.txt" },
                "nope"
              ]
            }
            """;
        json = json.Replace("PLACEHOLDER", kept.ToString("D"), StringComparison.Ordinal);
        File.WriteAllText(Path.Combine(temp.Path, FileShelfStore.FileName), json);

        var store = FileShelfStore.Load(temp.Path);

        var entry = Assert.Single(store.Entries);
        Assert.Equal(kept, entry.Id);
        Assert.Equal(@"C:\kept.txt", entry.Path);
        Assert.Null(store.LoadProblem);
    }

    [Fact]
    public void Factory_metadata_matches_the_module()
    {
        using var temp = new TempDirectory();
        var factory = new FileShelfModuleFactory(FileShelfStore.Load(temp.Path), new RecordingShelfView());

        using var module = factory.Create();

        Assert.Equal(FileShelfModule.ModuleId, factory.Id);
        Assert.Equal("file-shelf", module.Id);
        Assert.Equal("File shelf", module.Name);
        Assert.Equal(factory.Name, module.Name);
        Assert.Equal(factory.Description, module.Description);
        Assert.Equal("File shelf", factory.SettingsSection.Title);
        Assert.Empty(factory.SettingsSection.Fields);
        Assert.Empty(factory.SettingsSection.Actions);
    }

    [Fact]
    public void Enable_shows_the_shelf_and_disable_leaves_the_file()
    {
        using var temp = new TempDirectory();
        var created = FileShelfStore.Load(temp.Path).Add(Path.Combine(temp.Path, "keep.txt"));
        var store = FileShelfStore.Load(temp.Path);
        var view = new RecordingShelfView();
        var (settings, _) = SettingsFactory.Create();
        var log = new ListModuleLog();
        using var module = new FileShelfModule(store, view);

        module.Enable(new ModuleContext(FileShelfModule.ModuleId, settings, log, temp.Path));

        Assert.True(module.IsActive);
        Assert.Equal(1, view.ShowCount);
        Assert.Same(store, view.Shelf);
        Assert.Equal(created.Id, Assert.Single(store.Entries).Id);
        Assert.Contains(log.Infos, entry => entry.Message.Contains("file shelf", StringComparison.OrdinalIgnoreCase));
        Assert.Empty(log.Errors);

        module.Disable();
        module.Disable();

        Assert.False(module.IsActive);
        Assert.Equal(1, view.CloseCount);
        var loaded = FileShelfStore.Load(temp.Path);
        Assert.Equal(created.Path, Assert.Single(loaded.Entries).Path);
        Assert.Equal(created.Id, loaded.Entries[0].Id);
    }

    [Fact]
    public void Enable_keeps_running_when_the_shelf_file_is_corrupt()
    {
        using var temp = new TempDirectory();
        var store = FileShelfStore.Load(temp.Path);
        File.WriteAllText(Path.Combine(temp.Path, FileShelfStore.FileName), "{not json");
        var view = new RecordingShelfView();
        var (settings, _) = SettingsFactory.Create();
        var log = new ListModuleLog();
        using var module = new FileShelfModule(store, view);

        module.Enable(new ModuleContext(FileShelfModule.ModuleId, settings, log, temp.Path));

        Assert.True(module.IsActive);
        Assert.Empty(store.Entries);
        Assert.Equal(1, view.ShowCount);
        Assert.Contains(log.Errors, entry => entry.Message.Contains("kept aside", StringComparison.Ordinal));
        Assert.Equal(
            "{not json",
            File.ReadAllText(Path.Combine(temp.Path, FileShelfStore.UnreadableFileName)));
    }

    private static string[] Paths(FileShelfStore store)
        => store.Entries.Select(entry => entry.Path).ToArray();

    private static Guid[] Ids(FileShelfStore store)
        => store.Entries.Select(entry => entry.Id).ToArray();

    private sealed class RecordingShelfView : IFileShelfView
    {
        public FileShelfStore? Shelf { get; private set; }

        public int ShowCount { get; private set; }

        public int CloseCount { get; private set; }

        public void Show(FileShelfStore shelf)
        {
            ArgumentNullException.ThrowIfNull(shelf);
            Shelf = shelf;
            ShowCount++;
        }

        public void Close() => CloseCount++;
    }
}
