using System.Windows.Threading;
using Trayforge.Modules.SystemMonitor;

namespace Trayforge.Shell;

/// <summary>
/// Forwards monitor tooltip text to the tray icon. The module can start before
/// the icon exists, so the latest text is applied when <see cref="Attach"/> runs.
/// </summary>
internal sealed class TrayTooltip : ITrayTooltip
{
    private readonly Dispatcher _dispatcher;
    private TrayIconController? _tray;
    private string? _pending;
    private bool _hasPending;

    public TrayTooltip()
    {
        _dispatcher = Dispatcher.CurrentDispatcher;
    }

    public void Attach(TrayIconController tray)
    {
        ArgumentNullException.ThrowIfNull(tray);
        Dispatch(() =>
        {
            _tray = tray;
            if (_hasPending)
            {
                Apply(_pending);
            }
        });
    }

    public void Show(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        Dispatch(() =>
        {
            _pending = text;
            _hasPending = true;
            Apply(text);
        });
    }

    public void Clear()
    {
        Dispatch(() =>
        {
            _pending = null;
            _hasPending = false;
            Apply(null);
        });
    }

    private void Apply(string? text)
    {
        if (_tray is null)
        {
            return;
        }

        if (text is null)
        {
            _tray.ClearTooltipOverride();
            return;
        }

        _tray.SetTooltipOverride(text);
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
