using System.Windows.Threading;
using Trayforge.Modules.SystemMonitor;

namespace Trayforge.Shell;

/// <summary>
/// Forwards a module notification to the tray icon balloon. The module can
/// start before the icon exists, so the latest request is shown when
/// <see cref="Attach"/> runs.
/// </summary>
internal sealed class TrayNotification : ITrayNotification
{
    private readonly Dispatcher _dispatcher;
    private TrayIconController? _tray;
    private string? _pendingTitle;
    private string? _pendingMessage;

    public TrayNotification()
    {
        _dispatcher = Dispatcher.CurrentDispatcher;
    }

    public void Attach(TrayIconController tray)
    {
        ArgumentNullException.ThrowIfNull(tray);
        Dispatch(() =>
        {
            _tray = tray;
            if (_pendingTitle is not null && _pendingMessage is not null)
            {
                tray.ShowNotification(_pendingTitle, _pendingMessage);
                _pendingTitle = null;
                _pendingMessage = null;
            }
        });
    }

    public void Show(string title, string message)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(message);
        Dispatch(() =>
        {
            if (_tray is null)
            {
                _pendingTitle = title;
                _pendingMessage = message;
                return;
            }

            _tray.ShowNotification(title, message);
        });
    }

    private void Dispatch(Action action)
    {
        if (_dispatcher.CheckAccess())
        {
            action();
            return;
        }

        try
        {
            _dispatcher.Invoke(action);
        }
        catch (InvalidOperationException)
        {
            // The dispatcher is already shutting down.
        }
    }
}
