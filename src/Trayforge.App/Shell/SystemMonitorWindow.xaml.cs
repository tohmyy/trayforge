using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using Trayforge.Modules.SystemMonitor;

namespace Trayforge.Shell;

public partial class SystemMonitorWindow : Window
{
    private readonly SystemMonitorViewModel _viewModel;
    private bool _closed;

    public SystemMonitorWindow(SystemMonitorViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        _viewModel = viewModel;

        InitializeComponent();
        _viewModel.Changed += OnViewModelChanged;
        Closed += (_, _) =>
        {
            _closed = true;
            _viewModel.Changed -= OnViewModelChanged;
        };
        TrySetWindowIcon();
        Refresh();
    }

    private void OnViewModelChanged(object? sender, EventArgs e)
    {
        if (_closed)
        {
            return;
        }

        Dispatcher.BeginInvoke(new Action(RefreshIfOpen));
    }

    private void RefreshIfOpen()
    {
        if (_closed)
        {
            return;
        }

        Refresh();
    }

    private void Refresh()
    {
        CpuText.Text = _viewModel.CpuText;
        if (_viewModel.Latest is null)
        {
            MemoryPercentText.Text = "—";
            MemoryDetailText.Text = string.Empty;
            return;
        }

        MemoryPercentText.Text = FormattableString.Invariant($"{SystemMonitorText.Percent(_viewModel.Latest.Value.MemoryPercent)}%");
        MemoryDetailText.Text = _viewModel.MemoryText;
    }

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
