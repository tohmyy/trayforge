using Trayforge.Core.Modules;
using Trayforge.Core.Shell;
using Trayforge.Core.Tests.Support;

namespace Trayforge.Core.Tests;

public class ModuleHostTests
{
    [Fact]
    public void Apply_creates_only_enabled_modules_and_a_second_apply_does_not_create_another()
    {
        var enabled = new FakeFactory("alpha", "Alpha", "Enabled module.");
        var disabled = new FakeFactory("beta", "Beta", "Disabled module.");
        using var host = Host(out var settings, enabled, disabled);
        settings.SetModuleEnabled("alpha", true);

        host.Apply();
        host.Apply();

        Assert.Equal(1, enabled.CreateCalls);
        Assert.Equal(0, disabled.CreateCalls);
        var snapshots = host.GetSnapshots();
        Assert.True(snapshots.Single(snapshot => snapshot.Id == "alpha").IsLoaded);
        Assert.True(snapshots.Single(snapshot => snapshot.Id == "alpha").IsActive);
        Assert.False(snapshots.Single(snapshot => snapshot.Id == "beta").IsLoaded);
    }

    [Fact]
    public void Disabling_disposes_the_module_and_enabling_again_creates_a_new_instance()
    {
        var instances = new List<FakeModule>();
        var factory = new FakeFactory("alpha", "Alpha", "Enabled module.", () =>
        {
            var module = new FakeModule("alpha", "Alpha", "Enabled module.");
            instances.Add(module);
            return module;
        });
        using var host = Host(out var settings, factory);
        settings.SetModuleEnabled("alpha", true);
        host.Apply();

        settings.SetModuleEnabled("alpha", false);
        host.Apply();

        Assert.Equal(1, instances[0].DisposeCalls);
        Assert.False(instances[0].IsActive);
        Assert.False(host.GetSnapshots().Single().IsLoaded);

        settings.SetModuleEnabled("alpha", true);
        host.Apply();

        Assert.Equal(2, instances.Count);
        Assert.NotSame(instances[0], instances[1]);
        Assert.True(instances[1].IsActive);
    }

    [Fact]
    public void A_failing_module_does_not_block_another_module()
    {
        FakeModule? failed = null;
        var bad = new FakeFactory("bad-one", "Bad", "Fails to start.", () =>
        {
            failed = new FakeModule("bad-one", "Bad", "Fails to start.") { ThrowOnEnable = true };
            return failed;
        });
        var good = new FakeFactory("good-one", "Good", "Starts cleanly.");
        using var host = Host(out var settings, bad, good);
        settings.SetModuleEnabled("bad-one", true);
        settings.SetModuleEnabled("good-one", true);

        host.Apply();

        var snapshots = host.GetSnapshots();
        var badSnapshot = snapshots.Single(snapshot => snapshot.Id == "bad-one");
        Assert.False(badSnapshot.IsLoaded);
        Assert.False(badSnapshot.IsActive);
        Assert.Equal("enable failed", badSnapshot.Fault);
        Assert.True(badSnapshot.IsEnabledInSettings);
        Assert.Equal(1, failed!.DisposeCalls);
        Assert.True(snapshots.Single(snapshot => snapshot.Id == "good-one").IsActive);
    }

    [Fact]
    public void Retry_starts_a_module_that_failed_once_and_leaves_the_others_alone()
    {
        var attempts = 0;
        FakeModule? failed = null;
        FakeModule? recovered = null;
        var flaky = new FakeFactory("flaky", "Flaky", "Fails once.", () =>
        {
            attempts++;
            var module = new FakeModule("flaky", "Flaky", "Fails once.");
            if (attempts == 1)
            {
                module.ThrowOnEnable = true;
                failed = module;
            }
            else
            {
                recovered = module;
            }

            return module;
        });
        var steady = new FakeFactory("steady", "Steady", "Already running.");
        var waiting = new FakeFactory("waiting", "Waiting", "Enabled, but not started.");
        using var host = Host(out var settings, flaky, steady, waiting);
        var controller = new ModuleController(host, settings);
        settings.SetModuleEnabled("flaky", true);
        settings.SetModuleEnabled("steady", true);
        host.Apply();
        settings.SetModuleEnabled("waiting", true);

        var before = host.GetSnapshots().Single(snapshot => snapshot.Id == "flaky");
        Assert.False(before.IsLoaded);
        Assert.False(before.IsActive);
        Assert.Equal("enable failed", before.Fault);
        Assert.Equal("Flaky (failed: enable failed)", TrayMenuLabel.Format(before));
        Assert.Equal(1, failed!.DisposeCalls);
        Assert.Equal(1, steady.CreateCalls);
        Assert.Equal(0, waiting.CreateCalls);

        var notifications = 0;
        controller.Changed += (_, _) => notifications++;
        controller.Retry("flaky");

        var after = controller.GetSnapshots().Single(snapshot => snapshot.Id == "flaky");
        Assert.True(after.IsLoaded);
        Assert.True(after.IsActive);
        Assert.Null(after.Fault);
        Assert.Equal("Flaky", TrayMenuLabel.Format(after));
        Assert.NotSame(failed, recovered);
        Assert.True(recovered!.IsActive);
        Assert.Equal(0, recovered.DisposeCalls);
        Assert.Equal(2, flaky.CreateCalls);
        Assert.Equal(1, steady.CreateCalls);
        Assert.Equal(0, waiting.CreateCalls);
        Assert.True(controller.GetSnapshots().Single(snapshot => snapshot.Id == "steady").IsActive);
        Assert.False(controller.GetSnapshots().Single(snapshot => snapshot.Id == "waiting").IsLoaded);
        Assert.Equal(1, notifications);

        controller.Retry("flaky");

        Assert.Equal(2, flaky.CreateCalls);
        Assert.Equal(1, steady.CreateCalls);
        Assert.Equal(0, waiting.CreateCalls);
        Assert.Equal(2, notifications);
    }

    [Fact]
    public void Retry_does_not_start_a_module_that_is_off_or_unknown()
    {
        var stopped = new FakeModule("alpha", "Alpha", "Stops badly.") { ThrowOnDisable = true };
        var factory = new FakeFactory("alpha", "Alpha", "Stops badly.", () => stopped);
        using var host = Host(out var settings, factory);
        settings.SetModuleEnabled("alpha", true);
        host.Apply();
        settings.SetModuleEnabled("alpha", false);
        host.Apply();

        host.Retry("alpha");
        host.Retry("not-installed");

        Assert.Equal(1, factory.CreateCalls);
        var snapshot = host.GetSnapshots().Single();
        Assert.False(snapshot.IsLoaded);
        Assert.False(snapshot.IsEnabledInSettings);
        Assert.Equal("disable failed", snapshot.Fault);
    }

    [Fact]
    public void Disable_failure_still_drops_the_module()
    {
        var module = new FakeModule("alpha", "Alpha", "Stops badly.") { ThrowOnDisable = true };
        var factory = new FakeFactory("alpha", "Alpha", "Stops badly.", () => module);
        using var host = Host(out var settings, factory);
        settings.SetModuleEnabled("alpha", true);
        host.Apply();

        settings.SetModuleEnabled("alpha", false);
        host.Apply();

        var snapshot = host.GetSnapshots().Single();
        Assert.False(snapshot.IsLoaded);
        Assert.Equal("disable failed", snapshot.Fault);
        Assert.Equal(1, module.DisposeCalls);
    }

    [Fact]
    public void Settings_changes_reach_only_a_running_module()
    {
        var module = new FakeModule("alpha", "Alpha", "Running.");
        var factory = new FakeFactory("alpha", "Alpha", "Running.", () => module);
        using var host = Host(out var settings, factory);

        host.NotifySettingsChanged("alpha");
        Assert.Equal(0, module.SettingsChangedCalls);
        Assert.Equal(0, factory.CreateCalls);

        settings.SetModuleEnabled("alpha", true);
        host.Apply();
        host.NotifySettingsChanged("alpha");

        Assert.Equal(1, module.SettingsChangedCalls);
    }

    [Fact]
    public void Start_stop_settings_changes_and_errors_are_recorded_newest_first()
    {
        var bad = new FakeFactory("bad-one", "Bad", "Fails to start.", () =>
            new FakeModule("bad-one", "Bad", "Fails to start.") { ThrowOnEnable = true });
        var alphaModule = new FakeModule("alpha", "Alpha", "Runs.")
        {
            ThrowOnDisable = true,
            DuringEnable = context => context.Log.Info(context.ModuleId, "alpha is up")
        };
        var alpha = new FakeFactory("alpha", "Alpha", "Runs.", () => alphaModule);
        var log = new ActivityLog(20);
        using var host = Host(out var settings, log, bad, alpha);
        settings.SetModuleEnabled("bad-one", true);
        settings.SetModuleEnabled("alpha", true);

        host.Apply();
        host.NotifySettingsChanged("alpha");
        settings.SetModuleEnabled("bad-one", false);
        settings.SetModuleEnabled("alpha", false);
        host.Apply();

        Assert.Equal(
            new[]
            {
                "alpha|Module failed while stopping. InvalidOperationException: disable failed|True",
                "alpha|Module stopped.|False",
                "alpha|Module settings changed.|False",
                "alpha|Module started.|False",
                "alpha|alpha is up|False",
                "bad-one|Module failed to start. InvalidOperationException: enable failed|True"
            },
            log.GetEntries().Select(entry => entry.ModuleId + "|" + entry.Message + "|" + entry.IsError).ToArray());

        var count = log.GetEntries().Count;
        host.NotifySettingsChanged("bad-one");
        host.NotifySettingsChanged("alpha");
        Assert.Equal(count, log.GetEntries().Count);
    }

    [Fact]
    public void Unknown_enabled_ids_are_reported_and_do_not_throw()
    {
        var log = new ListModuleLog();
        using var host = Host(out var settings, log, new FakeFactory("alpha", "Alpha", "Known."));
        settings.SetModuleEnabled("not-installed", true);

        host.Apply();

        Assert.Equal(new[] { "not-installed" }, host.UnknownEnabledModules.ToArray());
        Assert.Contains(log.Errors, error => error.ModuleId == "not-installed");
    }

    [Fact]
    public void Storage_directory_is_created_only_when_the_module_asks()
    {
        using var temp = new TempDirectory();
        FakeModule? module = null;
        var factory = new FakeFactory("alpha", "Alpha", "Stores files.", () =>
        {
            module = new FakeModule("alpha", "Alpha", "Stores files.");
            return module;
        });
        var (settings, _) = SettingsFactory.Create();
        settings.SetModuleEnabled("alpha", true);
        using var host = new ModuleHost(Registry(factory), settings, new ListModuleLog(), temp.Path);

        host.Apply();

        var expected = Path.Combine(temp.Path, "alpha");
        Assert.False(Directory.Exists(expected));
        var created = module!.LastContext!.PrepareStorageDirectory();
        Assert.Equal(expected, created);
        Assert.True(Directory.Exists(expected));
    }

    [Fact]
    public void Dispose_stops_running_modules_and_is_idempotent()
    {
        var module = new FakeModule("alpha", "Alpha", "Running.");
        var factory = new FakeFactory("alpha", "Alpha", "Running.", () => module);
        var host = Host(out var settings, factory);
        settings.SetModuleEnabled("alpha", true);
        host.Apply();

        host.Dispose();
        host.Dispose();

        Assert.False(module.IsActive);
        Assert.Equal(1, module.DisableCalls);
        Assert.Throws<ObjectDisposedException>(() => host.Apply());
    }

    private static ModuleHost Host(out Settings.SettingsService settings, params IModuleFactory[] factories)
        => Host(out settings, new ListModuleLog(), factories);

    private static ModuleHost Host(
        out Settings.SettingsService settings,
        IModuleLog log,
        params IModuleFactory[] factories)
    {
        var (service, _) = SettingsFactory.Create();
        settings = service;
        return new ModuleHost(Registry(factories), settings, log, Path.Combine(Path.GetTempPath(), "trayforge-unused"));
    }

    private static ModuleRegistry Registry(params IModuleFactory[] factories)
    {
        var registry = new ModuleRegistry();
        foreach (var factory in factories)
        {
            registry.Register(factory);
        }

        return registry;
    }
}
