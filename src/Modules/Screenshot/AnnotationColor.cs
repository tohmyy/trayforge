namespace Trayforge.Modules.Screenshot;

/// <summary>
/// An opaque RGB color used by annotation marks.
/// </summary>
public readonly record struct AnnotationColor(byte R, byte G, byte B)
{
    /// <summary>The tray accent, used when a mark does not name a color.</summary>
    public static AnnotationColor Default { get; } = new(0xC4, 0x55, 0x1A);
}
