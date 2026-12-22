using Trayforge.Modules.Screenshot;

namespace Trayforge.Shell;

/// <summary>
/// WPF window that annotates a capture already written to disk.
/// </summary>
internal sealed class ScreenshotAnnotator : IAnnotator
{
    public void Open(AnnotationSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        var window = new ScreenshotAnnotateWindow(session);
        window.ShowDialog();
    }
}
