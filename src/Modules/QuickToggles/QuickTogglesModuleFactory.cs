using Trayforge.Core.Modules;

namespace Trayforge.Modules.QuickToggles;

public sealed class QuickTogglesModuleFactory : IModuleFactory
{
    private readonly QuickTogglesCommands _commands;

    public QuickTogglesModuleFactory(QuickTogglesCommands commands)
    {
        ArgumentNullException.ThrowIfNull(commands);
        _commands = commands;
    }

    public string Id => QuickTogglesModule.ModuleId;

    public string Name => QuickTogglesModule.DisplayName;

    public string Description => QuickTogglesModule.Summary;

    public ModuleSettingsSection SettingsSection { get; } = new(
        "Quick toggles",
        new[]
        {
            new SettingField(
                QuickTogglesModule.ShowAppThemeSetting,
                "Show the app theme toggle",
                "Hiding this item removes it from the tray menu and leaves AppsUseLightTheme as it is.",
                SettingKind.Boolean,
                boolDefault: true),
            new SettingField(
                QuickTogglesModule.ShowSystemThemeSetting,
                "Show the system theme toggle",
                "Hiding this item removes it from the tray menu and leaves SystemUsesLightTheme as it is.",
                SettingKind.Boolean,
                boolDefault: true)
        });

    public ITrayModule Create() => new QuickTogglesModule(_commands);
}
