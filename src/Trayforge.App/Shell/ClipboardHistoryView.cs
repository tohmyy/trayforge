using System.Windows;
using System.Windows.Threading;
using Trayforge.Modules.ClipboardHistory;

namespace Trayforge.Shell;

/// <summary>
/// WPF window for <see cref="ClipboardHistoryStore"/>. Closing the window hides it.
/// The history keeps recording until <see cref="Close"/>, and <see cref="Open"/> shows it again.
/// </summary>
internal sealed class ClipboardHistoryView : IClipboardHistoryView
{
    private readonly Dispatcher _dispatcher;
    private ClipboardHistoryStore? _history;
    private ClipboardHistoryWindow? _window;

    public ClipboardHistoryView()
    {
        _dispatcher = Dispatcher.CurrentDispatcher;
    }

    public bool CanOpen => _history is not null;

    public void Show(ClipboardHistoryStore history)
    {
        ArgumentNullException.ThrowIfNull(history);
        Dispatch(() =>
        {
            if (!ReferenceEquals(_history, history))
            {
                _history = history;
                CloseWindow();
            }

            ShowWindow();
        });
    }

    public void Open()
    {
        Dispatch(() =>
        {
            if (_history is null)
            {
                return;
            }

            ShowWindow();
        });
    }

    public void Close()
    {
        Dispatch(() =>
        {
            _history = null;
            CloseWindow();
        });
    }

    private void ShowWindow()
    {
        if (_history is null)
        {
            return;
        }

        if (_window is null)
        {
            _window = new ClipboardHistoryWindow(_history);
            _window.Closed += (_, _) => _window = null;
        }

        if (!_window.IsVisible)
        {
            _window.Show();
        }

        if (_window.WindowState == WindowState.Minimized)
        {
            _window.WindowState = WindowState.Normal;
        }

        _window.Activate();
        _window.Topmost = true;
        _window.Topmost = false;
        _window.Focus();
        _window.FocusSearch();
    }

    private void CloseWindow()
    {
        var window = _window;
        _window = null;
        if (window is null)
        {
            return;
        }

        try
        {
            window.Close();
        }
        catch (InvalidOperationException)
        {
            // The dispatcher is already shutting down.
        }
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
