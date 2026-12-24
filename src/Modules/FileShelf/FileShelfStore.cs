using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Trayforge.Modules.FileShelf;

/// <summary>
/// File and folder paths stored as JSON in the module directory.
/// The list order is the order they were added, until <see cref="Move"/> changes it.
/// A path is kept even when the file is gone, until the user removes it or runs missing-file cleanup.
/// A missing file is an empty list. A file that is not JSON is moved aside and the list is left empty.
/// An older shelf file without a pinned flag loads those entries as unpinned.
/// </summary>
public sealed class FileShelfStore
{
    public const string FileName = "shelf.json";
    public const string UnreadableFileName = "shelf.json.unreadable";

    private const string UnreadableMessage = "Couldn't read the saved file shelf. The file was kept aside and the list is empty.";
    private const string IoMessage = "Couldn't read the saved file shelf.";

    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);
    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly object _gate = new();
    private readonly string _directory;
    private readonly List<FileShelfEntry> _entries = new();
    private string? _loadProblem;
    private bool _recoveredUnreadable;

    private FileShelfStore(string directory)
    {
        _directory = directory;
    }

    /// <summary>Raised after the shelf list changes. Called on the thread that changed it.</summary>
    public event EventHandler? Changed;

    /// <summary>A snapshot of the saved entries, in shelf order.</summary>
    public IReadOnlyList<FileShelfEntry> Entries
    {
        get
        {
            lock (_gate)
            {
                return _entries.ToArray();
            }
        }
    }

    /// <summary>
    /// Set when the last read could not use the file. Null after a clean read or a successful save.
    /// A later read of a missing file keeps the message that the unreadable file was kept aside.
    /// </summary>
    public string? LoadProblem
    {
        get
        {
            lock (_gate)
            {
                return _loadProblem;
            }
        }
    }

    public static FileShelfStore Load(string directory)
    {
        var store = new FileShelfStore(RequireDirectory(directory));
        store.ReadFromDisk();
        return store;
    }

    /// <summary>
    /// Reads the shelf file again. A missing file becomes an empty list.
    /// A corrupt file is kept aside and the list is left empty. This does not throw for those cases.
    /// Paths whose files are gone stay in the list. Pin state is restored when the file has it.
    /// </summary>
    public void Reload()
    {
        ReadFromDisk();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Appends <paramref name="path"/> and writes the file.
    /// The path is trimmed. A blank path is rejected. A path that is already on the shelf
    /// is left where it is and that existing entry is returned. The file does not have to exist.
    /// </summary>
    public FileShelfEntry Add(string path)
    {
        var normalized = NormalizePath(path);
        FileShelfEntry entry;
        lock (_gate)
        {
            var existing = FindByPathUnlocked(normalized);
            if (existing is not null)
            {
                return existing;
            }

            entry = new FileShelfEntry(Guid.NewGuid(), normalized, Pinned: false);
            _entries.Add(entry);
        }

        var saved = false;
        try
        {
            Save();
            saved = true;
        }
        finally
        {
            if (!saved)
            {
                lock (_gate)
                {
                    _entries.RemoveAll(item => item.Id == entry.Id);
                }
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return entry;
    }

    /// <summary>
    /// Moves the entry so it occupies <paramref name="index"/> after the move.
    /// Returns false when <paramref name="id"/> is unknown.
    /// </summary>
    public bool Move(Guid id, int index)
    {
        FileShelfEntry[]? previous = null;
        lock (_gate)
        {
            if (index < 0 || index >= _entries.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(index), "The shelf index is outside the list.");
            }

            var current = IndexOf(id);
            if (current < 0)
            {
                return false;
            }

            if (current == index)
            {
                return true;
            }

            previous = _entries.ToArray();
            var entry = _entries[current];
            _entries.RemoveAt(current);
            _entries.Insert(index, entry);
        }

        var saved = false;
        try
        {
            Save();
            saved = true;
        }
        finally
        {
            if (!saved)
            {
                Restore(previous);
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <summary>Returns the entry with <paramref name="id"/>, or null when it is not on the shelf.</summary>
    public FileShelfEntry? Find(Guid id)
    {
        lock (_gate)
        {
            var index = IndexOf(id);
            return index < 0 ? null : _entries[index];
        }
    }

    /// <summary>
    /// Sets whether the entry is pinned and writes the file.
    /// Returns false when <paramref name="id"/> is unknown.
    /// Pinning an entry that is already in that state leaves the file as it is.
    /// </summary>
    public bool SetPinned(Guid id, bool pinned)
    {
        FileShelfEntry[]? previous = null;
        lock (_gate)
        {
            var index = IndexOf(id);
            if (index < 0)
            {
                return false;
            }

            if (_entries[index].Pinned == pinned)
            {
                return true;
            }

            previous = _entries.ToArray();
            _entries[index] = _entries[index] with { Pinned = pinned };
        }

        var saved = false;
        try
        {
            Save();
            saved = true;
        }
        finally
        {
            if (!saved)
            {
                Restore(previous);
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <summary>
    /// Removes the entry and writes the file. A pinned entry is removed the same way.
    /// Returns false when <paramref name="id"/> is unknown.
    /// </summary>
    public bool Remove(Guid id)
    {
        var ids = new HashSet<Guid> { id };
        return RemoveMany(ids) > 0;
    }

    /// <summary>
    /// Removes the given ids and writes the file once.
    /// Unknown ids are skipped. Returns how many entries were removed.
    /// </summary>
    public int RemoveMany(IReadOnlyCollection<Guid> ids)
    {
        ArgumentNullException.ThrowIfNull(ids);
        if (ids.Count == 0)
        {
            return 0;
        }

        var wanted = ids as HashSet<Guid> ?? new HashSet<Guid>(ids);
        FileShelfEntry[]? previous = null;
        var removed = 0;
        lock (_gate)
        {
            previous = _entries.ToArray();
            removed = _entries.RemoveAll(entry => wanted.Contains(entry.Id));
            if (removed == 0)
            {
                return 0;
            }
        }

        var saved = false;
        try
        {
            Save();
            saved = true;
        }
        finally
        {
            if (!saved)
            {
                Restore(previous);
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return removed;
    }

    private void Save()
    {
        FileShelfEntry[] snapshot;
        lock (_gate)
        {
            snapshot = _entries.ToArray();
        }

        Directory.CreateDirectory(_directory);
        WriteAtomically(Path.Combine(_directory, FileName), Serialize(snapshot));
        lock (_gate)
        {
            _loadProblem = null;
            _recoveredUnreadable = false;
        }
    }

    private void Restore(IReadOnlyList<FileShelfEntry>? previous)
    {
        if (previous is null)
        {
            return;
        }

        lock (_gate)
        {
            _entries.Clear();
            _entries.AddRange(previous);
        }
    }

    private void ReadFromDisk()
    {
        var path = Path.Combine(_directory, FileName);
        if (!File.Exists(path))
        {
            lock (_gate)
            {
                _entries.Clear();
                if (!_recoveredUnreadable)
                {
                    _loadProblem = null;
                }
            }

            return;
        }

        string json;
        try
        {
            json = File.ReadAllText(path, Utf8);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            lock (_gate)
            {
                _loadProblem = IoMessage;
            }

            return;
        }

        List<FileShelfEntry> parsed;
        try
        {
            parsed = Parse(json);
        }
        catch (JsonException)
        {
            Quarantine(path);
            lock (_gate)
            {
                _entries.Clear();
                _recoveredUnreadable = true;
                _loadProblem = UnreadableMessage;
            }

            return;
        }

        lock (_gate)
        {
            _entries.Clear();
            _entries.AddRange(parsed);
            _recoveredUnreadable = false;
            _loadProblem = null;
        }
    }

    private int IndexOf(Guid id)
    {
        for (var index = 0; index < _entries.Count; index++)
        {
            if (_entries[index].Id == id)
            {
                return index;
            }
        }

        return -1;
    }

    private FileShelfEntry? FindByPathUnlocked(string path)
    {
        foreach (var entry in _entries)
        {
            if (string.Equals(entry.Path, path, StringComparison.OrdinalIgnoreCase))
            {
                return entry;
            }
        }

        return null;
    }

    private static string NormalizePath(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var trimmed = path.Trim();
        if (trimmed.Length == 0)
        {
            throw new ArgumentException("A shelf entry needs a path.", nameof(path));
        }

        return trimmed;
    }

    private static string Serialize(IReadOnlyList<FileShelfEntry> entries)
    {
        var array = new JsonArray();
        foreach (var entry in entries)
        {
            array.Add(new JsonObject
            {
                ["id"] = entry.Id.ToString("D"),
                ["path"] = entry.Path,
                ["pinned"] = entry.Pinned
            });
        }

        var root = new JsonObject
        {
            ["version"] = 1,
            ["entries"] = array
        };
        return root.ToJsonString(WriteOptions);
    }

    private static List<FileShelfEntry> Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("The file shelf must be a JSON object.");
        }

        if (!root.TryGetProperty("entries", out var entriesElement))
        {
            return new List<FileShelfEntry>();
        }

        if (entriesElement.ValueKind != JsonValueKind.Array)
        {
            throw new JsonException("File shelf entries must be an array.");
        }

        var entries = new List<FileShelfEntry>();
        var ids = new HashSet<Guid>();
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in entriesElement.EnumerateArray())
        {
            var entry = TryReadEntry(item);
            if (entry is null || !ids.Add(entry.Id) || !paths.Add(entry.Path))
            {
                continue;
            }

            entries.Add(entry);
        }

        return entries;
    }

    private static FileShelfEntry? TryReadEntry(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object
            || !item.TryGetProperty("path", out var pathElement)
            || pathElement.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var path = pathElement.GetString()?.Trim();
        if (string.IsNullOrEmpty(path))
        {
            return null;
        }

        var id = Guid.NewGuid();
        if (item.TryGetProperty("id", out var idElement)
            && idElement.ValueKind == JsonValueKind.String
            && idElement.TryGetGuid(out var parsed)
            && parsed != Guid.Empty)
        {
            id = parsed;
        }

        var pinned = item.TryGetProperty("pinned", out var pinnedElement)
            && pinnedElement.ValueKind == JsonValueKind.True;

        return new FileShelfEntry(id, path, pinned);
    }

    private static void Quarantine(string path)
    {
        var directory = Path.GetDirectoryName(path);
        if (string.IsNullOrEmpty(directory))
        {
            return;
        }

        var backup = Path.Combine(directory, UnreadableFileName);
        try
        {
            if (File.Exists(path))
            {
                File.Move(path, backup, overwrite: true);
            }
        }
        catch (IOException)
        {
            // The read error is already recorded. The next save replaces the file.
        }
        catch (UnauthorizedAccessException)
        {
            // The read error is already recorded. The next save replaces the file.
        }
    }

    private static void WriteAtomically(string path, string contents)
    {
        var directory = Path.GetDirectoryName(path)
            ?? throw new IOException($"File shelf path '{path}' has no directory.");
        Directory.CreateDirectory(directory);

        var temporary = path + "." + Guid.NewGuid().ToString("n") + ".tmp";
        try
        {
            File.WriteAllText(temporary, contents, Utf8);
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }

    private static string RequireDirectory(string directory)
    {
        if (string.IsNullOrWhiteSpace(directory))
        {
            throw new ArgumentException("A storage directory is required.", nameof(directory));
        }

        return directory;
    }
}
