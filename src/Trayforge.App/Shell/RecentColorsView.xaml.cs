using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Trayforge.Modules.ColorPicker;

namespace Trayforge.Shell;

/// <summary>
/// Shows the colors <see cref="ColorPickerStore"/> remembered.
/// The store owns the file. This control only displays the list and copies a color again.
/// </summary>
public partial class RecentColorsView : UserControl
{
    private readonly ColorPickerStore _store;
    private bool _listening;

    public RecentColorsView(ColorPickerStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        InitializeComponent();
        _store = store;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_listening)
        {
            return;
        }

        _listening = true;
        _store.Changed += OnStoreChanged;
        Show();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (!_listening)
        {
            return;
        }

        _store.Changed -= OnStoreChanged;
        _listening = false;
    }

    private void OnStoreChanged(object? sender, EventArgs e)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.Invoke(() => OnStoreChanged(sender, e));
            return;
        }

        Show();
    }

    private void OnCopyClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string hex })
        {
            return;
        }

        try
        {
            if (!_store.Copy(hex))
            {
                Show();
                SetStatus("That color is no longer in the list.", error: true);
                return;
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException
            or PlatformNotSupportedException
            or IOException
            or UnauthorizedAccessException)
        {
            SetStatus("Couldn't copy that color. " + ex.Message, error: true);
            return;
        }

        SetStatus("Copied " + hex + " to the clipboard.", error: false);
    }

    private void Show()
    {
        var problem = _store.LoadProblem;
        var colors = _store.Colors;
        var hasProblem = !string.IsNullOrEmpty(problem);
        var hasColors = colors.Count > 0;

        ProblemText.Text = problem ?? string.Empty;
        ProblemText.Visibility = hasProblem ? Visibility.Visible : Visibility.Collapsed;
        EmptyText.Visibility = hasColors || hasProblem ? Visibility.Collapsed : Visibility.Visible;

        var rows = new ColorRow[colors.Count];
        for (var index = 0; index < colors.Count; index++)
        {
            rows[index] = new ColorRow(colors[index]);
        }

        ColorList.ItemsSource = rows;
        ColorList.Visibility = hasColors ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SetStatus(string message, bool error)
    {
        StatusText.Text = message;
        var key = error ? "DangerBrush" : "MutedBrush";
        if (TryFindResource(key) is Brush brush)
        {
            StatusText.Foreground = brush;
        }
    }

    private sealed class ColorRow
    {
        public ColorRow(string hex)
        {
            Hex = hex;
            Swatch = SwatchBrush(hex);
        }

        public string Hex { get; }

        public SolidColorBrush Swatch { get; }

        private static SolidColorBrush SwatchBrush(string hex)
        {
            if (!ColorHex.TryParse(hex, out var color))
            {
                return Brushes.Transparent;
            }

            var brush = new SolidColorBrush(Color.FromRgb(color.R, color.G, color.B));
            brush.Freeze();
            return brush;
        }
    }
}
