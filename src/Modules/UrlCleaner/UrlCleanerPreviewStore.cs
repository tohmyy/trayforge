using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Trayforge.Modules.UrlCleaner;

/// <summary>
/// The last link this module cleaned, stored as JSON in the module directory.
/// A missing file means nothing has been cleaned yet. A file that is not JSON
/// is moved aside and the preview is cleared. The parameter lists themselves
/// live in settings, not in this file.
/// </summary>
public sealed class UrlCleanerPreviewStore
{
    public const string FileName = "last-cleaned.json";
    public const string UnreadableFileName = "last-cleaned.json.unreadable";

    private const string UnreadableMessage = "Couldn't read the last cleaned link. The file was kept aside.";
    private const string IoMessage = "Couldn't read the last cleaned link.";

    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);
    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly object _gate = new();
    private readonly string _directory;
    private UrlCleanerPreview? _last;
    private string? _loadProblem;
    private bool _recoveredUnreadable;

    private UrlCleanerPreviewStore(string directory)
    {
        _directory = directory;
    }

    /// <summary>Raised after the preview changes. Called on the thread that changed it.</summary>
    public event EventHandler? Changed;

    /// <summary>The last successful clean, or null when there is nothing to show.</summary>
    public UrlCleanerPreview? Last
    {
        get
        {
            lock (_gate)
            {
                return _last;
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

    public static UrlCleanerPreviewStore Load(string directory)
    {
        var store = new UrlCleanerPreviewStore(RequireDirectory(directory));
        store.ReadFromDisk();
        return store;
    }

    /// <summary>
    /// Reads the preview file again. A missing file clears the preview.
    /// A corrupt file is kept aside. This does not throw for those cases.
    /// </summary>
    public void Reload()
    {
        ReadFromDisk();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Remembers a clean and writes the file.
    /// The same pair is not written twice. A failed write leaves the previous preview in place.
    /// </summary>
    public void Remember(string before, string after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        if (before.Length == 0 || after.Length == 0)
        {
            throw new ArgumentException("A cleaned link needs both the copied URL and the cleaned URL.");
        }

        UrlCleanerPreview? previous;
        string? previousProblem;
        var previousRecovered = false;
        lock (_gate)
        {
            if (_loadProblem is null
                && _last is not null
                && string.Equals(_last.Before, before, StringComparison.Ordinal)
                && string.Equals(_last.After, after, StringComparison.Ordinal))
            {
                return;
            }

            previous = _last;
            previousProblem = _loadProblem;
            previousRecovered = _recoveredUnreadable;
            _last = new UrlCleanerPreview(before, after);
            _loadProblem = null;
            _recoveredUnreadable = false;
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
                    _last = previous;
                    _loadProblem = previousProblem;
                    _recoveredUnreadable = previousRecovered;
                }
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Save()
    {
        UrlCleanerPreview snapshot;
        lock (_gate)
        {
            snapshot = _last ?? throw new InvalidOperationException("There is no cleaned link to save.");
        }

        Directory.CreateDirectory(_directory);
        var root = new JsonObject
        {
            ["version"] = 1,
            ["before"] = snapshot.Before,
            ["after"] = snapshot.After
        };
        WriteAtomically(Path.Combine(_directory, FileName), root.ToJsonString(WriteOptions));
    }

    private void ReadFromDisk()
    {
        var path = Path.Combine(_directory, FileName);
        if (!File.Exists(path))
        {
            lock (_gate)
            {
                _last = null;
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

        UrlCleanerPreview? parsed;
        try
        {
            parsed = Parse(json);
        }
        catch (JsonException)
        {
            Quarantine(path);
            lock (_gate)
            {
                _last = null;
                _recoveredUnreadable = true;
                _loadProblem = UnreadableMessage;
            }

            return;
        }

        lock (_gate)
        {
            _last = parsed;
            _recoveredUnreadable = false;
            _loadProblem = null;
        }
    }

    private static UrlCleanerPreview? Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("The last cleaned link must be a JSON object.");
        }

        if (!root.TryGetProperty("before", out var beforeElement)
            || beforeElement.ValueKind != JsonValueKind.String
            || !root.TryGetProperty("after", out var afterElement)
            || afterElement.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var before = beforeElement.GetString();
        var after = afterElement.GetString();
        if (string.IsNullOrEmpty(before) || string.IsNullOrEmpty(after))
        {
            return null;
        }

        return new UrlCleanerPreview(before, after);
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
            ?? throw new IOException($"Preview path '{path}' has no directory.");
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
