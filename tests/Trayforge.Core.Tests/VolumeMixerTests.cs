using Trayforge.Core.Modules;
using Trayforge.Core.Tests.Support;
using Trayforge.Modules.VolumeMixer;

namespace Trayforge.Core.Tests;

public class VolumeMixerTests
{
    [Fact]
    public void Session_model_exposes_the_process_name_and_current_volume()
    {
        var session = new FakeAudioSession("s1", "chrome", volume: 0.4f, muted: false);

        var model = new VolumeSession(session);

        Assert.Equal("s1", model.Id);
        Assert.Equal("chrome", model.ProcessName);
        Assert.Equal(0.4f, model.Volume);
        Assert.Equal(40, model.VolumePercent);
        Assert.False(model.IsMuted);
        Assert.Equal("Mute", model.MuteLabel);
    }

    [Fact]
    public void Session_model_slider_change_calls_the_session()
    {
        var session = new FakeAudioSession("s1", "chrome", volume: 0.4f, muted: false);
        var model = new VolumeSession(session);

        model.SetVolumePercent(75);

        Assert.Equal(0.75f, session.Volume);
        Assert.Equal(new[] { 0.75f }, session.VolumeWrites);
        Assert.Equal(0.75f, model.Volume);
        Assert.Equal(75, model.VolumePercent);
    }

    [Fact]
    public void Session_model_mute_button_calls_the_session()
    {
        var session = new FakeAudioSession("s1", "spotify", volume: 0.5f, muted: false);
        var model = new VolumeSession(session);

        model.ToggleMute();

        Assert.True(session.IsMuted);
        Assert.Equal(new[] { true }, session.MuteWrites);
        Assert.True(model.IsMuted);
        Assert.Equal("Unmute", model.MuteLabel);
    }

    [Fact]
    public void View_model_lists_sessions_with_the_process_name()
    {
        var catalog = new FakeAudioSessionCatalog();
        catalog.Add(new FakeAudioSession("s1", "chrome", volume: 0.8f, muted: false));
        catalog.Add(new FakeAudioSession("s2", "discord", volume: 0.2f, muted: true));
        var viewModel = new VolumeMixerViewModel(catalog);

        viewModel.Refresh();

        Assert.Equal(new[] { "chrome", "discord" }, viewModel.Sessions.Select(session => session.ProcessName).ToArray());
        Assert.Equal(new[] { "s1", "s2" }, viewModel.Sessions.Select(session => session.Id).ToArray());
        Assert.Equal(0.8f, viewModel.Sessions[0].Volume);
        Assert.True(viewModel.Sessions[1].IsMuted);
    }

    [Fact]
    public void View_model_slider_change_calls_the_session()
    {
        var chrome = new FakeAudioSession("s1", "chrome", volume: 0.8f, muted: false);
        var discord = new FakeAudioSession("s2", "discord", volume: 0.2f, muted: false);
        var catalog = new FakeAudioSessionCatalog();
        catalog.Add(chrome);
        catalog.Add(discord);
        var viewModel = new VolumeMixerViewModel(catalog);
        viewModel.Refresh();

        viewModel.SetVolumePercent("s1", 35);

        Assert.Equal(0.35f, chrome.Volume);
        Assert.Equal(new[] { 0.35f }, chrome.VolumeWrites);
        Assert.Empty(discord.VolumeWrites);
        Assert.Equal(0.35f, viewModel.Sessions[0].Volume);
        Assert.Equal(0.2f, discord.Volume);
    }

    [Fact]
    public void View_model_mute_calls_the_session()
    {
        var chrome = new FakeAudioSession("s1", "chrome", volume: 0.8f, muted: false);
        var catalog = new FakeAudioSessionCatalog();
        catalog.Add(chrome);
        var viewModel = new VolumeMixerViewModel(catalog);
        viewModel.Refresh();

        viewModel.ToggleMute("s1");

        Assert.True(chrome.IsMuted);
        Assert.Equal(new[] { true }, chrome.MuteWrites);
        Assert.True(viewModel.Sessions[0].IsMuted);
    }

    [Fact]
    public void A_session_that_disappears_drops_off_the_list()
    {
        var chrome = new FakeAudioSession("s1", "chrome", volume: 0.8f, muted: false);
        var discord = new FakeAudioSession("s2", "discord", volume: 0.2f, muted: false);
        var catalog = new FakeAudioSessionCatalog();
        catalog.Add(chrome);
        catalog.Add(discord);
        var viewModel = new VolumeMixerViewModel(catalog);
        viewModel.Refresh();

        catalog.Remove("s2");
        viewModel.Refresh();

        var remaining = Assert.Single(viewModel.Sessions);
        Assert.Equal("s1", remaining.Id);
        Assert.Equal("chrome", remaining.ProcessName);
        Assert.DoesNotContain(viewModel.Sessions, session => session.Id == "s2");
    }

    [Fact]
    public void Refresh_adds_a_session_that_appeared()
    {
        var catalog = new FakeAudioSessionCatalog();
        catalog.Add(new FakeAudioSession("s1", "chrome", volume: 0.8f, muted: false));
        var viewModel = new VolumeMixerViewModel(catalog);
        viewModel.Refresh();

        catalog.Add(new FakeAudioSession("s2", "spotify", volume: 1f, muted: false));
        viewModel.Refresh();

        Assert.Equal(new[] { "chrome", "spotify" }, viewModel.Sessions.Select(session => session.ProcessName).ToArray());
    }

    [Fact]
    public void Slider_values_are_clamped_to_the_session_range()
    {
        var session = new FakeAudioSession("s1", "chrome", volume: 0.5f, muted: false);
        var model = new VolumeSession(session);

        model.SetVolume(-0.2f);
        Assert.Equal(0f, session.Volume);

        model.SetVolume(1.4f);
        Assert.Equal(1f, session.Volume);

        model.SetVolumePercent(140);
        Assert.Equal(1f, session.Volume);
        Assert.Equal(100, model.VolumePercent);
    }

    [Fact]
    public void Factory_metadata_matches_the_module()
    {
        var factory = new VolumeMixerModuleFactory(new FakeAudioSessionCatalog(), new RecordingMixerView());

        using var module = factory.Create();

        Assert.Equal(VolumeMixerModule.ModuleId, factory.Id);
        Assert.Equal("volume-mixer", module.Id);
        Assert.Equal("Per-app volume", module.Name);
        Assert.Equal(factory.Name, module.Name);
        Assert.Equal(factory.Description, module.Description);
        Assert.Equal("Per-app volume", factory.SettingsSection.Title);
        Assert.Empty(factory.SettingsSection.Fields);
        Assert.Empty(factory.SettingsSection.Actions);
    }

    [Fact]
    public void Enable_shows_the_mixer_and_disable_closes_it()
    {
        var catalog = new FakeAudioSessionCatalog();
        catalog.Add(new FakeAudioSession("s1", "chrome", volume: 0.5f, muted: false));
        var view = new RecordingMixerView();
        var (settings, _) = SettingsFactory.Create();
        var log = new ListModuleLog();
        using var module = new VolumeMixerModule(catalog, view);

        module.Enable(new ModuleContext(VolumeMixerModule.ModuleId, settings, log, Path.GetTempPath()));

        Assert.True(module.IsActive);
        Assert.Equal(1, view.ShowCount);
        Assert.NotNull(view.ViewModel);
        Assert.Equal("chrome", Assert.Single(view.ViewModel.Sessions).ProcessName);
        Assert.Contains(log.Infos, entry => entry.Message.Contains("volume", StringComparison.OrdinalIgnoreCase));
        Assert.Empty(log.Errors);

        module.Disable();
        module.Disable();

        Assert.False(module.IsActive);
        Assert.Equal(1, view.CloseCount);
    }

    [Fact]
    public void Process_name_uses_the_process_then_a_display_name()
    {
        Assert.Equal("chrome", SessionProcessName.Resolve(42, systemSounds: false, "chrome", "Google Chrome"));
        Assert.Equal("System sounds", SessionProcessName.Resolve(0, systemSounds: false, null, null));
        Assert.Equal("System sounds", SessionProcessName.Resolve(8, systemSounds: true, "audiodg", null));
        Assert.Equal("Spotify", SessionProcessName.Resolve(9, systemSounds: false, "  ", "Spotify"));
        Assert.Equal("Unknown", SessionProcessName.Resolve(9, systemSounds: false, null, "@%SystemRoot%\\System32\\AudioSrv.Dll,-202"));
        Assert.Equal("Unknown", SessionProcessName.Resolve(9, systemSounds: false, null, null));
    }

    [Fact]
    public void Core_audio_catalog_matches_the_current_platform()
    {
        var catalog = new CoreAudioSessionCatalog();
        if (OperatingSystem.IsWindows())
        {
            var sessions = catalog.ListSessions();
            Assert.NotNull(sessions);
            return;
        }

        Assert.Throws<PlatformNotSupportedException>(() => catalog.ListSessions());
    }

    private sealed class FakeAudioSession : IAudioSession
    {
        public FakeAudioSession(string id, string processName, float volume, bool muted)
        {
            Id = id;
            ProcessName = processName;
            Volume = volume;
            IsMuted = muted;
        }

        public string Id { get; }

        public string ProcessName { get; }

        public float Volume { get; private set; }

        public bool IsMuted { get; private set; }

        public List<float> VolumeWrites { get; } = new();

        public List<bool> MuteWrites { get; } = new();

        public void SetVolume(float volume)
        {
            Volume = volume;
            VolumeWrites.Add(volume);
        }

        public void SetMute(bool muted)
        {
            IsMuted = muted;
            MuteWrites.Add(muted);
        }
    }

    private sealed class FakeAudioSessionCatalog : IAudioSessionCatalog
    {
        private readonly List<IAudioSession> _sessions = new();

        public void Add(IAudioSession session) => _sessions.Add(session);

        public void Remove(string id) => _sessions.RemoveAll(session => session.Id == id);

        public IReadOnlyList<IAudioSession> ListSessions() => _sessions.ToArray();
    }

    private sealed class RecordingMixerView : IVolumeMixerView
    {
        public VolumeMixerViewModel? ViewModel { get; private set; }

        public int ShowCount { get; private set; }

        public int CloseCount { get; private set; }

        public void Show(VolumeMixerViewModel viewModel)
        {
            ArgumentNullException.ThrowIfNull(viewModel);
            ViewModel = viewModel;
            ShowCount++;
        }

        public void Close() => CloseCount++;
    }
}
