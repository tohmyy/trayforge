using Trayforge.Core.Modules;

namespace Trayforge.Modules.KeepAwake;

/// <summary>
/// Prevents the computer from sleeping while the module is on.
/// The request lasts only as long as this process does: turning the module off,
/// or quitting Trayforge, clears it.
/// </summary>
public sealed class KeepAwakeModule : TrayModuleBase
{
    public const string ModuleId = "keep-awake";
    public const string DisplayName = "Keep Awake";
    public const string Summary = "Prevents the computer from sleeping while this module is on. The request ends when you turn the module off or quit Trayforge.";
    public const string KeepDisplayOnSetting = "keepDisplayOn";

    private readonly IPowerRequest _power;

    public KeepAwakeModule(IPowerRequest power)
        : base(ModuleId, DisplayName, Summary)
    {
        ArgumentNullException.ThrowIfNull(power);
        _power = power;
    }

    protected override void OnEnable(IModuleContext context) => Apply(context);

    protected override void OnDisable() => _power.Release();

    protected override void OnSettingsUpdated(IModuleContext context) => Apply(context);

    private void Apply(IModuleContext context)
    {
        var keepDisplayOn = context.Settings.GetBoolean(Id, KeepDisplayOnSetting, defaultValue: false);
        var requirements = AwakeRequirements.System;
        if (keepDisplayOn)
        {
            requirements |= AwakeRequirements.Display;
        }

        _power.Apply(requirements);
        context.Log.Info(
            Id,
            keepDisplayOn
                ? "Keeping the system and the display awake."
                : "Keeping the system awake. The display can still sleep.");
    }
}
