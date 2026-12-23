namespace Trayforge.Modules.FileShelf;

/// <summary>
/// One path kept on the shelf. The file or folder does not have to exist.
/// </summary>
public sealed record FileShelfEntry(Guid Id, string Path);
