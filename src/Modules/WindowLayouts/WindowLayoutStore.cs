using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Trayforge.Modules.WindowLayouts;

/// <summary>
/// Named window layouts stored as JSON in the module directory.
/// Saving a name that is already present replaces that layout. Matching ignores case.
/// A missing file is an empty list. A file that is not JSON is moved aside and the list is left empty.
/// </summary>
public sealed class WindowLayoutStore
{
    public const string FileName = "layouts.json";
    public const string UnreadableFileName = "layouts.json.unreadable";

    private const string UnreadableMessage = "Couldn't read saved window layouts. The file was kept aside and the list is empty.";
    private const string IoMessage = "Couldn't read saved window layouts.";

    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);
    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly object _gate = new();
    private readonly string _directory;
    private readonly List<WindowLayout> _layouts = new();
    private string? _loadProblem;
    private bool _recoveredUnreadable;

    private WindowLayoutStore(string directory)
    {
        _directory = directory;
    }

    /// <summary>A snapshot of the saved layouts, oldest first.</summary>
    public IReadOnlyList<WindowLayout> Layouts
    {
        get
        {
            lock (_gate)
            {
                return _layouts.ToArray();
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

    public static WindowLayoutStore Load(string directory)
    {
        var store = new WindowLayoutStore(RequireDirectory(directory));
        store.ReadFromDisk();
        return store;
    }

    /// <summary>
    /// Reads the layout file again. A missing file becomes an empty list.
    /// A corrupt file is kept aside and the list is left empty. This does not throw for those cases.
    /// </summary>
    public void Reload() => ReadFromDisk();

    /// <summary>
    /// Writes <paramref name="layout"/> and replaces a layout with the same name.
    /// The name is trimmed. A blank name or a name that spans lines is rejected.
    /// A failed write leaves the previous layouts in place.
    /// </summary>
    public WindowLayout Save(WindowLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        var name = WindowLayoutDocument.NormalizeName(layout.Name);
        var windows = CopyWindows(layout.Windows);
        var saved = new WindowLayout(name, windows);

        WindowLayout[]? previous = null;
        lock (_gate)
        {
            previous = _layouts.ToArray();
            var index = IndexOfName(name);
            if (index >= 0)
            {
                _layouts[index] = saved;
            }
            else
            {
                _layouts.Add(saved);
            }
        }

        var written = false;
        try
        {
            WriteFile();
            written = true;
        }
        finally
        {
            if (!written)
            {
                Restore(previous);
            }
        }

        return saved;
    }

    private void WriteFile()
    {
        WindowLayout[] snapshot;
        lock (_gate)
        {
            snapshot = _layouts.ToArray();
        }

        Directory.CreateDirectory(_directory);
        WriteAtomically(Path.Combine(_directory, FileName), Serialize(snapshot));
        lock (_gate)
        {
            _loadProblem = null;
            _recoveredUnreadable = false;
        }
    }

    private void Restore(IReadOnlyList<WindowLayout>? previous)
    {
        if (previous is null)
        {
            return;
        }

        lock (_gate)
        {
            _layouts.Clear();
            _layouts.AddRange(previous);
        }
    }

    private void ReadFromDisk()
    {
        var path = Path.Combine(_directory, FileName);
        if (!File.Exists(path))
        {
            lock (_gate)
            {
                _layouts.Clear();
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

        List<WindowLayout> parsed;
        try
        {
            parsed = Parse(json);
        }
        catch (JsonException)
        {
            Quarantine(path);
            lock (_gate)
            {
                _layouts.Clear();
                _recoveredUnreadable = true;
                _loadProblem = UnreadableMessage;
            }

            return;
        }

        lock (_gate)
        {
            _layouts.Clear();
            _layouts.AddRange(parsed);
            _recoveredUnreadable = false;
            _loadProblem = null;
        }
    }

    private int IndexOfName(string name)
    {
        for (var index = 0; index < _layouts.Count; index++)
        {
            if (string.Equals(_layouts[index].Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return index;
            }
        }

        return -1;
    }

    private static SavedWindow[] CopyWindows(IReadOnlyList<SavedWindow>? windows)
    {
        if (windows is null || windows.Count == 0)
        {
            return Array.Empty<SavedWindow>();
        }

        var copy = new List<SavedWindow>(windows.Count);
        foreach (var window in windows)
        {
            if (window is null)
            {
                continue;
            }

            var processName = window.ProcessName?.Trim();
            if (string.IsNullOrEmpty(processName))
            {
                continue;
            }

            copy.Add(window with { ProcessName = processName });
        }

        return copy.ToArray();
    }

    private static string Serialize(IReadOnlyList<WindowLayout> layouts)
    {
        var array = new JsonArray();
        foreach (var layout in layouts)
        {
            var windows = new JsonArray();
            foreach (var window in layout.Windows)
            {
                windows.Add(new JsonObject
                {
                    ["processName"] = window.ProcessName,
                    ["left"] = window.Left,
                    ["top"] = window.Top,
                    ["width"] = window.Width,
                    ["height"] = window.Height,
                    ["minimized"] = window.Minimized
                });
            }

            array.Add(new JsonObject
            {
                ["name"] = layout.Name,
                ["windows"] = windows
            });
        }

        var root = new JsonObject
        {
            ["version"] = 1,
            ["layouts"] = array
        };
        return root.ToJsonString(WriteOptions);
    }

    private static List<WindowLayout> Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("Window layouts must be a JSON object.");
        }

        if (!root.TryGetProperty("layouts", out var layoutsElement))
        {
            return new List<WindowLayout>();
        }

        if (layoutsElement.ValueKind != JsonValueKind.Array)
        {
            throw new JsonException("Window layouts must be an array.");
        }

        var layouts = new List<WindowLayout>();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in layoutsElement.EnumerateArray())
        {
            var layout = TryReadLayout(item);
            if (layout is null || !names.Add(layout.Name))
            {
                continue;
            }

            layouts.Add(layout);
        }

        return layouts;
    }

    private static WindowLayout? TryReadLayout(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object
            || !item.TryGetProperty("name", out var nameElement)
            || nameElement.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        string name;
        try
        {
            name = WindowLayoutDocument.NormalizeName(nameElement.GetString() ?? string.Empty);
        }
        catch (ArgumentException)
        {
            return null;
        }

        var windows = new List<SavedWindow>();
        if (item.TryGetProperty("windows", out var windowsElement))
        {
            if (windowsElement.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            foreach (var windowElement in windowsElement.EnumerateArray())
            {
                var window = TryReadWindow(windowElement);
                if (window is not null)
                {
                    windows.Add(window);
                }
            }
        }

        return new WindowLayout(name, windows);
    }

    private static SavedWindow? TryReadWindow(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object
            || !item.TryGetProperty("processName", out var nameElement)
            || nameElement.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var processName = nameElement.GetString()?.Trim();
        if (string.IsNullOrEmpty(processName))
        {
            return null;
        }

        if (!TryReadInt(item, "left", out var left)
            || !TryReadInt(item, "top", out var top)
            || !TryReadInt(item, "width", out var width)
            || !TryReadInt(item, "height", out var height))
        {
            return null;
        }

        var minimized = item.TryGetProperty("minimized", out var minimizedElement)
            && minimizedElement.ValueKind == JsonValueKind.True;

        return new SavedWindow(processName, left, top, width, height, minimized);
    }

    private static bool TryReadInt(JsonElement item, string name, out int value)
    {
        value = 0;
        return item.TryGetProperty(name, out var element)
            && element.ValueKind == JsonValueKind.Number
            && element.TryGetInt32(out value);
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
            ?? throw new IOException($"Window layout path '{path}' has no directory.");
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
