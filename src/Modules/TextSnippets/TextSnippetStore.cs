using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Trayforge.Modules.TextSnippets;

/// <summary>
/// Named snippets stored as JSON in the module directory.
/// The list order is the order they were added. Create, rename, edit, and delete
/// write the file immediately. A missing file is an empty list. A file that is not
/// JSON is moved aside and the list is left empty.
/// </summary>
public sealed class TextSnippetStore
{
    public const string FileName = "snippets.json";
    public const string UnreadableFileName = "snippets.json.unreadable";

    private const string UnreadableMessage = "Couldn't read saved snippets. The file was kept aside and the list is empty.";
    private const string IoMessage = "Couldn't read saved snippets.";

    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);
    private static readonly char[] LineBreaks = { '\r', '\n' };
    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly object _gate = new();
    private readonly string _directory;
    private readonly ISnippetClipboard _clipboard;
    private readonly List<TextSnippet> _snippets = new();
    private string? _loadProblem;
    private bool _recoveredUnreadable;

    private TextSnippetStore(string directory, ISnippetClipboard clipboard)
    {
        _directory = directory;
        _clipboard = clipboard;
    }

    /// <summary>Raised after the snippet list changes. Called on the thread that changed it.</summary>
    public event EventHandler? Changed;

    /// <summary>A snapshot of the saved snippets, oldest first.</summary>
    public IReadOnlyList<TextSnippet> Snippets
    {
        get
        {
            lock (_gate)
            {
                return _snippets.ToArray();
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

    public static TextSnippetStore Load(string directory, ISnippetClipboard clipboard)
    {
        ArgumentNullException.ThrowIfNull(clipboard);
        var store = new TextSnippetStore(RequireDirectory(directory), clipboard);
        store.ReadFromDisk();
        return store;
    }

    /// <summary>
    /// Reads the snippet file again. A missing file becomes an empty list.
    /// A corrupt file is kept aside and the list is left empty. This does not throw for those cases.
    /// </summary>
    public void Reload()
    {
        ReadFromDisk();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Appends a snippet and writes the file.
    /// The name is trimmed. A blank name, a name that spans lines, a blank body, or a duplicate name is rejected.
    /// </summary>
    public TextSnippet Create(string name, string text)
    {
        var normalized = NormalizeName(name);
        var body = RequireText(text);
        TextSnippet snippet;
        lock (_gate)
        {
            EnsureUniqueName(normalized, exceptId: null);
            snippet = new TextSnippet(Guid.NewGuid(), normalized, body);
            _snippets.Add(snippet);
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
                    _snippets.RemoveAll(item => item.Id == snippet.Id);
                }
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return snippet;
    }

    /// <summary>
    /// Changes the snippet's name and leaves its text as it is.
    /// Returns false when <paramref name="id"/> is unknown.
    /// </summary>
    public bool Rename(Guid id, string name)
    {
        var normalized = NormalizeName(name);
        return Commit(id, normalized, replacementText: null);
    }

    /// <summary>
    /// Replaces the snippet's name and text.
    /// Returns false when <paramref name="id"/> is unknown.
    /// </summary>
    public bool Update(Guid id, string name, string text)
    {
        var normalized = NormalizeName(name);
        var body = RequireText(text);
        return Commit(id, normalized, body);
    }

    /// <summary>
    /// Removes the snippet and writes the file.
    /// Returns false when <paramref name="id"/> is unknown.
    /// </summary>
    public bool Delete(Guid id)
    {
        TextSnippet[]? previous = null;
        lock (_gate)
        {
            var index = IndexOf(id);
            if (index < 0)
            {
                return false;
            }

            previous = _snippets.ToArray();
            _snippets.RemoveAt(index);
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
    /// Copies the snippet's text to the clipboard. The saved list is left as it is.
    /// Returns false when <paramref name="id"/> is unknown.
    /// </summary>
    public bool Copy(Guid id)
    {
        string text;
        lock (_gate)
        {
            var index = IndexOf(id);
            if (index < 0)
            {
                return false;
            }

            text = _snippets[index].Text;
        }

        _clipboard.WriteText(text);
        return true;
    }

    private bool Commit(Guid id, string name, string? replacementText)
    {
        TextSnippet[]? previous = null;
        lock (_gate)
        {
            var index = IndexOf(id);
            if (index < 0)
            {
                return false;
            }

            var current = _snippets[index];
            var text = replacementText ?? current.Text;
            if (string.Equals(current.Name, name, StringComparison.Ordinal)
                && string.Equals(current.Text, text, StringComparison.Ordinal))
            {
                return true;
            }

            EnsureUniqueName(name, id);
            previous = _snippets.ToArray();
            _snippets[index] = current with { Name = name, Text = text };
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

    private void Save()
    {
        TextSnippet[] snapshot;
        lock (_gate)
        {
            snapshot = _snippets.ToArray();
        }

        Directory.CreateDirectory(_directory);
        WriteAtomically(Path.Combine(_directory, FileName), Serialize(snapshot));
        lock (_gate)
        {
            _loadProblem = null;
            _recoveredUnreadable = false;
        }
    }

    private void Restore(IReadOnlyList<TextSnippet>? previous)
    {
        if (previous is null)
        {
            return;
        }

        lock (_gate)
        {
            _snippets.Clear();
            _snippets.AddRange(previous);
        }
    }

    private void ReadFromDisk()
    {
        var path = Path.Combine(_directory, FileName);
        if (!File.Exists(path))
        {
            lock (_gate)
            {
                _snippets.Clear();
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

        List<TextSnippet> parsed;
        try
        {
            parsed = Parse(json);
        }
        catch (JsonException)
        {
            Quarantine(path);
            lock (_gate)
            {
                _snippets.Clear();
                _recoveredUnreadable = true;
                _loadProblem = UnreadableMessage;
            }

            return;
        }

        lock (_gate)
        {
            _snippets.Clear();
            _snippets.AddRange(parsed);
            _recoveredUnreadable = false;
            _loadProblem = null;
        }
    }

    private int IndexOf(Guid id)
    {
        for (var index = 0; index < _snippets.Count; index++)
        {
            if (_snippets[index].Id == id)
            {
                return index;
            }
        }

        return -1;
    }

    private void EnsureUniqueName(string name, Guid? exceptId)
    {
        foreach (var snippet in _snippets)
        {
            if (exceptId is Guid id && snippet.Id == id)
            {
                continue;
            }

            if (string.Equals(snippet.Name, name, StringComparison.Ordinal))
            {
                throw new ArgumentException($"A snippet named '{name}' is already saved.", nameof(name));
            }
        }
    }

    private static string NormalizeName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var trimmed = name.Trim();
        if (trimmed.Length == 0)
        {
            throw new ArgumentException("A snippet needs a name.", nameof(name));
        }

        if (trimmed.IndexOfAny(LineBreaks) >= 0)
        {
            throw new ArgumentException("A snippet name has to be one line.", nameof(name));
        }

        return trimmed;
    }

    private static string RequireText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length == 0)
        {
            throw new ArgumentException("A snippet needs text.", nameof(text));
        }

        return text;
    }

    private static string Serialize(IReadOnlyList<TextSnippet> snippets)
    {
        var array = new JsonArray();
        foreach (var snippet in snippets)
        {
            array.Add(new JsonObject
            {
                ["id"] = snippet.Id.ToString("D"),
                ["name"] = snippet.Name,
                ["text"] = snippet.Text
            });
        }

        var root = new JsonObject
        {
            ["version"] = 1,
            ["snippets"] = array
        };
        return root.ToJsonString(WriteOptions);
    }

    private static List<TextSnippet> Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("Snippets must be a JSON object.");
        }

        if (!root.TryGetProperty("snippets", out var snippetsElement))
        {
            return new List<TextSnippet>();
        }

        if (snippetsElement.ValueKind != JsonValueKind.Array)
        {
            throw new JsonException("Snippets must be an array.");
        }

        var snippets = new List<TextSnippet>();
        var ids = new HashSet<Guid>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in snippetsElement.EnumerateArray())
        {
            var snippet = TryReadSnippet(item);
            if (snippet is null || !ids.Add(snippet.Id) || !names.Add(snippet.Name))
            {
                continue;
            }

            snippets.Add(snippet);
        }

        return snippets;
    }

    private static TextSnippet? TryReadSnippet(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object
            || !item.TryGetProperty("name", out var nameElement)
            || nameElement.ValueKind != JsonValueKind.String
            || !item.TryGetProperty("text", out var textElement)
            || textElement.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var name = nameElement.GetString()?.Trim();
        var text = textElement.GetString();
        if (string.IsNullOrEmpty(name) || text is null || text.Length == 0 || name.IndexOfAny(LineBreaks) >= 0)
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

        return new TextSnippet(id, name, text);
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
            ?? throw new IOException($"Snippet path '{path}' has no directory.");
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
