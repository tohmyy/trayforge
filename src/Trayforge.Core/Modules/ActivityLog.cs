namespace Trayforge.Core.Modules;

/// <summary>
/// In-memory record of the messages already sent to <see cref="IModuleLog"/>:
/// module start, stop, settings changes, and errors. <see cref="GetEntries"/> returns the
/// newest entry first. When the log is full, the oldest entry is dropped. Nothing is written
/// to disk. Each message is also forwarded to the inner log when one was supplied.
/// </summary>
public sealed class ActivityLog : IModuleLog
{
    public const int DefaultCapacity = 200;

    private readonly int _capacity;
    private readonly IModuleLog? _inner;
    private readonly object _gate = new();
    private readonly List<ActivityEntry> _entries = new();

    public ActivityLog(int capacity = DefaultCapacity, IModuleLog? inner = null)
    {
        if (capacity < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "Activity log capacity must be at least 1.");
        }

        _capacity = capacity;
        _inner = inner;
    }

    public event EventHandler? Changed;

    /// <summary>A snapshot of the log, newest entry first.</summary>
    public IReadOnlyList<ActivityEntry> GetEntries()
    {
        lock (_gate)
        {
            return _entries.ToArray();
        }
    }

    public void Info(string moduleId, string message)
    {
        ArgumentNullException.ThrowIfNull(moduleId);
        ArgumentNullException.ThrowIfNull(message);
        var changed = Remember(moduleId, message, isError: false);
        _inner?.Info(moduleId, message);
        changed?.Invoke(this, EventArgs.Empty);
    }

    public void ReportError(string moduleId, string message, Exception? exception = null)
    {
        ArgumentNullException.ThrowIfNull(moduleId);
        ArgumentNullException.ThrowIfNull(message);
        var changed = Remember(moduleId, Format(message, exception), isError: true);
        _inner?.ReportError(moduleId, message, exception);
        changed?.Invoke(this, EventArgs.Empty);
    }

    private EventHandler? Remember(string moduleId, string message, bool isError)
    {
        var entry = new ActivityEntry(DateTimeOffset.UtcNow, moduleId, message, isError);
        lock (_gate)
        {
            _entries.Insert(0, entry);
            if (_entries.Count > _capacity)
            {
                _entries.RemoveAt(_entries.Count - 1);
            }

            return Changed;
        }
    }

    private static string Format(string message, Exception? exception)
        => exception is null ? message : message + " " + exception.GetType().Name + ": " + exception.Message;
}
