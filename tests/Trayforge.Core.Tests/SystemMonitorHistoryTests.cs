using Trayforge.Core.Modules;
using Trayforge.Core.Tests.Support;
using Trayforge.Modules.SystemMonitor;

namespace Trayforge.Core.Tests;

public class SystemMonitorHistoryTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);
    private static readonly SystemSample Quiet = new(CpuPercent: 12, MemoryUsedBytes: 4L * 1024 * 1024 * 1024, MemoryTotalBytes: 16L * 1024 * 1024 * 1024);
    private static readonly SystemSample Busy = new(CpuPercent: 95, MemoryUsedBytes: 8L * 1024 * 1024 * 1024, MemoryTotalBytes: 16L * 1024 * 1024 * 1024);

    [Fact]
    public void History_keeps_samples_inside_the_window_and_drops_older_ones()
    {
        var history = new SampleHistory(TimeSpan.FromMinutes(5), maximumSamples: 100);
        history.Add(Start, Quiet);
        history.Add(Start.AddMinutes(2), Busy);
        history.Add(Start.AddMinutes(5), Quiet);
        history.Add(Start.AddMinutes(5).AddSeconds(1), Busy);

        var snapshot = history.Snapshot();
        Assert.Equal(3, snapshot.Count);
        Assert.Equal(Start.AddMinutes(2), snapshot[0].At);
        Assert.Equal(Busy, snapshot[0].Sample);
        Assert.Equal(Start.AddMinutes(5).AddSeconds(1), snapshot[^1].At);
        Assert.Equal(Busy, snapshot[^1].Sample);
    }

    [Fact]
    public void History_honors_the_sample_cap()
    {
        var history = new SampleHistory(TimeSpan.FromMinutes(5), maximumSamples: 3);
        history.Add(Start, Quiet);
        history.Add(Start.AddSeconds(1), Busy);
        history.Add(Start.AddSeconds(2), Quiet);
        history.Add(Start.AddSeconds(3), Busy);

        var snapshot = history.Snapshot();
        Assert.Equal(3, snapshot.Count);
        Assert.Equal(Start.AddSeconds(1), snapshot[0].At);
        Assert.Equal(Start.AddSeconds(3), snapshot[^1].At);
    }

    [Fact]
    public void Sparkline_maps_cpu_onto_the_history_window()
    {
        var samples = new[]
        {
            new HistorySample(Start, new SystemSample(0, 0, 16)),
            new HistorySample(Start.AddMinutes(2.5), new SystemSample(50, 8, 16)),
            new HistorySample(Start.AddMinutes(5), new SystemSample(100, 16, 16))
        };

        var points = Sparkline.MapCpu(samples, TimeSpan.FromMinutes(5));

        Assert.Equal(3, points.Count);
        Assert.Equal(0, points[0].X, 5);
        Assert.Equal(0, points[0].Y, 5);
        Assert.Equal(0.5, points[1].X, 5);
        Assert.Equal(0.5, points[1].Y, 5);
        Assert.Equal(1, points[2].X, 5);
        Assert.Equal(1, points[2].Y, 5);
    }

    [Fact]
    public void Sparkline_is_empty_when_there_are_no_samples()
    {
        Assert.Empty(Sparkline.MapCpu(Array.Empty<HistorySample>(), TimeSpan.FromMinutes(5)));
        Assert.Empty(Sparkline.MapMemory(Array.Empty<HistorySample>(), TimeSpan.FromMinutes(5)));
    }

    [Fact]
    public void Threshold_notifies_once_after_cpu_stays_over_the_line()
    {
        var threshold = new CpuThreshold(90, TimeSpan.FromSeconds(10));
        var at = Start;

        Assert.False(threshold.Observe(95, at));
        Assert.False(threshold.Observe(96, at.AddSeconds(9)));
        Assert.True(threshold.Observe(94, at.AddSeconds(10)));
        Assert.True(threshold.IsLatched);
        Assert.False(threshold.Observe(99, at.AddSeconds(11)));
        Assert.False(threshold.Observe(91, at.AddSeconds(40)));
    }

    [Fact]
    public void Threshold_does_not_repeat_until_cpu_drops_back_under_the_line()
    {
        var threshold = new CpuThreshold(80, TimeSpan.FromSeconds(5));
        var at = Start;

        Assert.False(threshold.Observe(90, at));
        Assert.True(threshold.Observe(90, at.AddSeconds(5)));
        Assert.False(threshold.Observe(90, at.AddSeconds(6)));

        Assert.False(threshold.Observe(80, at.AddSeconds(7)));
        Assert.False(threshold.IsLatched);

        Assert.False(threshold.Observe(81, at.AddSeconds(8)));
        Assert.False(threshold.Observe(81, at.AddSeconds(12)));
        Assert.True(threshold.Observe(81, at.AddSeconds(13)));
    }

    [Fact]
    public void Threshold_restarts_the_duration_when_cpu_dips_under_the_line()
    {
        var threshold = new CpuThreshold(70, TimeSpan.FromSeconds(8));
        var at = Start;

        Assert.False(threshold.Observe(75, at));
        Assert.False(threshold.Observe(75, at.AddSeconds(7)));
        Assert.False(threshold.Observe(70, at.AddSeconds(7.5)));
        Assert.False(threshold.Observe(88, at.AddSeconds(8)));
        Assert.False(threshold.Observe(88, at.AddSeconds(15)));
        Assert.True(threshold.Observe(88, at.AddSeconds(16)));
    }

    [Fact]
    public void Threshold_treats_a_reading_equal_to_the_line_as_under()
    {
        var threshold = new CpuThreshold(90, TimeSpan.FromSeconds(1));

        Assert.False(threshold.Observe(90, Start));
        Assert.False(threshold.Observe(90, Start.AddSeconds(5)));
        Assert.False(threshold.IsLatched);
    }

    [Fact]
    public void Session_records_history_and_notifies_from_a_scripted_sample_sequence()
    {
        var sampler = new ScriptedSampler(
            Sample(20),
            Sample(91),
            Sample(93),
            Sample(94),
            Sample(40),
            Sample(92),
            Sample(96),
            Sample(97));
        var timer = new FakeSampleTimer();
        var tooltip = new RecordingTooltip();
        var notification = new RecordingNotification();
        var clock = new FakeClock();
        var session = new SystemMonitorSession(
            sampler,
            timer,
            tooltip,
            notification,
            clock,
            cpuThresholdPercent: 90,
            cpuThresholdSeconds: 1);

        session.Start();
        Assert.Single(session.History.Snapshot());
        Assert.Empty(notification.Shown);
        Assert.Equal(20, session.ViewModel.History[0].Sample.CpuPercent);

        Advance(timer, clock, TimeSpan.FromMilliseconds(400));
        Advance(timer, clock, TimeSpan.FromMilliseconds(400));
        Assert.Empty(notification.Shown);

        Advance(timer, clock, TimeSpan.FromMilliseconds(400));
        Assert.Empty(notification.Shown);
        Assert.Equal(94, session.Latest?.CpuPercent);

        Advance(timer, clock, TimeSpan.FromMilliseconds(400));
        Assert.Empty(notification.Shown);
        Assert.Equal(40, session.Latest?.CpuPercent);

        Advance(timer, clock, TimeSpan.FromMilliseconds(400));
        Advance(timer, clock, TimeSpan.FromMilliseconds(400));
        Advance(timer, clock, TimeSpan.FromMilliseconds(400));
        Assert.Empty(notification.Shown);

        Advance(timer, clock, TimeSpan.FromMilliseconds(400));
        var shown = Assert.Single(notification.Shown);
        Assert.Equal(SystemMonitorText.CpuThresholdTitle(), shown.Title);
        Assert.Contains("90%", shown.Message, StringComparison.Ordinal);
        Assert.Contains("1 second", shown.Message, StringComparison.Ordinal);
        Assert.Contains("97%", shown.Message, StringComparison.Ordinal);

        Advance(timer, clock, TimeSpan.FromMilliseconds(400));
        Assert.Single(notification.Shown);
        Assert.Equal(10, session.History.Snapshot().Count);
        Assert.Equal(10, session.ViewModel.History.Count);

        session.Stop();
        Assert.Empty(session.History.Snapshot());
        Assert.Empty(session.ViewModel.History);
    }

    [Fact]
    public void Disable_clears_history_and_does_not_notify_after_stop()
    {
        var sampler = new ScriptedSampler(Sample(95), Sample(96), Sample(97), Sample(98), Sample(99));
        var timer = new FakeSampleTimer();
        var tooltip = new RecordingTooltip();
        var notification = new RecordingNotification();
        var clock = new FakeClock();
        var view = new RecordingMonitorView();
        var (settings, _) = SettingsFactory.Create();
        settings.SetInteger(SystemMonitorModule.ModuleId, SystemMonitorModule.CpuThresholdPercentSetting, 90);
        settings.SetInteger(SystemMonitorModule.ModuleId, SystemMonitorModule.CpuThresholdSecondsSetting, 1);
        var log = new ListModuleLog();
        using var module = new SystemMonitorModule(sampler, timer, tooltip, notification, clock, view);

        module.Enable(new ModuleContext(SystemMonitorModule.ModuleId, settings, log, Path.GetTempPath()));
        Assert.Single(view.ViewModel!.History);

        module.Disable();
        Assert.Empty(view.ViewModel.History);

        clock.Advance(TimeSpan.FromSeconds(2));
        timer.Fire();
        Assert.Empty(notification.Shown);
    }

    [Fact]
    public void Settings_change_updates_the_threshold_used_by_later_samples()
    {
        var sampler = new ScriptedSampler(Sample(85), Sample(85), Sample(85), Sample(85));
        var timer = new FakeSampleTimer();
        var tooltip = new RecordingTooltip();
        var notification = new RecordingNotification();
        var clock = new FakeClock();
        var view = new RecordingMonitorView();
        var (settings, _) = SettingsFactory.Create();
        var log = new ListModuleLog();
        using var module = new SystemMonitorModule(sampler, timer, tooltip, notification, clock, view);

        module.Enable(new ModuleContext(SystemMonitorModule.ModuleId, settings, log, Path.GetTempPath()));
        Assert.Empty(notification.Shown);

        settings.SetInteger(SystemMonitorModule.ModuleId, SystemMonitorModule.CpuThresholdPercentSetting, 80);
        settings.SetInteger(SystemMonitorModule.ModuleId, SystemMonitorModule.CpuThresholdSecondsSetting, 1);
        module.OnSettingsChanged();

        Advance(timer, clock, TimeSpan.FromMilliseconds(250));
        Assert.Empty(notification.Shown);
        Advance(timer, clock, TimeSpan.FromSeconds(1));
        Assert.Single(notification.Shown);
        Assert.Equal(80, view.ViewModel!.CpuThresholdPercent);
    }

    [Fact]
    public void Out_of_range_threshold_settings_fall_back_to_the_defaults()
    {
        Assert.Equal(SystemMonitorModule.DefaultCpuThresholdPercent, SystemMonitorModule.ClampCpuThresholdPercent(0));
        Assert.Equal(SystemMonitorModule.DefaultCpuThresholdPercent, SystemMonitorModule.ClampCpuThresholdPercent(140));
        Assert.Equal(SystemMonitorModule.DefaultCpuThresholdSeconds, SystemMonitorModule.ClampCpuThresholdSeconds(0));
        Assert.Equal(SystemMonitorModule.DefaultCpuThresholdSeconds, SystemMonitorModule.ClampCpuThresholdSeconds(900));
        Assert.Equal("1 second", SystemMonitorText.FormatDuration(TimeSpan.FromSeconds(1)));
        Assert.Equal("30 seconds", SystemMonitorText.FormatDuration(TimeSpan.FromSeconds(30)));
        Assert.Equal("1 minute", SystemMonitorText.FormatDuration(TimeSpan.FromSeconds(60)));
    }

    private static SystemSample Sample(double cpu)
        => new(cpu, 4L * 1024 * 1024 * 1024, 16L * 1024 * 1024 * 1024);

    private static void Advance(FakeSampleTimer timer, FakeClock clock, TimeSpan delta)
    {
        clock.Advance(delta);
        timer.Fire();
    }

    private sealed class ScriptedSampler : ISystemSampler
    {
        private readonly Queue<SystemSample> _samples;
        private SystemSample _last;

        public ScriptedSampler(params SystemSample[] samples)
        {
            _samples = new Queue<SystemSample>(samples);
            _last = samples[0];
        }

        public SystemSample Sample()
        {
            if (_samples.Count > 0)
            {
                _last = _samples.Dequeue();
            }

            return _last;
        }
    }

    private sealed class FakeSampleTimer : ISampleTimer
    {
        public event EventHandler? Tick;

        public void Start()
        {
        }

        public void StopListening()
        {
        }

        public void Fire() => Tick?.Invoke(this, EventArgs.Empty);
    }

    private sealed class RecordingTooltip : ITrayTooltip
    {
        public void Show(string text)
        {
            _ = text;
        }

        public void Clear()
        {
        }
    }

    private sealed class RecordingMonitorView : ISystemMonitorView
    {
        public SystemMonitorViewModel? ViewModel { get; private set; }

        public void Show(SystemMonitorViewModel viewModel) => ViewModel = viewModel;

        public void Close()
        {
        }
    }

    private sealed class FakeClock : IMonitorClock
    {
        public DateTimeOffset UtcNow { get; set; } = Start;

        public void Advance(TimeSpan delta) => UtcNow += delta;
    }

    private sealed class RecordingNotification : ITrayNotification
    {
        public List<(string Title, string Message)> Shown { get; } = new();

        public void Show(string title, string message) => Shown.Add((title, message));
    }
}
