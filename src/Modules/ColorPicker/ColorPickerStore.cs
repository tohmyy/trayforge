using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Trayforge.Modules.ColorPicker;

/// <summary>
/// The last few sampled colors and the last copy format, stored as JSON in the module directory.
/// The newest color is first. The list keeps at most <see cref="MaxColors"/> entries.
/// Sampling or copying a color that is already in the list moves that color to the front.
/// Colors stay stored as <c>#RRGGBB</c>. Copying writes the remembered format.
/// A missing file is an empty list and hex. A file that is not JSON is moved aside and the list is left empty.
/// </summary>
public sealed class ColorPickerStore
{
    public const string FileName = "recent.json";
    public const string UnreadableFileName = "recent.json.unreadable";
    public const int MaxColors = 8;

    private const string UnreadableMessage = "Couldn't read recent colors. The file was kept aside and the list is empty.";
    private const string IoMessage = "Couldn't read recent colors.";

    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);
    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly object _gate = new();
    private readonly string _directory;
    private readonly IClipboard _clipboard;
    private readonly List<string> _colors = new();
    private ColorFormat _format = ColorFormats.Default;
    private string? _loadProblem;
    private bool _recoveredUnreadable;

    private ColorPickerStore(string directory, IClipboard clipboard)
    {
        _directory = directory;
        _clipboard = clipboard;
    }

    /// <summary>Raised after the color list changes. Called on the thread that changed it.</summary>
    public event EventHandler? Changed;

    /// <summary>A snapshot of the recent colors, newest first.</summary>
    public IReadOnlyList<string> Colors
    {
        get
        {
            lock (_gate)
            {
                return _colors.ToArray();
            }
        }
    }

    /// <summary>
    /// The last format used to copy a color. Hex until the user chooses another format.
    /// </summary>
    public ColorFormat Format
    {
        get
        {
            lock (_gate)
            {
                return _format;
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

    public static ColorPickerStore Load(string directory, IClipboard clipboard)
    {
        ArgumentNullException.ThrowIfNull(clipboard);
        var store = new ColorPickerStore(RequireDirectory(directory), clipboard);
        store.ReadFromDisk();
        return store;
    }

    /// <summary>
    /// Reads the recent-color file again. A missing file clears the list.
    /// A corrupt file is kept aside. This does not throw for those cases.
    /// </summary>
    public void Reload()
    {
        ReadFromDisk();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Remembers <paramref name="hex"/> as the newest color and writes the file.
    /// The value is stored as <c>#RRGGBB</c>. A color already in the list moves to the front.
    /// When the list is past <see cref="MaxColors"/>, the oldest colors are dropped.
    /// A failed write leaves the previous list in place.
    /// </summary>
    public void Remember(string hex)
    {
        if (!ColorHex.TryNormalize(hex, out var normalized))
        {
            throw new ArgumentException("A recent color must be a six-digit hex value.", nameof(hex));
        }

        string[] previous;
        string? previousProblem;
        var previousRecovered = false;
        lock (_gate)
        {
            previous = _colors.ToArray();
            previousProblem = _loadProblem;
            previousRecovered = _recoveredUnreadable;
            PromoteUnlocked(normalized);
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
                    _colors.Clear();
                    _colors.AddRange(previous);
                    _loadProblem = previousProblem;
                    _recoveredUnreadable = previousRecovered;
                }
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Remembers <paramref name="format"/> as the last format used and writes the file.
    /// Choosing the format that is already saved does nothing.
    /// A failed write leaves the previous format in place.
    /// </summary>
    public void SetFormat(ColorFormat format)
    {
        if (!ColorFormats.IsDefined(format))
        {
            throw new ArgumentOutOfRangeException(nameof(format), format, "The copy format must be hex, RGB, or HSL.");
        }

        ColorFormat previous;
        string? previousProblem;
        var previousRecovered = false;
        lock (_gate)
        {
            if (_format == format)
            {
                return;
            }

            previous = _format;
            previousProblem = _loadProblem;
            previousRecovered = _recoveredUnreadable;
            _format = format;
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
                    _format = previous;
                    _loadProblem = previousProblem;
                    _recoveredUnreadable = previousRecovered;
                }
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Copies a saved color back to the clipboard in the remembered format.
    /// Returns false when <paramref name="hex"/> is not in the list.
    /// An older color is moved to the front after the write succeeds.
    /// </summary>
    public bool Copy(string hex)
    {
        if (!ColorHex.TryParse(hex, out var color) || !ColorHex.TryNormalize(hex, out var normalized))
        {
            return false;
        }

        var index = IndexOf(normalized);
        if (index < 0)
        {
            return false;
        }

        ColorFormat format;
        lock (_gate)
        {
            format = _format;
        }

        _clipboard.WriteText(ColorFormats.Format(color, format));
        if (index == 0)
        {
            return true;
        }

        Remember(normalized);
        return true;
    }

    private int IndexOf(string hex)
    {
        lock (_gate)
        {
            for (var i = 0; i < _colors.Count; i++)
            {
                if (string.Equals(_colors[i], hex, StringComparison.Ordinal))
                {
                    return i;
                }
            }
        }

        return -1;
    }

    private void PromoteUnlocked(string hex)
    {
        for (var i = 0; i < _colors.Count; i++)
        {
            if (string.Equals(_colors[i], hex, StringComparison.Ordinal))
            {
                _colors.RemoveAt(i);
                break;
            }
        }

        _colors.Insert(0, hex);
        if (_colors.Count > MaxColors)
        {
            _colors.RemoveRange(MaxColors, _colors.Count - MaxColors);
        }
    }

    private void Save()
    {
        string[] snapshot;
        ColorFormat format;
        lock (_gate)
        {
            snapshot = _colors.ToArray();
            format = _format;
        }

        Directory.CreateDirectory(_directory);
        WriteAtomically(Path.Combine(_directory, FileName), Serialize(snapshot, format));
    }

    private void ReadFromDisk()
    {
        var path = Path.Combine(_directory, FileName);
        if (!File.Exists(path))
        {
            lock (_gate)
            {
                _colors.Clear();
                _format = ColorFormats.Default;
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

        ParsedStore parsed;
        try
        {
            parsed = Parse(json);
        }
        catch (JsonException)
        {
            Quarantine(path);
            lock (_gate)
            {
                _colors.Clear();
                _format = ColorFormats.Default;
                _recoveredUnreadable = true;
                _loadProblem = UnreadableMessage;
            }

            return;
        }

        lock (_gate)
        {
            _colors.Clear();
            _colors.AddRange(parsed.Colors);
            _format = parsed.Format;
            _recoveredUnreadable = false;
            _loadProblem = null;
        }
    }

    private static string Serialize(IReadOnlyList<string> colors, ColorFormat format)
    {
        var array = new JsonArray();
        foreach (var color in colors)
        {
            array.Add(JsonValue.Create(color));
        }

        var root = new JsonObject
        {
            ["version"] = 1,
            ["format"] = ColorFormats.Name(format),
            ["colors"] = array
        };
        return root.ToJsonString(WriteOptions);
    }

    private static ParsedStore Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("Recent colors must be a JSON object.");
        }

        var format = ColorFormats.Default;
        if (root.TryGetProperty("format", out var formatElement) && formatElement.ValueKind == JsonValueKind.String)
        {
            format = ColorFormats.ParseOrDefault(formatElement.GetString());
        }

        if (!root.TryGetProperty("colors", out var colorsElement))
        {
            return new ParsedStore(new List<string>(), format);
        }

        if (colorsElement.ValueKind != JsonValueKind.Array)
        {
            throw new JsonException("Recent colors must be an array.");
        }

        var colors = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in colorsElement.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String || !ColorHex.TryNormalize(item.GetString(), out var hex))
            {
                continue;
            }

            if (!seen.Add(hex))
            {
                continue;
            }

            colors.Add(hex);
            if (colors.Count == MaxColors)
            {
                break;
            }
        }

        return new ParsedStore(colors, format);
    }

    private readonly record struct ParsedStore(List<string> Colors, ColorFormat Format);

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
            ?? throw new IOException($"Recent color path '{path}' has no directory.");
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
