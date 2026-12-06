using Trayforge.Core.Settings;
using Trayforge.Core.Shell;
using Trayforge.Core.Tests.Support;

namespace Trayforge.Core.Tests;

public class WindowsStartupTests
{
    [Fact]
    public void Enabling_start_with_windows_registers_the_per_user_run_value()
    {
        using var temp = new TempDirectory();
        var exe = Path.Combine(temp.Path, "Program Files", "Trayforge.exe");
        var (settings, store) = SettingsFactory.Create();
        var (startup, run, command) = StartupFor(settings, exe);

        Assert.False(startup.IsEnabled);
        Assert.False(settings.StartWithWindows);
        Assert.Equal(0, store.WriteCount);

        startup.SetEnabled(true);

        Assert.True(startup.IsEnabled);
        Assert.True(settings.StartWithWindows);
        Assert.Equal(command, run.GetValue(WindowsStartup.RunValueName));
        Assert.Equal(WindowsStartup.RunValueName, Assert.Single(run.Names));
        Assert.Contains("\"startWithWindows\": true", store.Contents, StringComparison.Ordinal);
        Assert.Contains("Program Files", command, StringComparison.Ordinal);
        Assert.StartsWith("\"", command, StringComparison.Ordinal);
        Assert.EndsWith("\"", command, StringComparison.Ordinal);

        var (reloaded, _) = SettingsFactory.Create(store.Contents);
        var (next, nextRun, _) = StartupFor(reloaded, exe);
        next.ApplySavedSetting();

        Assert.True(next.IsEnabled);
        Assert.Equal(command, nextRun.GetValue(WindowsStartup.RunValueName));
    }

    [Fact]
    public void Disabling_start_with_windows_removes_the_per_user_run_value()
    {
        using var temp = new TempDirectory();
        var exe = Path.Combine(temp.Path, "Trayforge.exe");
        var (settings, store) = SettingsFactory.Create();
        var run = new FakeStartupRunKey();
        run.SetValue(WindowsStartup.RunValueName, "\"C:\\old\\Trayforge.exe\"");
        run.SetValue("OtherApp", "leave-me");
        var startup = new WindowsStartup(settings, run, exe);

        startup.ApplySavedSetting();

        Assert.False(settings.StartWithWindows);
        Assert.Null(run.GetValue(WindowsStartup.RunValueName));
        Assert.Equal("leave-me", run.GetValue("OtherApp"));
        Assert.Equal(0, store.WriteCount);

        startup.SetEnabled(true);
        startup.SetEnabled(false);

        Assert.False(startup.IsEnabled);
        Assert.False(settings.StartWithWindows);
        Assert.Null(run.GetValue(WindowsStartup.RunValueName));
        Assert.Equal("leave-me", run.GetValue("OtherApp"));
        Assert.Contains("\"startWithWindows\": false", store.Contents, StringComparison.Ordinal);

        var writes = store.WriteCount;
        startup.SetEnabled(false);
        startup.ApplySavedSetting();

        Assert.Equal(writes, store.WriteCount);
        Assert.Null(run.GetValue(WindowsStartup.RunValueName));
        Assert.Equal("leave-me", run.GetValue("OtherApp"));
    }

    [Fact]
    public void Enabling_when_the_run_value_is_already_present_keeps_one_current_command()
    {
        using var temp = new TempDirectory();
        var exe = Path.Combine(temp.Path, "Trayforge.exe");
        var (settings, store) = SettingsFactory.Create();
        var run = new FakeStartupRunKey();
        run.SetValue(WindowsStartup.RunValueName, "\"C:\\old\\Trayforge.exe\"");
        var seededSets = run.SetCount;
        var startup = new WindowsStartup(settings, run, exe);
        var command = WindowsStartup.FormatRunCommand(exe);

        startup.SetEnabled(true);

        Assert.Equal(command, run.GetValue(WindowsStartup.RunValueName));
        Assert.Equal(WindowsStartup.RunValueName, Assert.Single(run.Names));
        Assert.Equal(seededSets + 1, run.SetCount);
        Assert.True(settings.StartWithWindows);
        Assert.Contains("\"startWithWindows\": true", store.Contents, StringComparison.Ordinal);

        var setsAfterReplace = run.SetCount;
        var writes = store.WriteCount;
        startup.SetEnabled(true);
        startup.ApplySavedSetting();

        Assert.Equal(command, run.GetValue(WindowsStartup.RunValueName));
        Assert.Equal(WindowsStartup.RunValueName, Assert.Single(run.Names));
        Assert.Equal(setsAfterReplace, run.SetCount);
        Assert.Equal(writes, store.WriteCount);
    }

    [Fact]
    public void The_run_command_quotes_the_full_program_path()
    {
        using var temp = new TempDirectory();
        var exe = Path.Combine(temp.Path, "Program Files", "Trayforge.exe");

        var command = WindowsStartup.FormatRunCommand(exe);

        Assert.Equal("\"" + Path.GetFullPath(exe) + "\"", command);
        Assert.Throws<ArgumentException>(() => WindowsStartup.FormatRunCommand("   "));
        Assert.Throws<ArgumentException>(() => WindowsStartup.FormatRunCommand("Tray\"forge.exe"));
    }

    private static (WindowsStartup Startup, FakeStartupRunKey Run, string Command) StartupFor(
        ISettingsService settings,
        string executablePath)
    {
        var run = new FakeStartupRunKey();
        var startup = new WindowsStartup(settings, run, executablePath);
        return (startup, run, WindowsStartup.FormatRunCommand(executablePath));
    }

    private sealed class FakeStartupRunKey : IStartupRunKey
    {
        private readonly Dictionary<string, string> _values = new(StringComparer.OrdinalIgnoreCase);

        public int SetCount { get; private set; }

        public IReadOnlyCollection<string> Names => _values.Keys;

        public string? GetValue(string valueName)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(valueName);
            return _values.TryGetValue(valueName, out var command) ? command : null;
        }

        public void SetValue(string valueName, string command)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(valueName);
            ArgumentException.ThrowIfNullOrWhiteSpace(command);
            SetCount++;
            _values[valueName] = command;
        }

        public void DeleteValue(string valueName)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(valueName);
            _values.Remove(valueName);
        }
    }
}
