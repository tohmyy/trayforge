namespace Trayforge.Modules.Screenshot;

/// <summary>
/// Opens the annotation window for a capture that is already on disk.
/// Returns after the window closes. The file stays as it was written unless the session saved.
/// </summary>
public interface IAnnotator
{
    void Open(AnnotationSession session);
}
