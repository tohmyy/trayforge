using Trayforge.Core.Modules;
using Trayforge.Core.Settings;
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
        Assert.Equal(
            new[] { QuickTogglesModule.ShowAppThemeSetting, QuickTogglesModule.ShowSystemThemeSetting },
            factory.SettingsSection.Fields.Select(field => field.Key).ToArray());
        Assert.All(factory.SettingsSection.Fields, field =>
        {
            Assert.Equal(SettingKind.Boolean, field.Kind);
            Assert.True(field.BoolDefault);
        });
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

    [Fact]
    public void System_uses_light_theme_on_reads_as_light()
    {
        var registry = new FakeThemeRegistry();
        registry.SetDword(SystemLightTheme.ValueName, 1);

        Assert.True(SystemLightTheme.IsLight(registry));
        Assert.Equal(1, registry.GetDword(SystemLightTheme.ValueName));
    }

    [Fact]
    public void System_uses_light_theme_off_reads_as_dark()
    {
        var registry = new FakeThemeRegistry();
        registry.SetDword(SystemLightTheme.ValueName, 0);

        Assert.False(SystemLightTheme.IsLight(registry));
        Assert.Equal(0, registry.GetDword(SystemLightTheme.ValueName));
    }

    [Fact]
    public void A_missing_SystemUsesLightTheme_value_is_treated_as_light()
    {
        var registry = new FakeThemeRegistry();
        registry.SetDword(AppsLightTheme.ValueName, 0);

        Assert.Null(registry.GetDword(SystemLightTheme.ValueName));
        Assert.True(SystemLightTheme.IsLight(registry));
        Assert.Equal(0, registry.GetDword(AppsLightTheme.ValueName));
    }

    [Fact]
    public void Writing_system_light_and_dark_stores_the_current_user_dword()
    {
        var registry = new FakeThemeRegistry();
        registry.SetDword(AppsLightTheme.ValueName, 1);

        SystemLightTheme.SetLight(registry, light: false);

        Assert.False(SystemLightTheme.IsLight(registry));
        Assert.Equal(0, registry.GetDword(SystemLightTheme.ValueName));
        Assert.Equal(1, registry.GetDword(AppsLightTheme.ValueName));

        SystemLightTheme.SetLight(registry, light: true);

        Assert.True(SystemLightTheme.IsLight(registry));
        Assert.Equal(1, registry.GetDword(SystemLightTheme.ValueName));
        Assert.Equal(1, registry.GetDword(AppsLightTheme.ValueName));
    }

    [Fact]
    public void System_toggle_flips_light_dark_and_a_missing_value()
    {
        var light = new FakeThemeRegistry();
        light.SetDword(SystemLightTheme.ValueName, 1);
        SystemLightTheme.Toggle(light);
        Assert.False(SystemLightTheme.IsLight(light));
        Assert.Equal(0, light.GetDword(SystemLightTheme.ValueName));

        var dark = new FakeThemeRegistry();
        dark.SetDword(SystemLightTheme.ValueName, 0);
        SystemLightTheme.Toggle(dark);
        Assert.True(SystemLightTheme.IsLight(dark));
        Assert.Equal(1, dark.GetDword(SystemLightTheme.ValueName));

        var missing = new FakeThemeRegistry();
        SystemLightTheme.Toggle(missing);
        Assert.False(SystemLightTheme.IsLight(missing));
        Assert.Equal(0, missing.GetDword(SystemLightTheme.ValueName));
    }

    [Fact]
    public void Menu_model_shows_both_toggles_with_the_current_theme()
    {
        var registry = new FakeThemeRegistry();
        registry.SetDword(AppsLightTheme.ValueName, 1);
        registry.SetDword(SystemLightTheme.ValueName, 0);
        var commands = new QuickTogglesCommands(registry);
        using var module = Enable(commands);

        Assert.Equal(
            new[] { "App theme: Light", "System theme: Dark" },
            commands.MenuItems.Select(item => item.Label).ToArray());
        Assert.Equal(
            new[] { QuickTogglesMenu.AppThemeId, QuickTogglesMenu.SystemThemeId },
            commands.MenuItems.Select(item => item.Id).ToArray());
        Assert.Equal("System theme: Dark", commands.SystemThemeMenuLabel);
        Assert.True(module.IsActive);
    }

    [Fact]
    public void System_tray_command_toggles_only_the_system_theme_while_enabled()
    {
        var registry = new FakeThemeRegistry();
        registry.SetDword(AppsLightTheme.ValueName, 1);
        registry.SetDword(SystemLightTheme.ValueName, 1);
        var commands = new QuickTogglesCommands(registry);
        using var module = new QuickTogglesModule(commands);
        var (settings, _) = SettingsFactory.Create();
        var log = new ListModuleLog();
        var context = new ModuleContext(QuickTogglesModule.ModuleId, settings, log, "memory://quick-toggles");

        commands.ToggleSystemTheme();
        Assert.Equal(1, registry.GetDword(SystemLightTheme.ValueName));
        Assert.Equal(1, registry.GetDword(AppsLightTheme.ValueName));

        module.Enable(context);

        commands.ToggleSystemTheme();
        Assert.Equal(0, registry.GetDword(SystemLightTheme.ValueName));
        Assert.Equal(1, registry.GetDword(AppsLightTheme.ValueName));
        Assert.Equal("System theme: Dark", commands.SystemThemeMenuLabel);
        Assert.Equal("App theme: Light", commands.AppThemeMenuLabel);

        module.Disable();
        commands.ToggleSystemTheme();
        Assert.Equal(0, registry.GetDword(SystemLightTheme.ValueName));
        Assert.Empty(commands.MenuItems);
    }

    [Fact]
    public void Hiding_the_app_theme_toggle_removes_it_from_the_menu_without_writing_the_registry()
    {
        var registry = new FakeThemeRegistry();
        registry.SetDword(AppsLightTheme.ValueName, 0);
        registry.SetDword(SystemLightTheme.ValueName, 1);
        var writesBeforeHide = registry.SetCount;
        var commands = new QuickTogglesCommands(registry);
        var (settings, _) = SettingsFactory.Create();
        using var module = Enable(commands, settings);

        Assert.Contains(commands.MenuItems, item => item.Id == QuickTogglesMenu.AppThemeId);

        settings.SetBoolean(QuickTogglesModule.ModuleId, QuickTogglesModule.ShowAppThemeSetting, false);
        module.OnSettingsChanged();

        Assert.DoesNotContain(commands.MenuItems, item => item.Id == QuickTogglesMenu.AppThemeId);
        Assert.Contains(commands.MenuItems, item => item.Id == QuickTogglesMenu.SystemThemeId);
        Assert.Equal(new[] { "System theme: Light" }, commands.MenuItems.Select(item => item.Label).ToArray());
        Assert.Equal(0, registry.GetDword(AppsLightTheme.ValueName));
        Assert.Equal(1, registry.GetDword(SystemLightTheme.ValueName));
        Assert.Equal(writesBeforeHide, registry.SetCount);

        commands.ToggleAppTheme();
        Assert.Equal(0, registry.GetDword(AppsLightTheme.ValueName));
        Assert.Equal(writesBeforeHide, registry.SetCount);
    }

    [Fact]
    public void Hiding_the_system_theme_toggle_removes_it_from_the_menu_without_writing_the_registry()
    {
        var registry = new FakeThemeRegistry();
        registry.SetDword(AppsLightTheme.ValueName, 1);
        registry.SetDword(SystemLightTheme.ValueName, 0);
        var writesBeforeHide = registry.SetCount;
        var commands = new QuickTogglesCommands(registry);
        var (settings, _) = SettingsFactory.Create();
        using var module = Enable(commands, settings);

        Assert.Contains(commands.MenuItems, item => item.Id == QuickTogglesMenu.SystemThemeId);

        settings.SetBoolean(QuickTogglesModule.ModuleId, QuickTogglesModule.ShowSystemThemeSetting, false);
        module.OnSettingsChanged();

        Assert.DoesNotContain(commands.MenuItems, item => item.Id == QuickTogglesMenu.SystemThemeId);
        Assert.Contains(commands.MenuItems, item => item.Id == QuickTogglesMenu.AppThemeId);
        Assert.Equal(new[] { "App theme: Light" }, commands.MenuItems.Select(item => item.Label).ToArray());
        Assert.Equal(1, registry.GetDword(AppsLightTheme.ValueName));
        Assert.Equal(0, registry.GetDword(SystemLightTheme.ValueName));
        Assert.Equal(writesBeforeHide, registry.SetCount);

        commands.ToggleSystemTheme();
        Assert.Equal(0, registry.GetDword(SystemLightTheme.ValueName));
        Assert.Equal(writesBeforeHide, registry.SetCount);
    }

    [Fact]
    public void Enable_honors_saved_hide_settings_and_does_not_write_the_registry()
    {
        var registry = new FakeThemeRegistry();
        var commands = new QuickTogglesCommands(registry);
        var (settings, _) = SettingsFactory.Create();
        settings.SetBoolean(QuickTogglesModule.ModuleId, QuickTogglesModule.ShowAppThemeSetting, false);
        settings.SetBoolean(QuickTogglesModule.ModuleId, QuickTogglesModule.ShowSystemThemeSetting, false);
        using var module = Enable(commands, settings);

        Assert.True(module.IsActive);
        Assert.Empty(commands.MenuItems);
        Assert.Equal(0, registry.SetCount);
        Assert.Null(registry.GetDword(AppsLightTheme.ValueName));
        Assert.Null(registry.GetDword(SystemLightTheme.ValueName));
    }

    [Fact]
    public void Showing_a_hidden_toggle_again_restores_it_on_the_menu()
    {
        var registry = new FakeThemeRegistry();
        var commands = new QuickTogglesCommands(registry);
        var (settings, _) = SettingsFactory.Create();
        using var module = Enable(commands, settings);

        settings.SetBoolean(QuickTogglesModule.ModuleId, QuickTogglesModule.ShowSystemThemeSetting, false);
        module.OnSettingsChanged();
        Assert.Equal(new[] { QuickTogglesMenu.AppThemeId }, commands.MenuItems.Select(item => item.Id).ToArray());

        settings.SetBoolean(QuickTogglesModule.ModuleId, QuickTogglesModule.ShowSystemThemeSetting, true);
        module.OnSettingsChanged();
        Assert.Equal(
            new[] { QuickTogglesMenu.AppThemeId, QuickTogglesMenu.SystemThemeId },
            commands.MenuItems.Select(item => item.Id).ToArray());
        Assert.Equal(0, registry.SetCount);
    }

    private static QuickTogglesModule Enable(QuickTogglesCommands commands, SettingsService? settings = null)
    {
        var module = new QuickTogglesModule(commands);
        settings ??= SettingsFactory.Create().Service;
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
