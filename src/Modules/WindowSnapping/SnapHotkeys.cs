namespace Trayforge.Modules.WindowSnapping;

/// <summary>
/// Default snap hotkeys. Ctrl+Alt is used so the bindings stay clear of Windows
/// Win+Arrow snap. Numbers follow reading order: 1 top-left, 2 top-right,
/// 3 bottom-left, 4 bottom-right.
/// </summary>
public static class SnapHotkeys
{
    public const string LeftHalf = "Ctrl+Alt+Left";
    public const string RightHalf = "Ctrl+Alt+Right";
    public const string TopLeftQuarter = "Ctrl+Alt+1";
    public const string TopRightQuarter = "Ctrl+Alt+2";
    public const string BottomLeftQuarter = "Ctrl+Alt+3";
    public const string BottomRightQuarter = "Ctrl+Alt+4";

    public static string Describe(SnapTarget target) => target switch
    {
        SnapTarget.LeftHalf => LeftHalf,
        SnapTarget.RightHalf => RightHalf,
        SnapTarget.TopLeftQuarter => TopLeftQuarter,
        SnapTarget.TopRightQuarter => TopRightQuarter,
        SnapTarget.BottomLeftQuarter => BottomLeftQuarter,
        SnapTarget.BottomRightQuarter => BottomRightQuarter,
        _ => throw new ArgumentOutOfRangeException(nameof(target), target, "Unknown snap target.")
    };

    public static string TrayLabel(SnapTarget target) => target switch
    {
        SnapTarget.LeftHalf => "Snap left half",
        SnapTarget.RightHalf => "Snap right half",
        SnapTarget.TopLeftQuarter => "Snap top-left quarter",
        SnapTarget.TopRightQuarter => "Snap top-right quarter",
        SnapTarget.BottomLeftQuarter => "Snap bottom-left quarter",
        SnapTarget.BottomRightQuarter => "Snap bottom-right quarter",
        _ => throw new ArgumentOutOfRangeException(nameof(target), target, "Unknown snap target.")
    };

    public static IReadOnlyList<SnapTarget> All { get; } =
    [
        SnapTarget.LeftHalf,
        SnapTarget.RightHalf,
        SnapTarget.TopLeftQuarter,
        SnapTarget.TopRightQuarter,
        SnapTarget.BottomLeftQuarter,
        SnapTarget.BottomRightQuarter
    ];
}
