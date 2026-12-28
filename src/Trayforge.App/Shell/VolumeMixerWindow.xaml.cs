using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Trayforge.Modules.VolumeMixer;

namespace Trayforge.Shell;

public partial class VolumeMixerWindow : Window
{
    private const string DefaultStatus = "Mute a session, or drag its slider to change that app's volume. The mixer remembers it for the next time that app plays.";

    private readonly VolumeMixerViewModel _viewModel;
    private readonly DispatcherTimer _refreshTimer;
    private bool _closed;
    private bool _adjusting;
    private bool _refreshing;

    public VolumeMixerWindow(VolumeMixerViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        _viewModel = viewModel;

        InitializeComponent();
        _viewModel.Changed += OnViewModelChanged;
        _refreshTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _refreshTimer.Tick += OnRefreshTick;
        Closed += (_, _) =>
        {
            _closed = true;
            _refreshTimer.Stop();
            _refreshTimer.Tick -= OnRefreshTick;
            _viewModel.Changed -= OnViewModelChanged;
        };
        TrySetWindowIcon();
        Refresh();
        _refreshTimer.Start();
    }

    private void OnViewModelChanged(object? sender, EventArgs e)
    {
        if (_closed || _adjusting)
        {
            return;
        }

        Dispatcher.BeginInvoke(new Action(RefreshIfOpen));
    }

    private void OnRefreshTick(object? sender, EventArgs e)
    {
        if (_closed || _adjusting)
        {
            return;
        }

        try
        {
            _viewModel.Refresh();
        }
        catch (Exception ex) when (IsListFailure(ex))
        {
            StatusText.Text = ex.Message;
        }
    }

    private void RefreshIfOpen()
    {
        if (_closed || _adjusting)
        {
            return;
        }

        Refresh();
    }

    private void Refresh()
    {
        _refreshing = true;
        try
        {
            var sessions = _viewModel.Sessions;
            if (sessions.Count == 0)
            {
                EmptyText.Visibility = Visibility.Visible;
                EntryScroll.Visibility = Visibility.Collapsed;
                EntryList.ItemsSource = null;
                StatusText.Text = DefaultStatus;
                return;
            }

            var rows = new VolumeMixerRow[sessions.Count];
            for (var index = 0; index < sessions.Count; index++)
            {
                rows[index] = new VolumeMixerRow(sessions[index]);
            }

            EmptyText.Visibility = Visibility.Collapsed;
            EntryScroll.Visibility = Visibility.Visible;
            EntryList.ItemsSource = rows;
            StatusText.Text = DefaultStatus;
        }
        finally
        {
            _refreshing = false;
        }
    }

    private void OnMuteClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string id })
        {
            return;
        }

        try
        {
            _viewModel.ToggleMute(id);
        }
        catch (Exception ex) when (IsListFailure(ex))
        {
            StatusText.Text = ex.Message;
        }
    }

    private void OnSliderPressed(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        _ = e;
        _adjusting = true;
    }

    private void OnSliderReleased(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        _ = sender;
        _ = e;
        _adjusting = false;
        RefreshIfOpen();
    }

    private void OnSliderValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_refreshing || sender is not Slider { Tag: string id })
        {
            return;
        }

        var percent = (int)Math.Round(e.NewValue, MidpointRounding.AwayFromZero);
        foreach (var session in _viewModel.Sessions)
        {
            if (string.Equals(session.Id, id, StringComparison.Ordinal) && session.VolumePercent == percent)
            {
                return;
            }
        }

        try
        {
            _viewModel.SetVolumePercent(id, percent);
        }
        catch (Exception ex) when (IsListFailure(ex))
        {
            StatusText.Text = ex.Message;
        }
    }

    private static bool IsListFailure(Exception exception)
        => exception is ArgumentException
            or InvalidOperationException
            or PlatformNotSupportedException
            or COMException
            or ObjectDisposedException;

    private void TrySetWindowIcon()
    {
        try
        {
            var path = TrayAssets.IconPath;
            if (File.Exists(path))
            {
                Icon = BitmapFrame.Create(new Uri(Path.GetFullPath(path)));
            }
        }
        catch (IOException)
        {
            // The window still opens with the default icon.
        }
    }
}
