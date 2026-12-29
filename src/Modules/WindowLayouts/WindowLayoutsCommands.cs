namespace Trayforge.Modules.WindowLayouts;

/// <summary>
/// The tray command for saving a window layout.
/// <see cref="IsAvailable"/> is true only while the module is enabled, and
/// <see cref="SaveLayout"/> does nothing while it is false.
/// A cancelled or blank name writes nothing.
/// </summary>
public sealed class WindowLayoutsCommands
{
    private readonly IWindowEnumerator _enumerator;
    private readonly ILayoutNamePrompt _prompt;
    private readonly WindowLayoutStore _store;
    private bool _saving;

    public WindowLayoutsCommands(
        IWindowEnumerator enumerator,
        ILayoutNamePrompt prompt,
        WindowLayoutStore store)
    {
        ArgumentNullException.ThrowIfNull(enumerator);
        ArgumentNullException.ThrowIfNull(prompt);
        ArgumentNullException.ThrowIfNull(store);
        _enumerator = enumerator;
        _prompt = prompt;
        _store = store;
    }

    public bool IsAvailable { get; private set; }

    internal void SetAvailable(bool available) => IsAvailable = available;

    /// <summary>
    /// Asks for a name, records the current visible top-level windows, and writes the layout.
    /// Returns the saved name, or null when the module is off, a save is already open,
    /// or the user cancels or leaves the name blank.
    /// </summary>
    public string? SaveLayout()
    {
        if (!IsAvailable || _saving)
        {
            return null;
        }

        _saving = true;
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
            _saving = false;
        }
    }
}
