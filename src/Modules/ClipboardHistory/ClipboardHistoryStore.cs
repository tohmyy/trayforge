using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Trayforge.Modules.ClipboardHistory;

/// <summary>
/// Plain-text clipboard history stored as JSON in the module directory.
/// The newest entry is first. A capture that matches the newest text is ignored,
/// and so is a clipboard with no text. Choosing an entry copies it and, when it
/// was not already newest, moves that same entry to the front so the clipboard
/// notification that follows is not stored a second time.
/// </summary>
public sealed class ClipboardHistoryStore
{
    public const string FileName = "history.json";
    public const string UnreadableFileName = "history.json.unreadable";

    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);
    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly object _gate = new();
    private readonly string _directory;
    private readonly IClipboard _clipboard;
    private readonly List<ClipboardHistoryEntry> _entries = new();

    private ClipboardHistoryStore(string directory, IClipboard clipboard, List<ClipboardHistoryEntry>? entries = null)
    {
        _directory = directory;
        _clipboard = clipboard;
        if (entries is not null)
        {
            _entries.AddRange(entries);
        }
    }

    /// <summary>Raised after the entry list changes. Called on the thread that changed it.</summary>
    public event EventHandler? Changed;

    /// <summary>A snapshot of the history, newest entry first.</summary>
    public IReadOnlyList<ClipboardHistoryEntry> Entries
    {
        get
        {
            lock (_gate)
            {
                return _entries.ToArray();
            }
        }
    }

    public static ClipboardHistoryStore Create(string directory, IClipboard clipboard)
    {
        ArgumentNullException.ThrowIfNull(clipboard);
        return new ClipboardHistoryStore(RequireDirectory(directory), clipboard);
    }

    public static ClipboardHistoryStore Load(string directory, IClipboard clipboard)
    {
        ArgumentNullException.ThrowIfNull(clipboard);
        var folder = RequireDirectory(directory);
        var path = Path.Combine(folder, FileName);
        if (!File.Exists(path))
        {
            return new ClipboardHistoryStore(folder, clipboard);
        }

        var entries = Parse(File.ReadAllText(path, Utf8));
        return new ClipboardHistoryStore(folder, clipboard, entries);
    }

    /// <summary>
    /// Records <paramref name="text"/> when it is non-empty and not the same as the newest entry.
    /// Null and empty mean the clipboard had no text to keep.
    /// </summary>
    public void Record(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        lock (_gate)
        {
            if (_entries.Count > 0 && string.Equals(_entries[0].Text, text, StringComparison.Ordinal))
            {
                return;
            }

            _entries.Insert(0, new ClipboardHistoryEntry(Guid.NewGuid(), text, DateTimeOffset.UtcNow));
        }

        try
        {
            Save();
        }
        finally
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// Copies the entry back to the clipboard. Returns false when <paramref name="id"/> is unknown.
    /// An older entry is moved to the front before the write, so the change notification
    /// sees text that is already newest and does not add a second row.
    /// </summary>
    public bool Copy(Guid id)
    {
        ClipboardHistoryEntry[]? previous = null;
        string text;
        lock (_gate)
        {
            var index = -1;
            for (var i = 0; i < _entries.Count; i++)
            {
                if (_entries[i].Id == id)
                {
                    index = i;
                    break;
                }
            }

            if (index < 0)
            {
                return false;
            }

            text = _entries[index].Text;
            if (index > 0)
            {
                previous = _entries.ToArray();
                var updated = _entries[index] with { CapturedAt = DateTimeOffset.UtcNow };
                _entries.RemoveAt(index);
                _entries.Insert(0, updated);
            }
        }

        var written = false;
        try
        {
            _clipboard.WriteText(text);
            written = true;
        }
        finally
        {
            if (!written && previous is not null)
            {
                Restore(previous);
            }
        }

        if (previous is null)
        {
            return true;
        }

        try
        {
            Save();
        }
        finally
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }

        return true;
    }

    private void Restore(IReadOnlyList<ClipboardHistoryEntry> previous)
    {
        lock (_gate)
        {
            _entries.Clear();
            _entries.AddRange(previous);
        }
    }

    private void Save()
    {
        ClipboardHistoryEntry[] snapshot;
        lock (_gate)
        {
            snapshot = _entries.ToArray();
        }

        Directory.CreateDirectory(_directory);
        WriteAtomically(Path.Combine(_directory, FileName), Serialize(snapshot));
    }

    private static string Serialize(IReadOnlyList<ClipboardHistoryEntry> entries)
    {
        var array = new JsonArray();
        foreach (var entry in entries)
        {
            array.Add(new JsonObject
            {
                ["id"] = entry.Id.ToString("D"),
                ["text"] = entry.Text,
                ["capturedAt"] = entry.CapturedAt.ToString("O", CultureInfo.InvariantCulture)
            });
        }

        var root = new JsonObject
        {
            ["version"] = 1,
            ["entries"] = array
        };
        return root.ToJsonString(WriteOptions);
    }

    private static List<ClipboardHistoryEntry> Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("Clipboard history must be a JSON object.");
        }

        if (!root.TryGetProperty("entries", out var entriesElement))
        {
            return new List<ClipboardHistoryEntry>();
        }

        if (entriesElement.ValueKind != JsonValueKind.Array)
        {
            throw new JsonException("Clipboard history entries must be an array.");
        }

        var entries = new List<ClipboardHistoryEntry>();
        var seen = new HashSet<Guid>();
        foreach (var item in entriesElement.EnumerateArray())
        {
            var entry = TryReadEntry(item);
            if (entry is null || !seen.Add(entry.Id))
            {
                continue;
            }

            entries.Add(entry);
        }

        return entries;
    }

    private static ClipboardHistoryEntry? TryReadEntry(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object
            || !item.TryGetProperty("text", out var textElement)
            || textElement.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var text = textElement.GetString();
        if (string.IsNullOrEmpty(text))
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

        var capturedAt = DateTimeOffset.UtcNow;
        if (item.TryGetProperty("capturedAt", out var timeElement)
            && timeElement.ValueKind == JsonValueKind.String
            && timeElement.TryGetDateTimeOffset(out var parsedTime))
        {
            capturedAt = parsedTime;
        }

        return new ClipboardHistoryEntry(id, text, capturedAt);
    }

    private static void WriteAtomically(string path, string contents)
    {
        var directory = Path.GetDirectoryName(path)
            ?? throw new IOException($"Clipboard history path '{path}' has no directory.");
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
