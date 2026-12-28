using System.Text.Json;
using Trayforge.Core.Modules;
using Trayforge.Core.Tests.Support;
using Trayforge.Modules.VolumeMixer;

namespace Trayforge.Core.Tests;

public class VolumeMemoryTests
{
    [Fact]
    public void Remember_persists_volume_and_mute_per_process_name()
    {
        using var temp = new TempDirectory();
        var store = VolumeMemoryStore.Load(temp.Path);

        store.Remember("chrome", 0.25f, muted: true);
        store.Remember("spotify", 0.75f, muted: false);

        Assert.True(store.TryGet("chrome", out var chrome));
        Assert.Equal("chrome", chrome.ProcessName);
        Assert.Equal(0.25f, chrome.Volume);
        Assert.True(chrome.Muted);
        Assert.True(store.TryGet("spotify", out var spotify));
        Assert.Equal(0.75f, spotify.Volume);
        Assert.False(spotify.Muted);
        Assert.Empty(Directory.GetFiles(temp.Path, "*.tmp"));

        var path = Path.Combine(temp.Path, VolumeMemoryStore.FileName);
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        Assert.Equal(1, document.RootElement.GetProperty("version").GetInt32());

        var loaded = VolumeMemoryStore.Load(temp.Path);
        Assert.True(loaded.TryGet("chrome", out var reloaded));
        Assert.Equal(0.25f, reloaded.Volume);
        Assert.True(reloaded.Muted);
        Assert.Null(loaded.LoadProblem);
    }

    [Fact]
    public void Remember_replaces_the_previous_state_for_the_same_process()
    {
        using var temp = new TempDirectory();
        var store = VolumeMemoryStore.Load(temp.Path);
        store.Remember("chrome", 0.25f, muted: false);

        store.Remember("Chrome", 0.5f, muted: true);

        Assert.True(store.TryGet("chrome", out var memory));
        Assert.Equal(0.5f, memory.Volume);
        Assert.True(memory.Muted);
        Assert.False(store.TryGet("discord", out _));
    }

    [Fact]
    public void A_missing_file_means_no_memory_yet()
    {
        using var temp = new TempDirectory();
        var store = VolumeMemoryStore.Load(temp.Path);

        Assert.False(store.TryGet("chrome", out _));
        Assert.False(File.Exists(Path.Combine(temp.Path, VolumeMemoryStore.FileName)));
        Assert.Null(store.LoadProblem);
    }

    [Fact]
    public void Reapply_sets_volume_and_mute_on_a_new_session()
    {
        using var temp = new TempDirectory();
        var store = VolumeMemoryStore.Load(temp.Path);
        store.Remember("chrome", 0.25f, muted: true);
        var memory = new VolumeMemory(store);
        var session = new FakeAudioSession("s2", "chrome", volume: 1f, muted: false);
        var model = new VolumeSession(session);

        var applied = memory.Reapply(model);

        Assert.True(applied);
        Assert.Equal(0.25f, session.Volume);
        Assert.True(session.IsMuted);
        Assert.Equal(new[] { 0.25f }, session.VolumeWrites);
        Assert.Equal(new[] { true }, session.MuteWrites);
        Assert.Equal(0.25f, model.Volume);
        Assert.True(model.IsMuted);
    }

    [Fact]
    public void Reapply_leaves_a_session_alone_when_there_is_no_memory_yet()
    {
        using var temp = new TempDirectory();
        var memory = new VolumeMemory(VolumeMemoryStore.Load(temp.Path));
        var session = new FakeAudioSession("s1", "chrome", volume: 0.8f, muted: false);
        var model = new VolumeSession(session);

        var applied = memory.Reapply(model);

        Assert.False(applied);
        Assert.Equal(0.8f, session.Volume);
        Assert.False(session.IsMuted);
        Assert.Empty(session.VolumeWrites);
        Assert.Empty(session.MuteWrites);
        Assert.Equal(0.8f, model.Volume);
        Assert.False(model.IsMuted);
    }

    [Fact]
    public void View_model_reapplies_memory_when_a_matching_session_appears()
    {
        using var temp = new TempDirectory();
        var store = VolumeMemoryStore.Load(temp.Path);
        store.Remember("chrome", 0.4f, muted: true);
        var catalog = new FakeAudioSessionCatalog();
        var viewModel = new VolumeMixerViewModel(catalog, new VolumeMemory(store));
        viewModel.Refresh();

        var chrome = new FakeAudioSession("s1", "chrome", volume: 1f, muted: false);
        catalog.Add(chrome);
        viewModel.Refresh();

        var listed = Assert.Single(viewModel.Sessions);
        Assert.Equal("chrome", listed.ProcessName);
        Assert.Equal(0.4f, listed.Volume);
        Assert.True(listed.IsMuted);
        Assert.Equal(0.4f, chrome.Volume);
        Assert.True(chrome.IsMuted);
        Assert.Equal(new[] { 0.4f }, chrome.VolumeWrites);
        Assert.Equal(new[] { true }, chrome.MuteWrites);
    }

    [Fact]
    public void View_model_leaves_a_new_session_alone_when_there_is_no_memory_yet()
    {
        using var temp = new TempDirectory();
        var catalog = new FakeAudioSessionCatalog();
        var chrome = new FakeAudioSession("s1", "chrome", volume: 0.8f, muted: false);
        catalog.Add(chrome);
        var viewModel = new VolumeMixerViewModel(catalog, new VolumeMemory(VolumeMemoryStore.Load(temp.Path)));

        viewModel.Refresh();

        var listed = Assert.Single(viewModel.Sessions);
        Assert.Equal(0.8f, listed.Volume);
        Assert.False(listed.IsMuted);
        Assert.Empty(chrome.VolumeWrites);
        Assert.Empty(chrome.MuteWrites);
    }

    [Fact]
    public void Slider_and_mute_changes_are_remembered_for_the_process_name()
    {
        using var temp = new TempDirectory();
        var store = VolumeMemoryStore.Load(temp.Path);
        var chrome = new FakeAudioSession("s1", "chrome", volume: 0.8f, muted: false);
        var catalog = new FakeAudioSessionCatalog();
        catalog.Add(chrome);
        var viewModel = new VolumeMixerViewModel(catalog, new VolumeMemory(store));
        viewModel.Refresh();

        viewModel.SetVolumePercent("s1", 35);
        viewModel.ToggleMute("s1");

        var loaded = VolumeMemoryStore.Load(temp.Path);
        Assert.True(loaded.TryGet("chrome", out var memory));
        Assert.Equal(0.35f, memory.Volume);
        Assert.True(memory.Muted);
    }

    [Fact]
    public void Refresh_does_not_reapply_memory_to_a_session_that_is_already_listed()
    {
        using var temp = new TempDirectory();
        var store = VolumeMemoryStore.Load(temp.Path);
        store.Remember("chrome", 0.4f, muted: false);
        var chrome = new FakeAudioSession("s1", "chrome", volume: 1f, muted: false);
        var catalog = new FakeAudioSessionCatalog();
        catalog.Add(chrome);
        var viewModel = new VolumeMixerViewModel(catalog, new VolumeMemory(store));
        viewModel.Refresh();
        chrome.VolumeWrites.Clear();
        chrome.MuteWrites.Clear();

        chrome.SetVolume(0.9f);
        chrome.SetMute(true);
        viewModel.Refresh();

        Assert.Equal(0.9f, chrome.Volume);
        Assert.True(chrome.IsMuted);
        Assert.Equal(new[] { 0.9f }, chrome.VolumeWrites);
        Assert.Equal(new[] { true }, chrome.MuteWrites);
        Assert.Equal(0.9f, Assert.Single(viewModel.Sessions).Volume);
    }

    [Fact]
    public void Enable_reapplies_saved_memory_to_a_session_that_is_already_playing()
    {
        using var temp = new TempDirectory();
        var store = VolumeMemoryStore.Load(temp.Path);
        store.Remember("chrome", 0.2f, muted: true);
        var chrome = new FakeAudioSession("s1", "chrome", volume: 1f, muted: false);
        var catalog = new FakeAudioSessionCatalog();
        catalog.Add(chrome);
        var view = new RecordingMixerView();
        var (settings, _) = SettingsFactory.Create();
        var log = new ListModuleLog();
        using var module = new VolumeMixerModule(catalog, view);

        module.Enable(new ModuleContext(VolumeMixerModule.ModuleId, settings, log, temp.Path));

        Assert.True(module.IsActive);
        Assert.Equal(0.2f, chrome.Volume);
        Assert.True(chrome.IsMuted);
        Assert.Equal(0.2f, Assert.Single(view.ViewModel!.Sessions).Volume);
        Assert.True(view.ViewModel.Sessions[0].IsMuted);
        Assert.Empty(log.Errors);
    }

    [Fact]
    public void An_unreadable_memory_file_is_kept_aside_and_treated_as_no_memory()
    {
        using var temp = new TempDirectory();
        var path = Path.Combine(temp.Path, VolumeMemoryStore.FileName);
        File.WriteAllText(path, "{not json");

        var store = VolumeMemoryStore.Load(temp.Path);

        Assert.False(store.TryGet("chrome", out _));
        Assert.False(File.Exists(path));
        Assert.True(File.Exists(Path.Combine(temp.Path, VolumeMemoryStore.UnreadableFileName)));
        Assert.Contains("kept aside", store.LoadProblem, StringComparison.OrdinalIgnoreCase);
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

        public IReadOnlyList<IAudioSession> ListSessions() => _sessions.ToArray();
    }

    private sealed class RecordingMixerView : IVolumeMixerView
    {
        public VolumeMixerViewModel? ViewModel { get; private set; }

        public void Show(VolumeMixerViewModel viewModel)
        {
            ArgumentNullException.ThrowIfNull(viewModel);
            ViewModel = viewModel;
        }

        public void Close()
        {
        }
    }
}
