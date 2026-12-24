namespace Trayforge.Modules.FileShelf;

/// <summary>
/// One path kept on the shelf. The file or folder does not have to exist.
/// A pinned entry stays when missing-file cleanup runs.
/// </summary>
public sealed record FileShelfEntry(Guid Id, string Path, bool Pinned = false);
