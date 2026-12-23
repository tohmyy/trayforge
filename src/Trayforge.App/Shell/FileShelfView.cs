using System.Windows;
using System.Windows.Threading;
using Trayforge.Modules.FileShelf;

namespace Trayforge.Shell;

/// <summary>
/// WPF window for <see cref="FileShelfStore"/>. Closing the window hides it.
/// The shelf stays available until <see cref="Close"/>, and <see cref="Open"/> shows it again.
/// </summary>
internal sealed class FileShelfView : IFileShelfView
{
    private readonly Dispatcher _dispatcher;
    private FileShelfStore? _shelf;
    private FileShelfWindow? _window;

    public FileShelfView()
    {
        _dispatcher = Dispatcher.CurrentDispatcher;
    }

    public bool CanOpen => _shelf is not null;

    public void Show(FileShelfStore shelf)
    {
        ArgumentNullException.ThrowIfNull(shelf);
        Dispatch(() =>
        {
            if (!ReferenceEquals(_shelf, shelf))
            {
                _shelf = shelf;
                CloseWindow();
            }

            ShowWindow();
        });
    }

    public void Open()
    {
        Dispatch(() =>
        {
            if (_shelf is null)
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
            _shelf = null;
            CloseWindow();
        });
    }

    private void ShowWindow()
    {
        if (_shelf is null)
        {
            return;
        }

        if (_window is null)
        {
            _window = new FileShelfWindow(_shelf);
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
