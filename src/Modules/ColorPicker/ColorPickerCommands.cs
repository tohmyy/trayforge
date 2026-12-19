namespace Trayforge.Modules.ColorPicker;

/// <summary>
/// The tray command for the color picker.
/// <see cref="IsAvailable"/> is true only while the module is enabled, and
/// <see cref="Pick"/> does nothing while it is false.
/// A cancelled pick leaves the clipboard and the recent list as they were.
/// </summary>
public sealed class ColorPickerCommands
{
    private readonly IEyedropper _eyedropper;
    private readonly IScreenPixelReader _reader;
    private readonly IClipboard _clipboard;
    private readonly ColorPickerStore _store;
    private bool _picking;

    public ColorPickerCommands(
        IEyedropper eyedropper,
        IScreenPixelReader reader,
        IClipboard clipboard,
        ColorPickerStore store)
    {
        ArgumentNullException.ThrowIfNull(eyedropper);
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(clipboard);
        ArgumentNullException.ThrowIfNull(store);
        _eyedropper = eyedropper;
        _reader = reader;
        _clipboard = clipboard;
        _store = store;
    }

    public bool IsAvailable { get; private set; }

    internal void SetAvailable(bool available) => IsAvailable = available;

    /// <summary>
    /// Samples one pixel, copies its hex color, and remembers it.
    /// Returns the hex color, or null when the module is off, a pick is already open, or the user cancels.
    /// </summary>
    public string? Pick()
    {
        if (!IsAvailable || _picking)
        {
            return null;
        }

        _picking = true;
        try
        {
            var hex = ColorPick.Sample(_eyedropper, _reader);
            if (hex is null)
            {
                return null;
            }

            _clipboard.WriteText(hex);
            _store.Remember(hex);
            return hex;
        }
        finally
        {
            _picking = false;
        }
    }
}
