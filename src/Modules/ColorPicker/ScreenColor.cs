namespace Trayforge.Modules.ColorPicker;

/// <summary>
/// One screen pixel as red, green, and blue. Alpha is not part of a sampled pixel.
/// </summary>
public readonly record struct ScreenColor(byte R, byte G, byte B);
