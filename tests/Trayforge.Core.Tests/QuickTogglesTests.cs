using Trayforge.Core.Modules;
using Trayforge.Core.Tests.Support;
using Trayforge.Modules.QuickToggles;

namespace Trayforge.Core.Tests;

public class QuickTogglesTests
{
    [Fact]
    public void Factory_metadata_matches_the_module()
    {
        var commands = new QuickTogglesCommands(new FakeThemeRegistry());
        var factory = new QuickTogglesModuleFactory(commands);

        using var module = factory.Create();

        Assert.Equal(QuickTogglesModule.ModuleId, factory.Id);
        Assert.Equal("quick-toggles", module.Id);
        Assert.Equal("Quick toggles", module.Name);
        Assert.Equal(factory.Name, module.Name);
        Assert.Equal(factory.Description, module.Description);
        Assert.Equal("Quick toggles", factory.SettingsSection.Title);
        Assert.Empty(factory.SettingsSection.Fields);
        Assert.Empty(factory.SettingsSection.Actions);
    }

    [Fact]
    public void Apps_use_light_theme_on_reads_as_light()
    {
        var registry = new FakeThemeRegistry();
        registry.SetDword(AppsLightTheme.ValueName, 1);

        Assert.True(AppsLightTheme.IsLight(registry));
        Assert.Equal(1, registry.GetDword(AppsLightTheme.ValueName));
    }

    [Fact]
    public void Apps_use_light_theme_off_reads_as_dark()
    {
        var registry = new FakeThemeRegistry();
        registry.SetDword(AppsLightTheme.ValueName, 0);

        Assert.False(AppsLightTheme.IsLight(registry));
        Assert.Equal(0, registry.GetDword(AppsLightTheme.ValueName));
    }

    [Fact]
    public void A_missing_AppsUseLightTheme_value_is_treated_as_light()
    {
        var registry = new FakeThemeRegistry();
        registry.SetDword("SystemUsesLightTheme", 0);

        Assert.Null(registry.GetDword(AppsLightTheme.ValueName));
        Assert.True(AppsLightTheme.IsLight(registry));
        Assert.Equal(0, registry.GetDword("SystemUsesLightTheme"));
    }

    [Fact]
    public void Writing_light_and_dark_stores_the_current_user_dword()
    {
        var registry = new FakeThemeRegistry();
        registry.SetDword("OtherTheme", 7);

        AppsLightTheme.SetLight(registry, light: false);

        Assert.False(AppsLightTheme.IsLight(registry));
        Assert.Equal(0, registry.GetDword(AppsLightTheme.ValueName));
        Assert.Equal(7, registry.GetDword("OtherTheme"));

        AppsLightTheme.SetLight(registry, light: true);

        Assert.True(AppsLightTheme.IsLight(registry));
        Assert.Equal(1, registry.GetDword(AppsLightTheme.ValueName));
        Assert.Equal(7, registry.GetDword("OtherTheme"));
    }

    [Fact]
    public void Toggle_flips_light_dark_and_a_missing_value()
    {
        var light = new FakeThemeRegistry();
        light.SetDword(AppsLightTheme.ValueName, 1);
        AppsLightTheme.Toggle(light);
        Assert.False(AppsLightTheme.IsLight(light));
        Assert.Equal(0, light.GetDword(AppsLightTheme.ValueName));

        var dark = new FakeThemeRegistry();
        dark.SetDword(AppsLightTheme.ValueName, 0);
        AppsLightTheme.Toggle(dark);
        Assert.True(AppsLightTheme.IsLight(dark));
        Assert.Equal(1, dark.GetDword(AppsLightTheme.ValueName));

        var missing = new FakeThemeRegistry();
        AppsLightTheme.Toggle(missing);
        Assert.False(AppsLightTheme.IsLight(missing));
        Assert.Equal(0, missing.GetDword(AppsLightTheme.ValueName));
    }

    [Fact]
    public void Menu_label_shows_the_current_app_theme()
    {
        var registry = new FakeThemeRegistry();
        var commands = new QuickTogglesCommands(registry);
        using var module = Enable(commands);

        Assert.Equal("App theme: Light", commands.AppThemeMenuLabel);

        registry.SetDword(AppsLightTheme.ValueName, 0);
        Assert.Equal("App theme: Dark", commands.AppThemeMenuLabel);

        registry.SetDword(AppsLightTheme.ValueName, 1);
        Assert.Equal("App theme: Light", commands.AppThemeMenuLabel);
        Assert.True(module.IsActive);
    }

    [Fact]
    public void Tray_command_toggles_only_while_the_module_is_enabled()
    {
        var registry = new FakeThemeRegistry();
        registry.SetDword(AppsLightTheme.ValueName, 1);
        var commands = new QuickTogglesCommands(registry);
        using var module = new QuickTogglesModule(commands);
        var (settings, _) = SettingsFactory.Create();
        var log = new ListModuleLog();
        var context = new ModuleContext(QuickTogglesModule.ModuleId, settings, log, "memory://quick-toggles");

        Assert.False(commands.IsAvailable);
        commands.ToggleAppTheme();
        Assert.Equal(1, registry.GetDword(AppsLightTheme.ValueName));

        module.Enable(context);

        Assert.True(commands.IsAvailable);
        Assert.True(module.IsActive);
        Assert.Contains(log.Infos, entry => entry.Message.Contains("tray menu", StringComparison.Ordinal));
        Assert.Equal("App theme: Light", commands.AppThemeMenuLabel);
        commands.ToggleAppTheme();
        Assert.Equal(0, registry.GetDword(AppsLightTheme.ValueName));
        Assert.Equal("App theme: Dark", commands.AppThemeMenuLabel);

        module.Disable();
        module.Disable();

        Assert.False(commands.IsAvailable);
        Assert.False(module.IsActive);
        commands.ToggleAppTheme();
        Assert.Equal(0, registry.GetDword(AppsLightTheme.ValueName));
    }

    [Fact]
    public void Enable_reads_the_theme_and_does_not_write_the_registry()
    {
        var registry = new FakeThemeRegistry();
        var commands = new QuickTogglesCommands(registry);
        using var module = Enable(commands);

        Assert.True(module.IsActive);
        Assert.Null(registry.GetDword(AppsLightTheme.ValueName));
        Assert.Equal(0, registry.SetCount);
        Assert.Equal("App theme: Light", commands.AppThemeMenuLabel);
    }

    private static QuickTogglesModule Enable(QuickTogglesCommands commands)
    {
        var module = new QuickTogglesModule(commands);
        var (settings, _) = SettingsFactory.Create();
        var log = new ListModuleLog();
        module.Enable(new ModuleContext(QuickTogglesModule.ModuleId, settings, log, "memory://quick-toggles"));
        return module;
    }

    private sealed class FakeThemeRegistry : IThemeRegistry
    {
        private readonly Dictionary<string, int> _values = new(StringComparer.OrdinalIgnoreCase);

        public int SetCount { get; private set; }

        public int? GetDword(string valueName)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(valueName);
            return _values.TryGetValue(valueName, out var value) ? value : null;
        }

        public void SetDword(string valueName, int value)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(valueName);
            SetCount++;
            _values[valueName] = value;
        }
    }
}
