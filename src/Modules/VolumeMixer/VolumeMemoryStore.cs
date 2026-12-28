using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Trayforge.Modules.VolumeMixer;

/// <summary>
/// Volume and mute state per process name, stored as JSON in the module directory.
/// A missing file means nothing has been remembered yet. A file that is not JSON
/// is moved aside and the memory is left empty.
/// </summary>
public sealed class VolumeMemoryStore
{
    public const string FileName = "volumes.json";
    public const string UnreadableFileName = "volumes.json.unreadable";

    private const string UnreadableMessage = "Couldn't read remembered volumes. The file was kept aside and nothing is remembered yet.";
    private const string IoMessage = "Couldn't read remembered volumes.";

    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);
    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly object _gate = new();
    private readonly string _directory;
    private readonly Dictionary<string, SavedVolume> _apps = new(StringComparer.OrdinalIgnoreCase);
    private string? _loadProblem;
    private bool _recoveredUnreadable;

    private VolumeMemoryStore(string directory)
    {
        _directory = directory;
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

    public static VolumeMemoryStore Load(string directory)
    {
        var store = new VolumeMemoryStore(RequireDirectory(directory));
        store.ReadFromDisk();
        return store;
    }

    /// <summary>
    /// Reads the memory file again. A missing file clears remembered state.
    /// A corrupt file is kept aside. This does not throw for those cases.
    /// </summary>
    public void Reload() => ReadFromDisk();

    /// <summary>
    /// Looks up remembered volume and mute for <paramref name="processName"/>.
    /// Matching ignores case. Returns false when that process has no memory yet.
    /// </summary>
    public bool TryGet(string processName, out SavedVolume memory)
    {
        memory = null!;
        if (string.IsNullOrWhiteSpace(processName))
        {
            return false;
        }

        lock (_gate)
        {
            return _apps.TryGetValue(processName.Trim(), out memory!);
        }
    }

    /// <summary>
    /// Remembers volume and mute for <paramref name="processName"/> and writes the file.
    /// A later value for the same process replaces the previous one. Matching ignores case.
    /// A blank process name is rejected. Volume is clamped to 0 through 1.
    /// A failed write leaves the previous memory in place.
    /// </summary>
    public void Remember(string processName, float volume, bool muted)
    {
        var name = RequireProcessName(processName);
        var saved = new SavedVolume(name, VolumeSession.Clamp(volume), muted);

        SavedVolume? previous = null;
        var hadPrevious = false;
        string? previousProblem;
        var previousRecovered = false;
        lock (_gate)
        {
            previousProblem = _loadProblem;
            previousRecovered = _recoveredUnreadable;
            hadPrevious = _apps.TryGetValue(name, out previous);
            _apps[name] = saved;
            _loadProblem = null;
            _recoveredUnreadable = false;
        }

        var written = false;
        try
        {
            Save();
            written = true;
        }
        finally
        {
            if (!written)
            {
                lock (_gate)
                {
                    if (hadPrevious && previous is not null)
                    {
                        _apps[name] = previous;
                    }
                    else
                    {
                        _apps.Remove(name);
                    }

                    _loadProblem = previousProblem;
                    _recoveredUnreadable = previousRecovered;
                }
            }
        }
    }

    private void Save()
    {
        SavedVolume[] snapshot;
        lock (_gate)
        {
            snapshot = _apps.Values.OrderBy(entry => entry.ProcessName, StringComparer.OrdinalIgnoreCase).ToArray();
        }

        Directory.CreateDirectory(_directory);
        WriteAtomically(Path.Combine(_directory, FileName), Serialize(snapshot));
    }

    private void ReadFromDisk()
    {
        var path = Path.Combine(_directory, FileName);
        if (!File.Exists(path))
        {
            lock (_gate)
            {
                _apps.Clear();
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

        Dictionary<string, SavedVolume> parsed;
        try
        {
            parsed = Parse(json);
        }
        catch (JsonException)
        {
            Quarantine(path);
            lock (_gate)
            {
                _apps.Clear();
                _recoveredUnreadable = true;
                _loadProblem = UnreadableMessage;
            }

            return;
        }

        lock (_gate)
        {
            _apps.Clear();
            foreach (var pair in parsed)
            {
                _apps[pair.Key] = pair.Value;
            }

            _recoveredUnreadable = false;
            _loadProblem = null;
        }
    }

    private static string Serialize(IReadOnlyList<SavedVolume> apps)
    {
        var array = new JsonArray();
        foreach (var app in apps)
        {
            array.Add(new JsonObject
            {
                ["processName"] = app.ProcessName,
                ["volume"] = app.Volume,
                ["muted"] = app.Muted
            });
        }

        var root = new JsonObject
        {
            ["version"] = 1,
            ["apps"] = array
        };
        return root.ToJsonString(WriteOptions);
    }

    private static Dictionary<string, SavedVolume> Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("Remembered volumes must be a JSON object.");
        }

        var apps = new Dictionary<string, SavedVolume>(StringComparer.OrdinalIgnoreCase);
        if (!root.TryGetProperty("apps", out var appsElement))
        {
            return apps;
        }

        if (appsElement.ValueKind != JsonValueKind.Array)
        {
            throw new JsonException("Remembered volumes must be an array.");
        }

        foreach (var item in appsElement.EnumerateArray())
        {
            var entry = TryReadEntry(item);
            if (entry is null)
            {
                continue;
            }

            apps[entry.ProcessName] = entry;
        }

        return apps;
    }

    private static SavedVolume? TryReadEntry(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object
            || !item.TryGetProperty("processName", out var nameElement)
            || nameElement.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var name = nameElement.GetString()?.Trim();
        if (string.IsNullOrEmpty(name))
        {
            return null;
        }

        if (!item.TryGetProperty("volume", out var volumeElement)
            || volumeElement.ValueKind != JsonValueKind.Number
            || !volumeElement.TryGetSingle(out var volume))
        {
            return null;
        }

        var muted = item.TryGetProperty("muted", out var mutedElement)
            && mutedElement.ValueKind == JsonValueKind.True;

        return new SavedVolume(name, VolumeSession.Clamp(volume), muted);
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
            ?? throw new IOException($"Remembered volume path '{path}' has no directory.");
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

    private static string RequireProcessName(string processName)
    {
        ArgumentNullException.ThrowIfNull(processName);
        var trimmed = processName.Trim();
        if (trimmed.Length == 0)
        {
            throw new ArgumentException("A remembered volume needs a process name.", nameof(processName));
        }

        return trimmed;
    }
}
