namespace Trayforge.Modules.ColorPicker;

/// <summary>
/// Writes copied color text to the clipboard.
/// </summary>
public interface IClipboard
{
    /// <summary>Replaces the clipboard contents with <paramref name="text"/>.</summary>
    void WriteText(string text);
}
