using Trayforge.Core.Modules;
using Trayforge.Core.Tests.Support;
using Trayforge.Modules.KeepAwake;

namespace Trayforge.Core.Tests;

public class KeepAwakeModuleTests
{
    [Fact]
    public void Factory_metadata_matches_the_module()
    {
        var factory = new KeepAwakeModuleFactory(new RecordingPowerRequest());

        using var module = factory.Create();

        Assert.Equal(KeepAwakeModule.ModuleId, factory.Id);
        Assert.Equal("keep-awake", module.Id);
        Assert.Equal(factory.Name, module.Name);
        Assert.Equal(factory.Description, module.Description);
        Assert.Equal("Power", factory.SettingsSection.Title);
        Assert.Contains(factory.SettingsSection.Fields, field => field.Key == KeepAwakeModule.KeepDisplayOnSetting);
    }

    [Fact]
    public void Enable_requests_system_awake_and_the_display_option_adds_the_display()
    {
        var power = new RecordingPowerRequest();
        using var module = new KeepAwakeModule(power);
        var (settings, _) = SettingsFactory.Create();
        var context = Context(settings);

        module.Enable(context);

        Assert.Equal(AwakeRequirements.System, power.LastRequest);
        Assert.True(module.IsActive);

        settings.SetBoolean(KeepAwakeModule.ModuleId, KeepAwakeModule.KeepDisplayOnSetting, true);
        module.OnSettingsChanged();

        Assert.Equal(AwakeRequirements.System | AwakeRequirements.Display, power.LastRequest);
    }

    [Fact]
    public void Disable_and_dispose_clear_the_request_once()
    {
        var power = new RecordingPowerRequest();
        var module = new KeepAwakeModule(power);
        var (settings, _) = SettingsFactory.Create();
        module.Enable(Context(settings));

        module.Dispose();
        module.Dispose();

        Assert.Equal(1, power.ReleaseCount);
        Assert.Null(power.LastRequest);
        Assert.False(module.IsActive);
    }

    [Fact]
    public void Changing_settings_while_unloaded_does_not_touch_power_until_enable()
    {
        using var temp = new TempDirectory();
        var power = new RecordingPowerRequest();
        var registry = new ModuleRegistry();
        registry.Register(new KeepAwakeModuleFactory(power));
        var (settings, _) = SettingsFactory.Create();
        using var host = new ModuleHost(registry, settings, new ListModuleLog(), temp.Path);
        var controller = new ModuleController(host, settings);

        controller.SetBoolean(KeepAwakeModule.ModuleId, KeepAwakeModule.KeepDisplayOnSetting, true);
        Assert.Empty(power.Calls);

        controller.SetEnabled(KeepAwakeModule.ModuleId, true);
        Assert.Equal(AwakeRequirements.System | AwakeRequirements.Display, power.LastRequest);

        controller.SetBoolean(KeepAwakeModule.ModuleId, KeepAwakeModule.KeepDisplayOnSetting, false);
        Assert.Equal(AwakeRequirements.System, power.LastRequest);

        controller.SetEnabled(KeepAwakeModule.ModuleId, false);
        Assert.Null(power.LastRequest);
        Assert.Equal(1, power.ReleaseCount);
        Assert.False(settings.GetBoolean(KeepAwakeModule.ModuleId, KeepAwakeModule.KeepDisplayOnSetting, true));
        Assert.False(host.GetSnapshots().Single().IsLoaded);
    }

    private static ModuleContext Context(Settings.ISettingsService settings)
        => new(KeepAwakeModule.ModuleId, settings, new ListModuleLog(), Path.GetTempPath());
}
