using System.Text.Json;
using Trayforge.Core.Modules;

namespace Trayforge.Modules.ClipboardHistory;

/// <summary>
/// Records plain-text clipboard changes while it is on, stores them in the module
/// folder, and shows them in a window. Choosing an entry copies that text back.
/// </summary>
public sealed class ClipboardHistoryModule : TrayModuleBase
{
    public const string ModuleId = "clipboard-history";
    public const string DisplayName = "Clipboard history";
    public const string Summary = "Records text you copy while this module is on and shows it in a window. Choose an entry to copy it again. Pictures and other non-text data are ignored.";

    private readonly IClipboard _clipboard;
    private readonly IClipboardChangeSource _changes;
    private readonly IClipboardHistoryView _view;
    private ClipboardHistoryStore? _history;

    public ClipboardHistoryModule(IClipboard clipboard, IClipboardChangeSource changes, IClipboardHistoryView view)
        : base(ModuleId, DisplayName, Summary)
    {
        ArgumentNullException.ThrowIfNull(clipboard);
        ArgumentNullException.ThrowIfNull(changes);
        ArgumentNullException.ThrowIfNull(view);
        _clipboard = clipboard;
        _changes = changes;
        _view = view;
    }

    protected override void OnEnable(IModuleContext context)
    {
        var ready = false;
        try
        {
            _history = OpenHistory(context);
            _changes.Changed += OnClipboardChanged;
            _changes.Start();
            _view.Show(_history);
            context.Log.Info(Id, "Watching the clipboard for copied text.");
            ready = true;
        }
        finally
        {
            if (!ready)
            {
                _changes.Changed -= OnClipboardChanged;
                _changes.StopListening();
                _view.Close();
                _history = null;
            }
        }
    }

    protected override void OnDisable()
    {
        _changes.Changed -= OnClipboardChanged;
        try
        {
            _changes.StopListening();
        }
        finally
        {
            _view.Close();
            _history = null;
        }
    }

    private ClipboardHistoryStore OpenHistory(IModuleContext context)
    {
        var directory = context.PrepareStorageDirectory();
        try
        {
            return ClipboardHistoryStore.Load(directory, _clipboard);
        }
        catch (JsonException ex)
        {
            ReportUnreadable(context, ex);
            Quarantine(directory);
            return ClipboardHistoryStore.Create(directory, _clipboard);
        }
        catch (IOException ex)
        {
            ReportUnreadable(context, ex);
            return ClipboardHistoryStore.Create(directory, _clipboard);
        }
        catch (UnauthorizedAccessException ex)
        {
            ReportUnreadable(context, ex);
            return ClipboardHistoryStore.Create(directory, _clipboard);
        }
    }

    private void ReportUnreadable(IModuleContext context, Exception exception)
    {
        context.Log.ReportError(
            Id,
            "Couldn't read saved clipboard history. New copies will start a new list.",
            exception);
    }

    private static void Quarantine(string directory)
    {
        var path = Path.Combine(directory, ClipboardHistoryStore.FileName);
        var backup = Path.Combine(directory, ClipboardHistoryStore.UnreadableFileName);
        try
        {
            if (File.Exists(path))
            {
                File.Move(path, backup, overwrite: true);
            }
        }
        catch (IOException)
        {
            // The read error is already logged. The next save replaces the file.
        }
        catch (UnauthorizedAccessException)
        {
            // The read error is already logged. The next save replaces the file.
        }
    }

    private void OnClipboardChanged(object? sender, EventArgs e)
    {
        var history = _history;
        var context = Context;
        if (history is null || context is null)
        {
            return;
        }

        try
        {
            history.Record(_clipboard.ReadText());
        }
#pragma warning disable CA1031 // A clipboard notification must not escape into the window procedure.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            context.Log.ReportError(Id, "Couldn't record the clipboard.", ex);
        }
    }
}
