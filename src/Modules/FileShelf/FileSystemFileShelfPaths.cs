namespace Trayforge.Modules.FileShelf;

/// <summary>
/// Checks the local file system for a shelf path.
/// </summary>
public sealed class FileSystemFileShelfPaths : IFileShelfPaths
{
    /// <inheritdoc />
    public bool Exists(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        try
        {
            return File.Exists(path) || Directory.Exists(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }
}
