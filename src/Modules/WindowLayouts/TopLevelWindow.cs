namespace Trayforge.Modules.WindowLayouts;

/// <summary>
/// One visible top-level window. Bounds are screen pixels. A minimized window
/// keeps the bounds it would use when restored.
/// </summary>
public sealed record TopLevelWindow(
    string ProcessName,
    int Left,
    int Top,
    int Width,
    int Height,
    bool Minimized);
