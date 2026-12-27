using System.Windows;
using System.Windows.Threading;
using Trayforge.Modules.VolumeMixer;

namespace Trayforge.Shell;

/// <summary>
/// WPF window for <see cref="VolumeMixerViewModel"/>. Closing the window hides it.
/// The mixer stays available until <see cref="Close"/>, and <see cref="Open"/> shows it again.
/// </summary>
internal sealed class VolumeMixerView : IVolumeMixerView
{
    private readonly Dispatcher _dispatcher;
    private VolumeMixerViewModel? _viewModel;
    private VolumeMixerWindow? _window;

    public VolumeMixerView()
    {
        _dispatcher = Dispatcher.CurrentDispatcher;
    }

    public bool CanOpen => _viewModel is not null;

    public void Show(VolumeMixerViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        Dispatch(() =>
        {
            if (!ReferenceEquals(_viewModel, viewModel))
            {
                _viewModel = viewModel;
                CloseWindow();
            }

            ShowWindow();
        });
    }

    public void Open()
    {
        Dispatch(() =>
        {
            if (_viewModel is null)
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
            _viewModel = null;
            CloseWindow();
        });
    }

    private void ShowWindow()
    {
        if (_viewModel is null)
        {
            return;
        }

        if (_window is null)
        {
            _window = new VolumeMixerWindow(_viewModel);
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
