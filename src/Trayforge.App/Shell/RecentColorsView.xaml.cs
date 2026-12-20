using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Trayforge.Modules.ColorPicker;

namespace Trayforge.Shell;

/// <summary>
/// Shows the colors <see cref="ColorPickerStore"/> remembered.
/// The store owns the file. This control only displays the list, chooses the copy format,
/// and copies a color again.
/// </summary>
public partial class RecentColorsView : UserControl
{
    private readonly ColorPickerStore _store;
    private bool _listening;
    private bool _suppressFormat;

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

    private void OnFormatChecked(object sender, RoutedEventArgs e)
    {
        if (_suppressFormat || sender is not RadioButton { Tag: string name })
        {
            return;
        }

        if (!ColorFormats.TryParse(name, out var format))
        {
            return;
        }

        try
        {
            _store.SetFormat(format);
        }
        catch (Exception ex) when (ex is IOException
            or UnauthorizedAccessException
            or ArgumentOutOfRangeException)
        {
            Show();
            SetStatus("Couldn't remember that format. " + ex.Message, error: true);
            return;
        }

        SetStatus("Copying colors as " + ColorFormats.Label(format) + ".", error: false);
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

        var copied = ColorHex.TryParse(hex, out var color)
            ? ColorFormats.Format(color, _store.Format)
            : hex;
        SetStatus("Copied " + copied + " to the clipboard.", error: false);
    }

    private void Show()
    {
        var problem = _store.LoadProblem;
        var colors = _store.Colors;
        var format = _store.Format;
        var hasProblem = !string.IsNullOrEmpty(problem);
        var hasColors = colors.Count > 0;

        _suppressFormat = true;
        try
        {
            HexFormat.IsChecked = format == ColorFormat.Hex;
            RgbFormat.IsChecked = format == ColorFormat.Rgb;
            HslFormat.IsChecked = format == ColorFormat.Hsl;
        }
        finally
        {
            _suppressFormat = false;
        }

        ProblemText.Text = problem ?? string.Empty;
        ProblemText.Visibility = hasProblem ? Visibility.Visible : Visibility.Collapsed;
        EmptyText.Visibility = hasColors || hasProblem ? Visibility.Collapsed : Visibility.Visible;

        var rows = new ColorRow[colors.Count];
        for (var index = 0; index < colors.Count; index++)
        {
            rows[index] = new ColorRow(colors[index], format);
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
        public ColorRow(string hex, ColorFormat format)
        {
            Hex = hex;
            Display = ColorHex.TryParse(hex, out var color)
                ? ColorFormats.Format(color, format)
                : hex;
            Swatch = SwatchBrush(hex);
        }

        public string Hex { get; }

        public string Display { get; }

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
