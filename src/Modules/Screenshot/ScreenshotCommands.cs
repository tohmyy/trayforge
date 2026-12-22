namespace Trayforge.Modules.Screenshot;

/// <summary>
/// The tray commands for screenshot capture.
/// <see cref="IsAvailable"/> is true only while the module is enabled, and
/// both commands do nothing while it is false.
/// A cancelled region writes nothing. A successful capture opens the annotator.
/// </summary>
public sealed class ScreenshotCommands
{
    private readonly ScreenshotCapture _capture;
    private bool _busy;

    public ScreenshotCommands(ScreenshotCapture capture)
    {
        ArgumentNullException.ThrowIfNull(capture);
        _capture = capture;
    }

    public bool IsAvailable { get; private set; }

    internal void SetAvailable(bool available) => IsAvailable = available;

    /// <summary>
    /// Captures the virtual screen. Returns the PNG path, or null when the module is off
    /// or a capture is already open.
    /// </summary>
    public string? CaptureFullScreen()
    {
        if (!IsAvailable || _busy)
        {
            return null;
        }

        _busy = true;
        try
        {
            return _capture.CaptureFullScreen();
        }
        finally
        {
            _busy = false;
        }
    }

    /// <summary>
    /// Captures a dragged region. Returns the PNG path, or null when the module is off,
    /// a capture is already open, or the user cancels.
    /// </summary>
    public string? CaptureRegion()
    {
        if (!IsAvailable || _busy)
        {
            return null;
        }

        _busy = true;
        try
        {
            return _capture.CaptureRegion();
        }
        finally
        {
            _busy = false;
        }
    }
}
