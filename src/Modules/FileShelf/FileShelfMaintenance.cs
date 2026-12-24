namespace Trayforge.Modules.FileShelf;

/// <summary>
/// Pin, remove, and missing-file cleanup for a <see cref="FileShelfStore"/>.
/// Cleanup drops unpinned entries whose paths are gone and leaves pinned entries in place.
/// </summary>
public sealed class FileShelfMaintenance
{
    private readonly FileShelfStore _store;
    private readonly IFileShelfPaths _paths;

    public FileShelfMaintenance(FileShelfStore store, IFileShelfPaths paths)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(paths);
        _store = store;
        _paths = paths;
    }

    /// <summary>
    /// Sets whether the entry is pinned and writes the shelf file.
    /// Returns false when <paramref name="id"/> is unknown.
    /// </summary>
    public bool SetPinned(Guid id, bool pinned) => _store.SetPinned(id, pinned);

    /// <summary>
    /// Pins the entry when it is unpinned, and unpins it when it is pinned.
    /// Returns false when <paramref name="id"/> is unknown.
    /// </summary>
    public bool TogglePinned(Guid id)
    {
        var entry = _store.Find(id);
        if (entry is null)
        {
            return false;
        }

        return _store.SetPinned(id, !entry.Pinned);
    }

    /// <summary>
    /// Removes the entry and writes the shelf file. A pinned entry is removed the same way.
    /// Returns false when <paramref name="id"/> is unknown.
    /// </summary>
    public bool Remove(Guid id) => _store.Remove(id);

    /// <summary>
    /// Drops unpinned entries whose files and folders are gone.
    /// Pinned entries stay even when the path is missing. Present paths stay.
    /// Returns how many entries were removed.
    /// </summary>
    public int DropMissing()
    {
        var drop = new List<Guid>();
        foreach (var entry in _store.Entries)
        {
            if (!entry.Pinned && !_paths.Exists(entry.Path))
            {
                drop.Add(entry.Id);
            }
        }

        return drop.Count == 0 ? 0 : _store.RemoveMany(drop);
    }
}
