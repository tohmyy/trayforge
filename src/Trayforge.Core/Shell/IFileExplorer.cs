namespace Trayforge.Core.Shell;

/// <summary>
/// Opens a folder in the system file manager with one file selected.
/// The Windows implementation starts File Explorer. Tests use a stand-in.
/// </summary>
public interface IFileExplorer
{
    /// <summary>
    /// Opens <paramref name="folderPath"/> and selects <paramref name="filePath"/>.
    /// </summary>
    void OpenFolderWithFileSelected(string folderPath, string filePath);
}
