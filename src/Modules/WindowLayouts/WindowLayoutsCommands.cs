namespace Trayforge.Modules.WindowLayouts;

/// <summary>
/// The tray commands for saving and restoring a window layout.
/// <see cref="IsAvailable"/> is true only while the module is enabled, and
/// the commands do nothing while it is false.
/// A cancelled or blank name writes nothing. A cancelled restore moves nothing.
/// </summary>
public sealed class WindowLayoutsCommands
{
    private readonly IWindowEnumerator _enumerator;
    private readonly IWindowMover _mover;
    private readonly ILayoutNamePrompt _prompt;
    private readonly ILayoutRestorePrompt _restorePrompt;
    private readonly WindowLayoutStore _store;
    private bool _busy;

    public WindowLayoutsCommands(
        IWindowEnumerator enumerator,
        IWindowMover mover,
        ILayoutNamePrompt prompt,
        ILayoutRestorePrompt restorePrompt,
        WindowLayoutStore store)
    {
        ArgumentNullException.ThrowIfNull(enumerator);
        ArgumentNullException.ThrowIfNull(mover);
        ArgumentNullException.ThrowIfNull(prompt);
        ArgumentNullException.ThrowIfNull(restorePrompt);
        ArgumentNullException.ThrowIfNull(store);
        _enumerator = enumerator;
        _mover = mover;
        _prompt = prompt;
        _restorePrompt = restorePrompt;
        _store = store;
    }

    public bool IsAvailable { get; private set; }

    internal void SetAvailable(bool available) => IsAvailable = available;

    /// <summary>
    /// Asks for a name, records the current visible top-level windows, and writes the layout.
    /// Returns the saved name, or null when the module is off, a command is already open,
    /// or the user cancels or leaves the name blank.
    /// </summary>
    public string? SaveLayout()
    {
        if (!IsAvailable || _busy)
        {
            return null;
        }

        _busy = true;
        try
        {
            var entered = _prompt.AskForName();
            if (string.IsNullOrWhiteSpace(entered))
            {
                return null;
            }

            var windows = _enumerator.ListVisibleTopLevelWindows();
            var layout = WindowLayoutDocument.Capture(entered, windows);
            return _store.Save(layout).Name;
        }
        finally
        {
            _busy = false;
        }
    }

    /// <summary>
    /// Asks which saved layout to restore, then moves running windows whose process
    /// name matches. Windows whose process name is not running are skipped.
    /// Returns null when the module is off, a command is already open, the user cancels,
    /// or the chosen name is not a saved layout.
    /// </summary>
    public LayoutRestoreResult? RestoreLayout()
    {
        if (!IsAvailable || _busy)
        {
            return null;
        }

        _busy = true;
        try
        {
            var names = LayoutNames();
            var chosen = _restorePrompt.AskForLayout(names);
            if (string.IsNullOrWhiteSpace(chosen))
            {
                return null;
            }

            var layout = FindLayout(chosen);
            if (layout is null)
            {
                return null;
            }

            var windows = _enumerator.ListVisibleTopLevelWindows();
            return WindowLayoutRestore.Apply(layout, windows, _mover);
        }
        finally
        {
            _busy = false;
        }
    }

    private string[] LayoutNames()
    {
        var layouts = _store.Layouts;
        var names = new string[layouts.Count];
        for (var index = 0; index < layouts.Count; index++)
        {
            names[index] = layouts[index].Name;
        }

        return names;
    }

    private WindowLayout? FindLayout(string name)
    {
        var trimmed = name.Trim();
        foreach (var layout in _store.Layouts)
        {
            if (string.Equals(layout.Name, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                return layout;
            }
        }

        return null;
    }
}
