using System.Runtime.InteropServices;
using Trayforge.Core.Modules;

namespace Trayforge.Modules.VolumeMixer;

/// <summary>
/// Lists current audio sessions while it is on. Each row shows the process name,
/// a mute button, and a volume slider. Volume and mute are remembered per process
/// name in the module folder and reapplied when a matching session appears.
/// Turning the module off closes the window and leaves that memory where it is.
/// </summary>
public sealed class VolumeMixerModule : TrayModuleBase
{
    public const string ModuleId = "volume-mixer";
    public const string DisplayName = "Per-app volume";
    public const string Summary = "Lists current audio sessions with the process name, a mute button, and a volume slider. Volume and mute are remembered per process name and reapplied when that app plays again.";

    private readonly IAudioSessionCatalog _catalog;
    private readonly IVolumeMixerView _view;
    private VolumeMixerViewModel? _viewModel;

    public VolumeMixerModule(IAudioSessionCatalog catalog, IVolumeMixerView view)
        : base(ModuleId, DisplayName, Summary)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(view);
        _catalog = catalog;
        _view = view;
    }

    protected override void OnEnable(IModuleContext context)
    {
        var ready = false;
        try
        {
            var directory = context.PrepareStorageDirectory();
            var store = VolumeMemoryStore.Load(directory);
            if (store.LoadProblem is string problem)
            {
                context.Log.ReportError(Id, problem);
            }

            _viewModel = new VolumeMixerViewModel(_catalog, new VolumeMemory(store));
            try
            {
                _viewModel.Refresh();
            }
            catch (Exception ex) when (IsListFailure(ex))
            {
                context.Log.ReportError(Id, "Couldn't list audio sessions.", ex);
            }

            _view.Show(_viewModel);
            context.Log.Info(Id, "Per-app volume is showing current audio sessions. Volume and mute are remembered per process name.");
            ready = true;
        }
        finally
        {
            if (!ready)
            {
                _view.Close();
                _viewModel?.ReleaseSessions();
                _viewModel = null;
            }
        }
    }

    protected override void OnDisable()
    {
        try
        {
            _view.Close();
        }
        finally
        {
            _viewModel?.ReleaseSessions();
            _viewModel = null;
        }
    }

    private static bool IsListFailure(Exception exception)
        => exception is PlatformNotSupportedException
            or InvalidOperationException
            or COMException
            or UnauthorizedAccessException;
}
