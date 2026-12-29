namespace Trayforge.Modules.WindowLayouts;

/// <summary>
/// A named snapshot of visible top-level windows.
/// </summary>
public sealed record WindowLayout(string Name, IReadOnlyList<SavedWindow> Windows);
