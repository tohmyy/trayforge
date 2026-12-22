namespace Trayforge.Modules.Screenshot;

/// <summary>
/// A point in capture pixels. The origin is the top-left of the bitmap.
/// </summary>
public readonly record struct AnnotationPoint(int X, int Y);
