using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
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

    private void OnSparklineSizeChanged(object sender, SizeChangedEventArgs e)
    {
        _ = sender;
        _ = e;
        if (_closed)
        {
            return;
        }

        DrawSparklines();
    }

    private void Refresh()
    {
        CpuText.Text = _viewModel.CpuText;
        if (_viewModel.Latest is null)
        {
            MemoryPercentText.Text = "—";
            MemoryDetailText.Text = string.Empty;
            CpuSparkline.Children.Clear();
            MemorySparkline.Children.Clear();
            return;
        }

        MemoryPercentText.Text = FormattableString.Invariant($"{SystemMonitorText.Percent(_viewModel.Latest.Value.MemoryPercent)}%");
        MemoryDetailText.Text = _viewModel.MemoryText;
        DrawSparklines();
    }

    private void DrawSparklines()
    {
        DrawSparkline(
            CpuSparkline,
            Sparkline.MapCpu(_viewModel.History, _viewModel.HistoryWindow),
            TryFindResource("AccentBrush") as Brush,
            _viewModel.CpuThresholdPercent / 100.0);
        DrawSparkline(
            MemorySparkline,
            Sparkline.MapMemory(_viewModel.History, _viewModel.HistoryWindow),
            TryFindResource("OkBrush") as Brush,
            threshold: null);
    }

    private static void DrawSparkline(
        Canvas canvas,
        IReadOnlyList<SparklinePoint> points,
        Brush? stroke,
        double? threshold)
    {
        canvas.Children.Clear();
        var width = canvas.ActualWidth;
        var height = canvas.ActualHeight;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        var lineBrush = stroke ?? Brushes.Black;
        if (threshold is double line)
        {
            var y = height * (1 - Math.Clamp(line, 0, 1));
            canvas.Children.Add(new Line
            {
                X1 = 0,
                X2 = width,
                Y1 = y,
                Y2 = y,
                Stroke = lineBrush,
                StrokeThickness = 1,
                Opacity = 0.35,
                StrokeDashArray = new DoubleCollection { 2, 2 }
            });
        }

        if (points.Count == 0)
        {
            return;
        }

        if (points.Count == 1)
        {
            var point = points[0];
            var ellipse = new Ellipse
            {
                Width = 4,
                Height = 4,
                Fill = lineBrush
            };
            Canvas.SetLeft(ellipse, (point.X * width) - 2);
            Canvas.SetTop(ellipse, ((1 - point.Y) * height) - 2);
            canvas.Children.Add(ellipse);
            return;
        }

        var polyline = new Polyline
        {
            Stroke = lineBrush,
            StrokeThickness = 1.5,
            StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round
        };
        foreach (var point in points)
        {
            polyline.Points.Add(new Point(point.X * width, (1 - point.Y) * height));
        }

        canvas.Children.Add(polyline);
    }

    private void TrySetWindowIcon()
    {
        try
        {
            var path = TrayAssets.IconPath;
            if (System.IO.File.Exists(path))
            {
                Icon = BitmapFrame.Create(new Uri(System.IO.Path.GetFullPath(path)));
            }
        }
        catch (System.IO.IOException)
        {
            // The window still opens with the default icon.
        }
    }
}
