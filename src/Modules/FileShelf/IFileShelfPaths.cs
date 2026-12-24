namespace Trayforge.Modules.FileShelf;

/// <summary>
/// Reports whether a shelf path is still present as a file or a folder.
/// Tests replace this so a path can be treated as missing without touching the disk.
/// </summary>
public interface IFileShelfPaths
{
    /// <summary>
    /// True when <paramref name="path"/> exists as a file or a directory.
    /// A path that cannot be read is treated as missing.
    /// </summary>
    bool Exists(string path);
}
