using System.Text.Json;
using Trayforge.Core.Modules;
using Trayforge.Core.Tests.Support;
using Trayforge.Modules.WindowLayouts;

namespace Trayforge.Core.Tests;

public class WindowLayoutsTests
{
    [Fact]
    public void Factory_metadata_matches_the_module()
    {
        using var temp = new TempDirectory();
        var store = WindowLayoutStore.Load(temp.Path);
        var commands = CreateCommands(store);
        var factory = new WindowLayoutsModuleFactory(commands, store);

        using var module = factory.Create();

        Assert.Equal(WindowLayoutsModule.ModuleId, factory.Id);
        Assert.Equal("window-layouts", module.Id);
        Assert.Equal(factory.Name, module.Name);
        Assert.Equal(factory.Description, module.Description);
        Assert.Equal("Window layouts", factory.SettingsSection.Title);
        Assert.Empty(factory.SettingsSection.Fields);
        Assert.Empty(factory.SettingsSection.Actions);
    }

    [Fact]
    public void Document_records_bounds_and_process_name_from_a_fake_window_list()
    {
        var windows = new[]
        {
            new TopLevelWindow("notepad", Left: 40, Top: 60, Width: 800, Height: 600, Minimized: false),
            new TopLevelWindow("chrome", Left: -1920, Top: 0, Width: 1280, Height: 800, Minimized: false)
        };

        var layout = WindowLayoutDocument.Capture("  Desk  ", windows);

        Assert.Equal("Desk", layout.Name);
        Assert.Equal(2, layout.Windows.Count);
        Assert.Equal("notepad", layout.Windows[0].ProcessName);
        Assert.Equal(40, layout.Windows[0].Left);
        Assert.Equal(60, layout.Windows[0].Top);
        Assert.Equal(800, layout.Windows[0].Width);
        Assert.Equal(600, layout.Windows[0].Height);
        Assert.False(layout.Windows[0].Minimized);
        Assert.Equal("chrome", layout.Windows[1].ProcessName);
        Assert.Equal(-1920, layout.Windows[1].Left);
        Assert.Equal(0, layout.Windows[1].Top);
        Assert.Equal(1280, layout.Windows[1].Width);
        Assert.Equal(800, layout.Windows[1].Height);
        Assert.False(layout.Windows[1].Minimized);
    }

    [Fact]
    public void Document_stores_a_minimized_window_and_marks_it_minimized()
    {
        var windows = new[]
        {
            new TopLevelWindow("notepad", Left: 40, Top: 60, Width: 800, Height: 600, Minimized: false),
            new TopLevelWindow("calc", Left: 120, Top: 80, Width: 320, Height: 480, Minimized: true)
        };

        var layout = WindowLayoutDocument.Capture("Desk", windows);

        Assert.Equal(2, layout.Windows.Count);
        var minimized = layout.Windows[1];
        Assert.Equal("calc", minimized.ProcessName);
        Assert.Equal(120, minimized.Left);
        Assert.Equal(80, minimized.Top);
        Assert.Equal(320, minimized.Width);
        Assert.Equal(480, minimized.Height);
        Assert.True(minimized.Minimized);
        Assert.False(layout.Windows[0].Minimized);
    }

    [Fact]
    public void Document_skips_a_window_with_a_blank_process_name()
    {
        var windows = new[]
        {
            new TopLevelWindow("  ", Left: 0, Top: 0, Width: 100, Height: 100, Minimized: false),
            new TopLevelWindow("notepad", Left: 10, Top: 20, Width: 300, Height: 200, Minimized: false)
        };

        var layout = WindowLayoutDocument.Capture("Desk", windows);

        var saved = Assert.Single(layout.Windows);
        Assert.Equal("notepad", saved.ProcessName);
    }

    [Fact]
    public void Document_rejects_a_blank_name()
    {
        var windows = new[]
        {
            new TopLevelWindow("notepad", Left: 10, Top: 20, Width: 300, Height: 200, Minimized: false)
        };

        Assert.Throws<ArgumentException>(() => WindowLayoutDocument.Capture("  ", windows));
        Assert.Throws<ArgumentException>(() => WindowLayoutDocument.Capture("Desk\nlayout", windows));
    }

    [Fact]
    public void Save_writes_the_named_layout_as_json_including_a_minimized_window()
    {
        using var temp = new TempDirectory();
        var enumerator = new FakeWindowEnumerator();
        enumerator.Add(new TopLevelWindow("notepad", Left: 40, Top: 60, Width: 800, Height: 600, Minimized: false));
        enumerator.Add(new TopLevelWindow("calc", Left: 120, Top: 80, Width: 320, Height: 480, Minimized: true));
        var prompt = new FakeLayoutNamePrompt { Name = "  Desk  " };
        var store = WindowLayoutStore.Load(temp.Path);
        var commands = CreateCommands(store, enumerator, prompt);
        using var module = Enable(commands, store, temp.Path);

        var savedName = commands.SaveLayout();

        Assert.Equal("Desk", savedName);
        Assert.Equal(1, enumerator.ListCount);
        Assert.Equal(1, prompt.AskCount);
        Assert.Empty(Directory.GetFiles(temp.Path, "*.tmp"));

        var path = Path.Combine(temp.Path, WindowLayoutStore.FileName);
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        Assert.Equal(1, document.RootElement.GetProperty("version").GetInt32());
        var layouts = document.RootElement.GetProperty("layouts");
        Assert.Equal(1, layouts.GetArrayLength());
        Assert.Equal("Desk", layouts[0].GetProperty("name").GetString());
        var windows = layouts[0].GetProperty("windows");
        Assert.Equal(2, windows.GetArrayLength());
        Assert.Equal("notepad", windows[0].GetProperty("processName").GetString());
        Assert.Equal(40, windows[0].GetProperty("left").GetInt32());
        Assert.Equal(60, windows[0].GetProperty("top").GetInt32());
        Assert.Equal(800, windows[0].GetProperty("width").GetInt32());
        Assert.Equal(600, windows[0].GetProperty("height").GetInt32());
        Assert.False(windows[0].GetProperty("minimized").GetBoolean());
        Assert.Equal("calc", windows[1].GetProperty("processName").GetString());
        Assert.Equal(120, windows[1].GetProperty("left").GetInt32());
        Assert.Equal(80, windows[1].GetProperty("top").GetInt32());
        Assert.Equal(320, windows[1].GetProperty("width").GetInt32());
        Assert.Equal(480, windows[1].GetProperty("height").GetInt32());
        Assert.True(windows[1].GetProperty("minimized").GetBoolean());

        var loaded = WindowLayoutStore.Load(temp.Path);
        var layout = Assert.Single(loaded.Layouts);
        Assert.Equal("Desk", layout.Name);
        Assert.Equal(2, layout.Windows.Count);
        Assert.True(layout.Windows[1].Minimized);
        Assert.Equal("calc", layout.Windows[1].ProcessName);
        Assert.Null(loaded.LoadProblem);
    }

    [Fact]
    public void Cancelled_or_blank_name_writes_nothing()
    {
        using var temp = new TempDirectory();
        var enumerator = new FakeWindowEnumerator();
        enumerator.Add(new TopLevelWindow("notepad", Left: 40, Top: 60, Width: 800, Height: 600, Minimized: false));
        var prompt = new FakeLayoutNamePrompt { Name = null };
        var store = WindowLayoutStore.Load(temp.Path);
        var commands = CreateCommands(store, enumerator, prompt);
        using var module = Enable(commands, store, temp.Path);

        Assert.Null(commands.SaveLayout());
        Assert.Equal(0, enumerator.ListCount);
        Assert.Empty(store.Layouts);
        Assert.False(File.Exists(Path.Combine(temp.Path, WindowLayoutStore.FileName)));

        prompt.Name = "   ";
        Assert.Null(commands.SaveLayout());
        Assert.Equal(0, enumerator.ListCount);
        Assert.Empty(store.Layouts);
        Assert.False(File.Exists(Path.Combine(temp.Path, WindowLayoutStore.FileName)));
    }

    [Fact]
    public void Saving_a_second_layout_keeps_the_first()
    {
        using var temp = new TempDirectory();
        var enumerator = new FakeWindowEnumerator();
        enumerator.Add(new TopLevelWindow("notepad", Left: 40, Top: 60, Width: 800, Height: 600, Minimized: false));
        var prompt = new FakeLayoutNamePrompt { Name = "Desk" };
        var store = WindowLayoutStore.Load(temp.Path);
        var commands = CreateCommands(store, enumerator, prompt);
        using var module = Enable(commands, store, temp.Path);

        Assert.Equal("Desk", commands.SaveLayout());

        prompt.Name = "Laptop";
        enumerator.Clear();
        enumerator.Add(new TopLevelWindow("chrome", Left: 0, Top: 0, Width: 1280, Height: 720, Minimized: false));
        Assert.Equal("Laptop", commands.SaveLayout());

        var loaded = WindowLayoutStore.Load(temp.Path);
        Assert.Equal(new[] { "Desk", "Laptop" }, loaded.Layouts.Select(layout => layout.Name).ToArray());
        Assert.Equal("notepad", Assert.Single(loaded.Layouts[0].Windows).ProcessName);
        Assert.Equal("chrome", Assert.Single(loaded.Layouts[1].Windows).ProcessName);
    }

    [Fact]
    public void Saving_the_same_name_replaces_that_layout()
    {
        using var temp = new TempDirectory();
        var enumerator = new FakeWindowEnumerator();
        enumerator.Add(new TopLevelWindow("notepad", Left: 40, Top: 60, Width: 800, Height: 600, Minimized: false));
        var prompt = new FakeLayoutNamePrompt { Name = "Desk" };
        var store = WindowLayoutStore.Load(temp.Path);
        var commands = CreateCommands(store, enumerator, prompt);
        using var module = Enable(commands, store, temp.Path);
        commands.SaveLayout();

        prompt.Name = "desk";
        enumerator.Clear();
        enumerator.Add(new TopLevelWindow("calc", Left: 8, Top: 8, Width: 320, Height: 480, Minimized: true));
        Assert.Equal("desk", commands.SaveLayout());

        var loaded = WindowLayoutStore.Load(temp.Path);
        var layout = Assert.Single(loaded.Layouts);
        Assert.Equal("desk", layout.Name);
        var window = Assert.Single(layout.Windows);
        Assert.Equal("calc", window.ProcessName);
        Assert.True(window.Minimized);
    }

    [Fact]
    public void Tray_command_saves_only_while_the_module_is_enabled()
    {
        using var temp = new TempDirectory();
        var enumerator = new FakeWindowEnumerator();
        enumerator.Add(new TopLevelWindow("notepad", Left: 40, Top: 60, Width: 800, Height: 600, Minimized: false));
        var prompt = new FakeLayoutNamePrompt { Name = "Desk" };
        var store = WindowLayoutStore.Load(temp.Path);
        var commands = CreateCommands(store, enumerator, prompt);
        using var module = new WindowLayoutsModule(commands, store);
        var (settings, _) = SettingsFactory.Create();
        var log = new ListModuleLog();
        var context = new ModuleContext(WindowLayoutsModule.ModuleId, settings, log, temp.Path);

        Assert.False(commands.IsAvailable);
        Assert.Null(commands.SaveLayout());
        Assert.Equal(0, prompt.AskCount);
        Assert.Empty(store.Layouts);

        module.Enable(context);

        Assert.True(commands.IsAvailable);
        Assert.True(module.IsActive);
        Assert.Contains(log.Infos, entry => entry.Message.Contains("tray menu", StringComparison.Ordinal));
        Assert.Equal("Desk", commands.SaveLayout());
        Assert.Equal("Desk", Assert.Single(store.Layouts).Name);

        module.Disable();

        Assert.False(commands.IsAvailable);
        Assert.False(module.IsActive);
        prompt.Name = "Laptop";
        Assert.Null(commands.SaveLayout());
        Assert.Equal("Desk", Assert.Single(WindowLayoutStore.Load(temp.Path).Layouts).Name);
    }

    [Fact]
    public void Restore_moves_every_window_when_every_process_name_matches()
    {
        var layout = new WindowLayout(
            "Desk",
            new[]
            {
                new SavedWindow("notepad", Left: 40, Top: 60, Width: 800, Height: 600, Minimized: false),
                new SavedWindow("chrome", Left: -1920, Top: 0, Width: 1280, Height: 800, Minimized: false)
            });
        var running = new[]
        {
            new TopLevelWindow("notepad", Left: 10, Top: 10, Width: 400, Height: 300, Minimized: false, Handle: 11),
            new TopLevelWindow("chrome", Left: 20, Top: 20, Width: 640, Height: 480, Minimized: false, Handle: 22)
        };
        var mover = new FakeWindowMover();

        var result = WindowLayoutRestore.Apply(layout, running, mover);

        Assert.Equal("Desk", result.LayoutName);
        Assert.Equal(2, result.Restored);
        Assert.Equal(0, result.Skipped);
        Assert.Equal(2, mover.Moves.Count);
        Assert.Equal(11, mover.Moves[0].Window.Handle);
        Assert.Equal("notepad", mover.Moves[0].Target.ProcessName);
        Assert.Equal(40, mover.Moves[0].Target.Left);
        Assert.Equal(60, mover.Moves[0].Target.Top);
        Assert.Equal(800, mover.Moves[0].Target.Width);
        Assert.Equal(600, mover.Moves[0].Target.Height);
        Assert.False(mover.Moves[0].Target.Minimized);
        Assert.Equal(22, mover.Moves[1].Window.Handle);
        Assert.Equal("chrome", mover.Moves[1].Target.ProcessName);
        Assert.Equal(-1920, mover.Moves[1].Target.Left);
        Assert.Equal(0, mover.Moves[1].Target.Top);
        Assert.Equal(1280, mover.Moves[1].Target.Width);
        Assert.Equal(800, mover.Moves[1].Target.Height);
        Assert.Contains("Skipped 0", result.Report, StringComparison.Ordinal);
    }

    [Fact]
    public void Restore_skips_process_names_that_are_not_running_and_reports_the_count()
    {
        var layout = new WindowLayout(
            "Desk",
            new[]
            {
                new SavedWindow("notepad", Left: 40, Top: 60, Width: 800, Height: 600, Minimized: false),
                new SavedWindow("calc", Left: 120, Top: 80, Width: 320, Height: 480, Minimized: true),
                new SavedWindow("chrome", Left: 0, Top: 0, Width: 1280, Height: 720, Minimized: false)
            });
        var running = new[]
        {
            new TopLevelWindow("notepad", Left: 8, Top: 8, Width: 400, Height: 300, Minimized: false, Handle: 11),
            new TopLevelWindow("explorer", Left: 0, Top: 0, Width: 200, Height: 200, Minimized: false, Handle: 33)
        };
        var mover = new FakeWindowMover();

        var result = WindowLayoutRestore.Apply(layout, running, mover);

        Assert.Equal(1, result.Restored);
        Assert.Equal(2, result.Skipped);
        var move = Assert.Single(mover.Moves);
        Assert.Equal(11, move.Window.Handle);
        Assert.Equal("notepad", move.Target.ProcessName);
        Assert.Equal(40, move.Target.Left);
        Assert.Equal(60, move.Target.Top);
        Assert.Contains("Skipped 2", result.Report, StringComparison.Ordinal);
        Assert.DoesNotContain(mover.Moves, item => item.Target.ProcessName is "calc" or "chrome");
    }

    [Fact]
    public void Unreadable_layout_file_is_kept_aside()
    {
        using var temp = new TempDirectory();
        File.WriteAllText(Path.Combine(temp.Path, WindowLayoutStore.FileName), "{not json");

        var store = WindowLayoutStore.Load(temp.Path);

        Assert.Empty(store.Layouts);
        Assert.Contains("kept aside", store.LoadProblem, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(temp.Path, WindowLayoutStore.UnreadableFileName)));
        Assert.False(File.Exists(Path.Combine(temp.Path, WindowLayoutStore.FileName)));
    }

    [Fact]
    public void Win32_enumerator_matches_the_current_platform()
    {
        var enumerator = new Win32WindowEnumerator();
        if (OperatingSystem.IsWindows())
        {
            var windows = enumerator.ListVisibleTopLevelWindows();
            Assert.NotNull(windows);
            return;
        }

        Assert.Throws<PlatformNotSupportedException>(() => enumerator.ListVisibleTopLevelWindows());
    }

    [Fact]
    public void Restore_command_applies_a_full_match_and_a_partial_match()
    {
        using var temp = new TempDirectory();
        var enumerator = new FakeWindowEnumerator();
        enumerator.Add(new TopLevelWindow("notepad", Left: 10, Top: 10, Width: 400, Height: 300, Minimized: false, Handle: 11));
        enumerator.Add(new TopLevelWindow("chrome", Left: 20, Top: 20, Width: 640, Height: 480, Minimized: false, Handle: 22));
        var namePrompt = new FakeLayoutNamePrompt { Name = "Desk" };
        var restorePrompt = new FakeLayoutRestorePrompt { Name = "Desk" };
        var mover = new FakeWindowMover();
        var store = WindowLayoutStore.Load(temp.Path);
        var commands = CreateCommands(store, enumerator, namePrompt, restorePrompt, mover);
        using var module = Enable(commands, store, temp.Path);

        enumerator.Clear();
        enumerator.Add(new TopLevelWindow("notepad", Left: 40, Top: 60, Width: 800, Height: 600, Minimized: false, Handle: 11));
        enumerator.Add(new TopLevelWindow("chrome", Left: -1920, Top: 0, Width: 1280, Height: 800, Minimized: false, Handle: 22));
        Assert.Equal("Desk", commands.SaveLayout());

        enumerator.Clear();
        enumerator.Add(new TopLevelWindow("notepad", Left: 1, Top: 1, Width: 100, Height: 100, Minimized: false, Handle: 11));
        enumerator.Add(new TopLevelWindow("chrome", Left: 2, Top: 2, Width: 200, Height: 200, Minimized: false, Handle: 22));
        var full = commands.RestoreLayout();

        Assert.NotNull(full);
        Assert.Equal(2, full.Restored);
        Assert.Equal(0, full.Skipped);
        Assert.Equal(2, mover.Moves.Count);
        Assert.Contains("Skipped 0", full.Report, StringComparison.Ordinal);

        mover.Moves.Clear();
        enumerator.Clear();
        enumerator.Add(new TopLevelWindow("notepad", Left: 3, Top: 3, Width: 120, Height: 120, Minimized: false, Handle: 11));
        var partial = commands.RestoreLayout();

        Assert.NotNull(partial);
        Assert.Equal(1, partial.Restored);
        Assert.Equal(1, partial.Skipped);
        var move = Assert.Single(mover.Moves);
        Assert.Equal("notepad", move.Target.ProcessName);
        Assert.Contains("Skipped 1", partial.Report, StringComparison.Ordinal);
    }

    [Fact]
    public void Restore_command_does_nothing_while_the_module_is_off_or_the_user_cancels()
    {
        using var temp = new TempDirectory();
        var enumerator = new FakeWindowEnumerator();
        enumerator.Add(new TopLevelWindow("notepad", Left: 40, Top: 60, Width: 800, Height: 600, Minimized: false, Handle: 11));
        var namePrompt = new FakeLayoutNamePrompt { Name = "Desk" };
        var restorePrompt = new FakeLayoutRestorePrompt { Name = "Desk" };
        var mover = new FakeWindowMover();
        var store = WindowLayoutStore.Load(temp.Path);
        var commands = CreateCommands(store, enumerator, namePrompt, restorePrompt, mover);
        using var module = new WindowLayoutsModule(commands, store);
        var (settings, _) = SettingsFactory.Create();
        var context = new ModuleContext(WindowLayoutsModule.ModuleId, settings, new ListModuleLog(), temp.Path);

        Assert.Null(commands.RestoreLayout());
        Assert.Equal(0, restorePrompt.AskCount);
        Assert.Empty(mover.Moves);

        module.Enable(context);
        commands.SaveLayout();
        restorePrompt.Name = null;

        Assert.Null(commands.RestoreLayout());
        Assert.Equal(1, restorePrompt.AskCount);
        Assert.Empty(mover.Moves);

        module.Disable();
        restorePrompt.Name = "Desk";
        Assert.Null(commands.RestoreLayout());
        Assert.Equal(1, restorePrompt.AskCount);
        Assert.Empty(mover.Moves);
    }

    [Fact]
    public void Win32_mover_matches_the_current_platform()
    {
        var mover = new Win32WindowMover();
        var window = new TopLevelWindow("notepad", Left: 0, Top: 0, Width: 100, Height: 100, Minimized: false, Handle: 1);
        var target = new SavedWindow("notepad", Left: 10, Top: 10, Width: 200, Height: 200, Minimized: false);
        if (OperatingSystem.IsWindows())
        {
            Assert.NotNull(mover);
            return;
        }

        Assert.Throws<PlatformNotSupportedException>(() => mover.Move(window, target));
    }

    private static WindowLayoutsCommands CreateCommands(
        WindowLayoutStore store,
        FakeWindowEnumerator? enumerator = null,
        FakeLayoutNamePrompt? namePrompt = null,
        FakeLayoutRestorePrompt? restorePrompt = null,
        FakeWindowMover? mover = null)
        => new(
            enumerator ?? new FakeWindowEnumerator(),
            mover ?? new FakeWindowMover(),
            namePrompt ?? new FakeLayoutNamePrompt(),
            restorePrompt ?? new FakeLayoutRestorePrompt(),
            store);

    private static WindowLayoutsModule Enable(
        WindowLayoutsCommands commands,
        WindowLayoutStore store,
        string directory)
    {
        var module = new WindowLayoutsModule(commands, store);
        var (settings, _) = SettingsFactory.Create();
        var context = new ModuleContext(WindowLayoutsModule.ModuleId, settings, new ListModuleLog(), directory);
        module.Enable(context);
        return module;
    }

    private sealed class FakeWindowEnumerator : IWindowEnumerator
    {
        private readonly List<TopLevelWindow> _windows = new();

        public int ListCount { get; private set; }

        public void Add(TopLevelWindow window) => _windows.Add(window);

        public void Clear() => _windows.Clear();

        public IReadOnlyList<TopLevelWindow> ListVisibleTopLevelWindows()
        {
            ListCount++;
            return _windows.ToArray();
        }
    }

    private sealed class FakeLayoutNamePrompt : ILayoutNamePrompt
    {
        public string? Name { get; set; }

        public int AskCount { get; private set; }

        public string? AskForName()
        {
            AskCount++;
            return Name;
        }
    }

    private sealed class FakeLayoutRestorePrompt : ILayoutRestorePrompt
    {
        public string? Name { get; set; }

        public int AskCount { get; private set; }

        public IReadOnlyList<string>? LastNames { get; private set; }

        public string? AskForLayout(IReadOnlyList<string> layoutNames)
        {
            AskCount++;
            LastNames = layoutNames;
            return Name;
        }
    }

    private sealed class FakeWindowMover : IWindowMover
    {
        public List<(TopLevelWindow Window, SavedWindow Target)> Moves { get; } = new();

        public void Move(TopLevelWindow window, SavedWindow target) => Moves.Add((window, target));
    }
}
