using System.Text.Json;
using Trayforge.Core.Modules;

namespace Trayforge.Modules.ClipboardHistory;

/// <summary>
/// Records plain-text clipboard changes while it is on, stores them in the module
/// folder, and shows them in a window. Choosing an entry copies that text back.
/// The window filters the list as you type, and Enter copies the highlighted entry.
/// Pause ignores new copies. The saved maximum drops the oldest entries. Clear removes the list.
/// </summary>
public sealed class ClipboardHistoryModule : TrayModuleBase
{
    public const string ModuleId = "clipboard-history";
    public const string DisplayName = "Clipboard history";
    public const string Summary = "Records text you copy while this module is on and shows it in a window. Search the list, then choose an entry or press Enter to copy it again. Pictures and other non-text data are ignored.";
    public const string MaxEntriesSetting = "maxEntries";
    public const string PausedSetting = "paused";
    public const string ClearAction = "clearHistory";
    public const int DefaultMaxEntries = 50;
    public const int MinimumMaxEntries = 1;
    public const int MaximumMaxEntries = 500;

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
            try
            {
                _history.SetMaximumEntries(ReadMaxEntries(context.Settings));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                context.Log.ReportError(Id, "Couldn't apply the clipboard history limit.", ex);
            }

            _changes.Changed += OnClipboardChanged;
            _changes.Start();
            _view.Show(_history);
            context.Log.Info(
                Id,
                IsPaused(context.Settings)
                    ? "Clipboard recording is paused. New copies are ignored."
                    : "Watching the clipboard for copied text.");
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

    protected override void OnSettingsUpdated(IModuleContext context)
    {
        var history = _history;
        if (history is null)
        {
            return;
        }

        try
        {
            history.SetMaximumEntries(ReadMaxEntries(context.Settings));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            context.Log.ReportError(Id, "Couldn't apply the clipboard history limit.", ex);
        }

        context.Log.Info(
            Id,
            IsPaused(context.Settings)
                ? "Clipboard recording is paused. New copies are ignored."
                : "Clipboard recording is on.");
    }

    public override bool TryRunAction(string key)
    {
        if (!string.Equals(key, ClearAction, StringComparison.Ordinal))
        {
            return false;
        }

        var context = Context;
        var history = _history;
        if (context is null || history is null)
        {
            return false;
        }

        history.Clear();
        context.Log.Info(Id, "Clipboard history cleared.");
        return true;
    }

    private static bool IsPaused(ISettingsReader settings)
        => settings.GetBoolean(ModuleId, PausedSetting, defaultValue: false);

    private static int ReadMaxEntries(ISettingsReader settings)
    {
        var value = settings.GetInteger(ModuleId, MaxEntriesSetting, DefaultMaxEntries);
        if (value < MinimumMaxEntries || value > MaximumMaxEntries)
        {
            return DefaultMaxEntries;
        }

        return value;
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

        if (IsPaused(context.Settings))
        {
            return;
        }

        try
        {
            history.SetMaximumEntries(ReadMaxEntries(context.Settings));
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
