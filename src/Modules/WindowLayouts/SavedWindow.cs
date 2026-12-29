namespace Trayforge.Modules.WindowLayouts;

/// <summary>
/// One window recorded in a saved layout: process name, bounds, and whether it was minimized.
/// </summary>
public sealed record SavedWindow(
    string ProcessName,
    int Left,
    int Top,
    int Width,
    int Height,
    bool Minimized);
