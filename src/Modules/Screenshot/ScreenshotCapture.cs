namespace Trayforge.Modules.Screenshot;

/// <summary>
/// Captures the virtual screen or a dragged region and writes a PNG.
/// A cancelled region returns null and does not capture or write.
/// </summary>
public sealed class ScreenshotCapture
{
    private readonly IScreenBounds _bounds;
    private readonly IScreenCapture _capture;
    private readonly IRegionPicker _regionPicker;
    private readonly IBitmapWriter _writer;
    private readonly string _outputDirectory;
    private readonly Func<DateTime> _clock;
    private readonly Func<string, bool> _exists;

    public ScreenshotCapture(
        IScreenBounds bounds,
        IScreenCapture capture,
        IRegionPicker regionPicker,
        IBitmapWriter writer,
        string outputDirectory,
        Func<DateTime>? clock = null,
        Func<string, bool>? exists = null)
    {
        ArgumentNullException.ThrowIfNull(bounds);
        ArgumentNullException.ThrowIfNull(capture);
        ArgumentNullException.ThrowIfNull(regionPicker);
        ArgumentNullException.ThrowIfNull(writer);
        if (string.IsNullOrWhiteSpace(outputDirectory))
        {
            throw new ArgumentException("A screenshot directory is required.", nameof(outputDirectory));
        }

        _bounds = bounds;
        _capture = capture;
        _regionPicker = regionPicker;
        _writer = writer;
        _outputDirectory = outputDirectory;
        _clock = clock ?? (() => DateTime.Now);
        _exists = exists ?? File.Exists;
    }

    public string OutputDirectory => _outputDirectory;

    /// <summary>
    /// Captures the virtual screen and writes a PNG. Returns the file path.
    /// </summary>
    public string CaptureFullScreen()
    {
        var region = _bounds.GetVirtualScreen();
        if (!region.HasArea)
        {
            throw new InvalidOperationException("The virtual screen has no area to capture.");
        }

        return Save(region);
    }

    /// <summary>
    /// Asks for a dragged region and writes a PNG.
    /// Returns null when the user cancels or the drag covers no pixels, and then writes nothing.
    /// </summary>
    public string? CaptureRegion()
    {
        if (!_regionPicker.TryPick(out var region) || !region.HasArea)
        {
            return null;
        }

        return Save(region);
    }

    private string Save(ScreenRect region)
    {
        var bitmap = _capture.Capture(region);
        Directory.CreateDirectory(_outputDirectory);
        var path = ScreenshotFileName.Allocate(_outputDirectory, _clock(), _exists);
        _writer.WritePng(path, bitmap);
        return path;
    }
}
