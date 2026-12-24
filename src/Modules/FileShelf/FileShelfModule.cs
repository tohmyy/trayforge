using Trayforge.Core.Modules;

namespace Trayforge.Modules.FileShelf;

/// <summary>
/// Paths dropped onto a window, stored as JSON in the module folder.
/// An entry can be dragged back out, pinned, or removed. Missing-file cleanup
/// drops unpinned paths whose files are gone and keeps pinned entries.
/// Turning the module off closes the window and leaves the file where it is.
/// </summary>
public sealed class FileShelfModule : TrayModuleBase
{
    public const string ModuleId = "file-shelf";
    public const string DisplayName = "File shelf";
    public const string Summary = "Keeps files and folders you drop onto a window. Drag an entry back out to use it again. Pin an entry to keep it, remove one, or drop unpinned paths whose files are gone.";

    private readonly FileShelfStore _store;
    private readonly IFileShelfView _view;

    public FileShelfModule(FileShelfStore store, IFileShelfView view)
        : base(ModuleId, DisplayName, Summary)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(view);
        _store = store;
        _view = view;
    }

    protected override void OnEnable(IModuleContext context)
    {
        var ready = false;
        try
        {
            context.PrepareStorageDirectory();
            _store.Reload();
            if (_store.LoadProblem is string problem)
            {
                context.Log.ReportError(Id, problem);
            }

            _view.Show(_store);
            context.Log.Info(Id, "Drop files onto the file shelf. Drag an entry back out to use it again.");
            ready = true;
        }
        finally
        {
            if (!ready)
            {
                _view.Close();
            }
        }
    }

    protected override void OnDisable() => _view.Close();
}
