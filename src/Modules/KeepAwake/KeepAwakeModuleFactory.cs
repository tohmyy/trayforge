using Trayforge.Core.Modules;

namespace Trayforge.Modules.KeepAwake;

public sealed class KeepAwakeModuleFactory : IModuleFactory
{
    private readonly IPowerRequest _power;

    public KeepAwakeModuleFactory(IPowerRequest power)
    {
        ArgumentNullException.ThrowIfNull(power);
        _power = power;
    }

    public string Id => KeepAwakeModule.ModuleId;

    public string Name => KeepAwakeModule.DisplayName;

    public string Description => KeepAwakeModule.Summary;

    public ModuleSettingsSection SettingsSection { get; } = new(
        "Power",
        new[]
        {
            new SettingField(
                KeepAwakeModule.KeepDisplayOnSetting,
                "Keep the display on",
                "The system stays awake either way. Turn this on when the screen should stay on too.",
                SettingKind.Boolean)
        });

    public ITrayModule Create() => new KeepAwakeModule(_power);
}
