namespace Trayforge.Modules.KeepAwake;

/// <summary>
/// Maps <see cref="AwakeRequirements"/> onto the bitmask <c>SetThreadExecutionState</c> expects.
/// <c>ES_CONTINUOUS</c> is always included so a new request replaces the previous one
/// instead of stacking with it. Clearing the request sends <c>ES_CONTINUOUS</c> alone.
/// </summary>
public static class ExecutionStateMapping
{
    public const uint Continuous = 0x80000000;
    public const uint SystemRequired = 0x00000001;
    public const uint DisplayRequired = 0x00000002;

    public static uint ClearValue => Continuous;

    public static uint ToNative(AwakeRequirements requirements)
    {
        var value = Continuous;
        if ((requirements & AwakeRequirements.System) != 0)
        {
            value |= SystemRequired;
        }

        if ((requirements & AwakeRequirements.Display) != 0)
        {
            value |= DisplayRequired;
        }

        return value;
    }
}
