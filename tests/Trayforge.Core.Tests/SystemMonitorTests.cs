using Trayforge.Core.Modules;
using Trayforge.Core.Tests.Support;
using Trayforge.Modules.SystemMonitor;

namespace Trayforge.Core.Tests;

public class SystemMonitorTests
{
    private static readonly SystemSample First = new(CpuPercent: 12.4, MemoryUsedBytes: 8L * 1024 * 1024 * 1024, MemoryTotalBytes: 16L * 1024 * 1024 * 1024);
    private static readonly SystemSample Second = new(CpuPercent: 47.6, MemoryUsedBytes: 4L * 1024 * 1024 * 1024, MemoryTotalBytes: 16L * 1024 * 1024 * 1024);

    [Fact]
    public void Tooltip_text_follows_the_latest_sample()
    {
        var sampler = new FakeSampler(First);
        var timer = new FakeSampleTimer();
        var tooltip = new RecordingTooltip();
        var session = new SystemMonitorSession(sampler, timer, tooltip, new RecordingNotification(), new FakeClock());

        session.Start();

        Assert.Equal(SystemMonitorText.Tooltip(First), session.TooltipText);
        Assert.Equal(SystemMonitorText.Tooltip(First), tooltip.Text);
        Assert.Equal("CPU 12%  Memory 50%", tooltip.Text);
        Assert.Equal(First, session.Latest);
        Assert.Equal("12%", session.ViewModel.CpuText);

        sampler.Next = Second;
        timer.Fire();

        Assert.Equal(SystemMonitorText.Tooltip(Second), session.TooltipText);
        Assert.Equal(SystemMonitorText.Tooltip(Second), tooltip.Text);
        Assert.Equal("CPU 48%  Memory 25%", tooltip.Text);
        Assert.Equal(Second, session.Latest);
        Assert.Equal("48%", session.ViewModel.CpuText);
        Assert.Contains("25%", session.ViewModel.MemoryText, StringComparison.Ordinal);
        Assert.Equal(2, sampler.SampleCount);
    }

    [Fact]
    public void Disable_stops_sampling()
    {
        var sampler = new FakeSampler(First);
        var timer = new FakeSampleTimer();
        var tooltip = new RecordingTooltip();
        var view = new RecordingMonitorView();
        var (settings, _) = SettingsFactory.Create();
        var log = new ListModuleLog();
        using var module = new SystemMonitorModule(sampler, timer, tooltip, new RecordingNotification(), new FakeClock(), view);

        module.Enable(new ModuleContext(SystemMonitorModule.ModuleId, settings, log, Path.GetTempPath()));

        Assert.True(module.IsActive);
        Assert.True(timer.IsRunning);
        Assert.Equal(1, timer.StartCount);
        Assert.Equal(1, view.ShowCount);
        Assert.Equal(1, sampler.SampleCount);
        Assert.Equal(SystemMonitorText.Tooltip(First), tooltip.Text);

        sampler.Next = Second;
        timer.Fire();
        Assert.Equal(2, sampler.SampleCount);
        Assert.Equal(SystemMonitorText.Tooltip(Second), tooltip.Text);

        module.Disable();
        module.Disable();

        Assert.False(module.IsActive);
        Assert.False(timer.IsRunning);
        Assert.Equal(1, timer.StopCount);
        Assert.Equal(1, view.CloseCount);
        Assert.True(tooltip.Cleared);
        Assert.Null(tooltip.Text);

        var samplesAfterDisable = sampler.SampleCount;
        timer.Fire();

        Assert.Equal(samplesAfterDisable, sampler.SampleCount);
        Assert.Null(tooltip.Text);
    }

    [Fact]
    public void Factory_metadata_matches_the_module()
    {
        var factory = new SystemMonitorModuleFactory(
            new FakeSampler(First),
            new FakeSampleTimer(),
            new RecordingTooltip(),
            new RecordingNotification(),
            new FakeClock(),
            new RecordingMonitorView());

        using var module = factory.Create();

        Assert.Equal(SystemMonitorModule.ModuleId, factory.Id);
        Assert.Equal("system-monitor", module.Id);
        Assert.Equal("System monitor", module.Name);
        Assert.Equal(factory.Name, module.Name);
        Assert.Equal(factory.Description, module.Description);
        Assert.Equal("System monitor", factory.SettingsSection.Title);
        Assert.Equal(
            new[] { SystemMonitorModule.CpuThresholdPercentSetting, SystemMonitorModule.CpuThresholdSecondsSetting },
            factory.SettingsSection.Fields.Select(field => field.Key).ToArray());

        var percent = factory.SettingsSection.Fields[0];
        Assert.Equal(SettingKind.Number, percent.Kind);
        Assert.Equal(SystemMonitorModule.DefaultCpuThresholdPercent, percent.IntDefault);
        Assert.Equal(SystemMonitorModule.MinimumCpuThresholdPercent, percent.IntMinimum);
        Assert.Equal(SystemMonitorModule.MaximumCpuThresholdPercent, percent.IntMaximum);

        var duration = factory.SettingsSection.Fields[1];
        Assert.Equal(SettingKind.Number, duration.Kind);
        Assert.Equal(SystemMonitorModule.DefaultCpuThresholdSeconds, duration.IntDefault);
        Assert.Equal(SystemMonitorModule.MinimumCpuThresholdSeconds, duration.IntMinimum);
        Assert.Equal(SystemMonitorModule.MaximumCpuThresholdSeconds, duration.IntMaximum);

        Assert.Empty(factory.SettingsSection.Actions);
        Assert.Contains("CPU", module.Description, StringComparison.Ordinal);
        Assert.Contains("memory", module.Description, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Sample_interval_is_a_few_times_a_second()
    {
        Assert.True(SystemMonitorModule.SampleInterval > TimeSpan.Zero);
        Assert.True(SystemMonitorModule.SampleInterval <= TimeSpan.FromMilliseconds(500));
        Assert.True(SystemMonitorModule.SampleInterval >= TimeSpan.FromMilliseconds(100));
    }

    [Fact]
    public void Cpu_percent_uses_busy_time_over_kernel_plus_user()
    {
        Assert.Equal(0, CpuUsage.Percent(idleDelta: 100, kernelDelta: 80, userDelta: 20));
        Assert.Equal(100, CpuUsage.Percent(idleDelta: 0, kernelDelta: 40, userDelta: 60));
        Assert.Equal(50, CpuUsage.Percent(idleDelta: 50, kernelDelta: 70, userDelta: 30));
        Assert.Equal(0, CpuUsage.Percent(idleDelta: 0, kernelDelta: 0, userDelta: 0));
        Assert.Equal(0, CpuUsage.Percent(idleDelta: 200, kernelDelta: 40, userDelta: 10));
    }

    [Fact]
    public void Memory_percent_uses_used_over_total()
    {
        Assert.Equal(50, new SystemSample(0, 8, 16).MemoryPercent);
        Assert.Equal(0, new SystemSample(0, 4, 0).MemoryPercent);
        Assert.Equal(100, new SystemSample(0, 20, 16).MemoryPercent);
        Assert.Equal(0, new SystemSample(0, -1, 16).MemoryPercent);
    }

    [Fact]
    public void Tooltip_and_flyout_text_round_and_clamp_the_sample()
    {
        var sample = new SystemSample(CpuPercent: 12.4, MemoryUsedBytes: 3L * 1024 * 1024 * 1024, MemoryTotalBytes: 8L * 1024 * 1024 * 1024);

        Assert.Equal("CPU 12%  Memory 38%", SystemMonitorText.Tooltip(sample));
        Assert.Equal("12%", SystemMonitorText.CpuLine(sample));
        Assert.Equal("38%  ·  3.0 GB of 8.0 GB", SystemMonitorText.MemoryLine(sample));
        Assert.Equal(0, SystemMonitorText.Percent(-4));
        Assert.Equal(100, SystemMonitorText.Percent(140));
        Assert.Equal("512 B", SystemMonitorText.FormatBytes(512));
        Assert.Equal("1.5 KB", SystemMonitorText.FormatBytes(1536));
    }

    [Fact]
    public void A_failed_sample_leaves_the_previous_tooltip()
    {
        var sampler = new FakeSampler(First);
        var timer = new FakeSampleTimer();
        var tooltip = new RecordingTooltip();
        var log = new ListModuleLog();
        var session = new SystemMonitorSession(sampler, timer, tooltip, new RecordingNotification(), new FakeClock(), log);

        session.Start();
        sampler.ThrowOnSample = true;
        timer.Fire();

        Assert.Equal(SystemMonitorText.Tooltip(First), tooltip.Text);
        Assert.Equal(First, session.Latest);
        Assert.Contains(log.Errors, entry => entry.Message.Contains("CPU", StringComparison.Ordinal));

        session.Stop();
    }

    [Fact]
    public void Windows_sampler_matches_the_current_platform()
    {
        var sampler = new Win32SystemSampler();
        if (OperatingSystem.IsWindows())
        {
            var sample = sampler.Sample();
            Assert.InRange(sample.CpuPercent, 0, 100);
            Assert.True(sample.MemoryTotalBytes > 0);
            Assert.InRange(sample.MemoryUsedBytes, 0, sample.MemoryTotalBytes);
            return;
        }

        Assert.Throws<PlatformNotSupportedException>(() => sampler.Sample());
    }

    private sealed class FakeSampler : ISystemSampler
    {
        public FakeSampler(SystemSample next)
        {
            Next = next;
        }

        public SystemSample Next { get; set; }

        public int SampleCount { get; private set; }

        public bool ThrowOnSample { get; set; }

        public SystemSample Sample()
        {
            SampleCount++;
            if (ThrowOnSample)
            {
                throw new InvalidOperationException("sample failed");
            }

            return Next;
        }
    }

    private sealed class FakeSampleTimer : ISampleTimer
    {
        public event EventHandler? Tick;

        public bool IsRunning { get; private set; }

        public int StartCount { get; private set; }

        public int StopCount { get; private set; }

        public void Start()
        {
            StartCount++;
            IsRunning = true;
        }

        public void StopListening()
        {
            if (IsRunning)
            {
                StopCount++;
            }

            IsRunning = false;
        }

        public void Fire() => Tick?.Invoke(this, EventArgs.Empty);
    }

    private sealed class RecordingTooltip : ITrayTooltip
    {
        public string? Text { get; private set; }

        public bool Cleared { get; private set; }

        public void Show(string text)
        {
            Text = text;
            Cleared = false;
        }

        public void Clear()
        {
            Text = null;
            Cleared = true;
        }
    }

    private sealed class RecordingMonitorView : ISystemMonitorView
    {
        public SystemMonitorViewModel? ViewModel { get; private set; }

        public int ShowCount { get; private set; }

        public int CloseCount { get; private set; }

        public void Show(SystemMonitorViewModel viewModel)
        {
            ArgumentNullException.ThrowIfNull(viewModel);
            ViewModel = viewModel;
            ShowCount++;
        }

        public void Close() => CloseCount++;
    }

    internal sealed class FakeClock : IMonitorClock
    {
        public DateTimeOffset UtcNow { get; set; } = new(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);

        public void Advance(TimeSpan delta) => UtcNow += delta;
    }

    internal sealed class RecordingNotification : ITrayNotification
    {
        public List<(string Title, string Message)> Shown { get; } = new();

        public void Show(string title, string message) => Shown.Add((title, message));
    }
}
