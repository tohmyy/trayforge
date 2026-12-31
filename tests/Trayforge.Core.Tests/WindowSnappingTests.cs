using Trayforge.Core.Modules;
using Trayforge.Core.Tests.Support;
using Trayforge.Modules.WindowSnapping;

namespace Trayforge.Core.Tests;

public class WindowSnappingTests
{
    private static readonly SnapRect Monitor = new(Left: 100, Top: 50, Width: 1920, Height: 1080);
    private static readonly ForegroundWindow Window = new(Handle: 42, Left: 180, Top: 90, Width: 640, Height: 480);

    [Fact]
    public void Factory_metadata_matches_the_module()
    {
        var commands = CreateCommands();
        var factory = new WindowSnappingModuleFactory(commands, new FakeSnapHotkeys());

        using var module = factory.Create();

        Assert.Equal(WindowSnappingModule.ModuleId, factory.Id);
        Assert.Equal("window-snapping", module.Id);
        Assert.Equal(factory.Name, module.Name);
        Assert.Equal(factory.Description, module.Description);
        Assert.Equal("Window snapping", factory.SettingsSection.Title);
        Assert.Empty(factory.SettingsSection.Fields);
        Assert.Empty(factory.SettingsSection.Actions);
        Assert.Contains("Ctrl+Alt+Left", module.Description, StringComparison.Ordinal);
        Assert.Contains("Ctrl+Alt+Right", module.Description, StringComparison.Ordinal);
        Assert.Contains("Ctrl+Alt+1", module.Description, StringComparison.Ordinal);
        Assert.Contains("Ctrl+Alt+4", module.Description, StringComparison.Ordinal);
    }

    [Fact]
    public void Left_half_uses_the_left_half_of_a_known_monitor()
    {
        var target = WindowSnap.Target(SnapTarget.LeftHalf, Monitor, Window);

        Assert.Equal(new SnapRect(100, 50, 960, 1080), target);
    }

    [Fact]
    public void Right_half_uses_the_right_half_of_a_known_monitor()
    {
        var target = WindowSnap.Target(SnapTarget.RightHalf, Monitor, Window);

        Assert.Equal(new SnapRect(1060, 50, 960, 1080), target);
    }

    [Fact]
    public void Top_left_quarter_uses_the_top_left_quarter_of_a_known_monitor()
    {
        var target = WindowSnap.Target(SnapTarget.TopLeftQuarter, Monitor, Window);

        Assert.Equal(new SnapRect(100, 50, 960, 540), target);
    }

    [Fact]
    public void Top_right_quarter_uses_the_top_right_quarter_of_a_known_monitor()
    {
        var target = WindowSnap.Target(SnapTarget.TopRightQuarter, Monitor, Window);

        Assert.Equal(new SnapRect(1060, 50, 960, 540), target);
    }

    [Fact]
    public void Bottom_left_quarter_uses_the_bottom_left_quarter_of_a_known_monitor()
    {
        var target = WindowSnap.Target(SnapTarget.BottomLeftQuarter, Monitor, Window);

        Assert.Equal(new SnapRect(100, 590, 960, 540), target);
    }

    [Fact]
    public void Bottom_right_quarter_uses_the_bottom_right_quarter_of_a_known_monitor()
    {
        var target = WindowSnap.Target(SnapTarget.BottomRightQuarter, Monitor, Window);

        Assert.Equal(new SnapRect(1060, 590, 960, 540), target);
    }

    [Fact]
    public void Odd_monitor_size_gives_the_extra_pixel_to_the_right_and_bottom()
    {
        var monitor = new SnapRect(Left: -1920, Top: -20, Width: 1921, Height: 1081);
        var window = new ForegroundWindow(Handle: 7, Left: -1800, Top: 0, Width: 400, Height: 300);

        Assert.Equal(new SnapRect(-1920, -20, 960, 1081), WindowSnap.Target(SnapTarget.LeftHalf, monitor, window));
        Assert.Equal(new SnapRect(-960, -20, 961, 1081), WindowSnap.Target(SnapTarget.RightHalf, monitor, window));
        Assert.Equal(new SnapRect(-1920, -20, 960, 540), WindowSnap.Target(SnapTarget.TopLeftQuarter, monitor, window));
        Assert.Equal(new SnapRect(-960, -20, 961, 540), WindowSnap.Target(SnapTarget.TopRightQuarter, monitor, window));
        Assert.Equal(new SnapRect(-1920, 520, 960, 541), WindowSnap.Target(SnapTarget.BottomLeftQuarter, monitor, window));
        Assert.Equal(new SnapRect(-960, 520, 961, 541), WindowSnap.Target(SnapTarget.BottomRightQuarter, monitor, window));
    }

    [Theory]
    [InlineData(SnapTarget.LeftHalf, 100, 50, 960, 1080)]
    [InlineData(SnapTarget.RightHalf, 1060, 50, 960, 1080)]
    [InlineData(SnapTarget.TopLeftQuarter, 100, 50, 960, 540)]
    [InlineData(SnapTarget.TopRightQuarter, 1060, 50, 960, 540)]
    [InlineData(SnapTarget.BottomLeftQuarter, 100, 590, 960, 540)]
    [InlineData(SnapTarget.BottomRightQuarter, 1060, 590, 960, 540)]
    public void Snap_moves_the_known_window_to_the_target_on_its_monitor(
        SnapTarget target,
        int left,
        int top,
        int width,
        int height)
    {
        var foreground = new FakeForegroundWindow { Window = Window };
        var monitors = new FakeMonitorBounds { Bounds = Monitor };
        var mover = new FakeSnapWindowMover();
        var service = new WindowSnapService(foreground, monitors, mover);

        var applied = service.Snap(target);

        Assert.Equal(new SnapRect(left, top, width, height), applied);
        var move = Assert.Single(mover.Moves);
        Assert.Equal(Window.Handle, move.Window.Handle);
        Assert.Equal(Window, monitors.LastWindow);
        Assert.Equal(new SnapRect(left, top, width, height), move.Target);
    }

    [Fact]
    public void Snap_does_nothing_when_there_is_no_foreground_window()
    {
        var foreground = new FakeForegroundWindow { Window = null };
        var monitors = new FakeMonitorBounds { Bounds = Monitor };
        var mover = new FakeSnapWindowMover();
        var service = new WindowSnapService(foreground, monitors, mover);

        Assert.Null(service.Snap(SnapTarget.LeftHalf));
        Assert.Empty(mover.Moves);
        Assert.Null(monitors.LastWindow);
    }

    [Fact]
    public void Tray_command_snaps_only_while_the_module_is_enabled()
    {
        var foreground = new FakeForegroundWindow { Window = Window };
        var monitors = new FakeMonitorBounds { Bounds = Monitor };
        var mover = new FakeSnapWindowMover();
        var commands = CreateCommands(foreground, monitors, mover);
        var hotkeys = new FakeSnapHotkeys();
        using var module = new WindowSnappingModule(commands, hotkeys);
        var (settings, _) = SettingsFactory.Create();
        var log = new ListModuleLog();
        var context = new ModuleContext(WindowSnappingModule.ModuleId, settings, log, Path.GetTempPath());

        Assert.False(commands.IsAvailable);
        Assert.Null(commands.Snap(SnapTarget.LeftHalf));
        Assert.Empty(mover.Moves);

        module.Enable(context);

        Assert.True(commands.IsAvailable);
        Assert.True(module.IsActive);
        Assert.True(hotkeys.Started);
        Assert.Contains(log.Infos, entry => entry.Message.Contains("Ctrl+Alt+Left", StringComparison.Ordinal));
        Assert.Equal(new SnapRect(100, 50, 960, 1080), commands.Snap(SnapTarget.LeftHalf));
        Assert.Single(mover.Moves);

        module.Disable();

        Assert.False(commands.IsAvailable);
        Assert.False(module.IsActive);
        Assert.False(hotkeys.Started);
        Assert.Null(commands.Snap(SnapTarget.RightHalf));
        Assert.Single(mover.Moves);
    }

    [Fact]
    public void Hotkey_snaps_the_foreground_window_while_the_module_is_on()
    {
        var foreground = new FakeForegroundWindow { Window = Window };
        var monitors = new FakeMonitorBounds { Bounds = Monitor };
        var mover = new FakeSnapWindowMover();
        var commands = CreateCommands(foreground, monitors, mover);
        var hotkeys = new FakeSnapHotkeys();
        using var module = Enable(commands, hotkeys);

        hotkeys.Press(SnapTarget.BottomRightQuarter);

        var move = Assert.Single(mover.Moves);
        Assert.Equal(Window.Handle, move.Window.Handle);
        Assert.Equal(new SnapRect(1060, 590, 960, 540), move.Target);

        module.Disable();
        hotkeys.Press(SnapTarget.LeftHalf);
        Assert.Single(mover.Moves);
    }

    [Fact]
    public void Default_hotkeys_cover_halves_and_four_quarters()
    {
        Assert.Equal("Ctrl+Alt+Left", SnapHotkeys.Describe(SnapTarget.LeftHalf));
        Assert.Equal("Ctrl+Alt+Right", SnapHotkeys.Describe(SnapTarget.RightHalf));
        Assert.Equal("Ctrl+Alt+1", SnapHotkeys.Describe(SnapTarget.TopLeftQuarter));
        Assert.Equal("Ctrl+Alt+2", SnapHotkeys.Describe(SnapTarget.TopRightQuarter));
        Assert.Equal("Ctrl+Alt+3", SnapHotkeys.Describe(SnapTarget.BottomLeftQuarter));
        Assert.Equal("Ctrl+Alt+4", SnapHotkeys.Describe(SnapTarget.BottomRightQuarter));
        Assert.Equal(6, SnapHotkeys.All.Count);
    }

    [Fact]
    public void Win32_foreground_window_matches_the_current_platform()
    {
        var foreground = new Win32ForegroundWindow();
        if (OperatingSystem.IsWindows())
        {
            foreground.RememberForeground();
            _ = foreground.TryGetForeground();
            return;
        }

        Assert.Throws<PlatformNotSupportedException>(() => foreground.TryGetForeground());
    }

    [Fact]
    public void Win32_monitor_bounds_match_the_current_platform()
    {
        var monitors = new Win32MonitorBounds();
        if (OperatingSystem.IsWindows())
        {
            Assert.NotNull(monitors);
            return;
        }

        Assert.Throws<PlatformNotSupportedException>(() => monitors.GetMonitorBounds(Window));
    }

    [Fact]
    public void Win32_mover_matches_the_current_platform()
    {
        var mover = new Win32SnapWindowMover();
        if (OperatingSystem.IsWindows())
        {
            Assert.NotNull(mover);
            return;
        }

        Assert.Throws<PlatformNotSupportedException>(() => mover.Move(Window, Monitor));
    }

    [Fact]
    public void Win32_hotkeys_match_the_current_platform()
    {
        var hotkeys = new Win32SnapHotkeys();
        if (OperatingSystem.IsWindows())
        {
            Assert.NotNull(hotkeys);
            return;
        }

        Assert.Throws<PlatformNotSupportedException>(() => hotkeys.Start());
        hotkeys.StopListening();
    }

    private static WindowSnappingCommands CreateCommands(
        FakeForegroundWindow? foreground = null,
        FakeMonitorBounds? monitors = null,
        FakeSnapWindowMover? mover = null)
        => new(new WindowSnapService(
            foreground ?? new FakeForegroundWindow { Window = Window },
            monitors ?? new FakeMonitorBounds { Bounds = Monitor },
            mover ?? new FakeSnapWindowMover()));

    private static WindowSnappingModule Enable(WindowSnappingCommands commands, FakeSnapHotkeys hotkeys)
    {
        var module = new WindowSnappingModule(commands, hotkeys);
        var (settings, _) = SettingsFactory.Create();
        var context = new ModuleContext(
            WindowSnappingModule.ModuleId,
            settings,
            new ListModuleLog(),
            Path.GetTempPath());
        module.Enable(context);
        return module;
    }

    private sealed class FakeForegroundWindow : IForegroundWindow
    {
        public ForegroundWindow? Window { get; set; }

        public void RememberForeground()
        {
        }

        public ForegroundWindow? TryGetForeground() => Window;
    }

    private sealed class FakeMonitorBounds : IMonitorBounds
    {
        public SnapRect Bounds { get; set; }

        public ForegroundWindow? LastWindow { get; private set; }

        public SnapRect GetMonitorBounds(ForegroundWindow window)
        {
            LastWindow = window;
            return Bounds;
        }
    }

    private sealed class FakeSnapWindowMover : ISnapWindowMover
    {
        public List<(ForegroundWindow Window, SnapRect Target)> Moves { get; } = new();

        public void Move(ForegroundWindow window, SnapRect target) => Moves.Add((window, target));
    }

    private sealed class FakeSnapHotkeys : ISnapHotkeys
    {
        public event EventHandler<SnapHotkeyEventArgs>? Pressed;

        public bool Started { get; private set; }

        public void Start() => Started = true;

        public void StopListening() => Started = false;

        public void Press(SnapTarget target) => Pressed?.Invoke(this, new SnapHotkeyEventArgs(target));
    }
}
