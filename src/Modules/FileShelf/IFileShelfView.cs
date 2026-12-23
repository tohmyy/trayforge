namespace Trayforge.Modules.FileShelf;

/// <summary>
/// Presents the file shelf while the module is enabled.
/// The host calls <see cref="Show"/> and <see cref="Close"/> on the UI thread.
/// </summary>
public interface IFileShelfView
{
    void Show(FileShelfStore shelf);

    void Close();
}
