using System.Windows;
using System.Windows.Controls;
using Trayforge.Modules.UrlCleaner;

namespace Trayforge.Shell;

/// <summary>
/// Shows the last link <see cref="UrlCleanerPreviewStore"/> remembered.
/// The store owns the file. This control only displays it.
/// </summary>
public partial class UrlCleanerPreviewView : UserControl
{
    private readonly UrlCleanerPreviewStore _store;
    private bool _listening;

    public UrlCleanerPreviewView(UrlCleanerPreviewStore store)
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

    private void Show()
    {
        var problem = _store.LoadProblem;
        var last = _store.Last;
        var hasProblem = !string.IsNullOrEmpty(problem);
        var hasLast = last is not null;

        ProblemText.Text = problem ?? string.Empty;
        ProblemText.Visibility = hasProblem ? Visibility.Visible : Visibility.Collapsed;
        EmptyText.Visibility = hasLast || hasProblem ? Visibility.Collapsed : Visibility.Visible;

        CopiedLabel.Visibility = hasLast ? Visibility.Visible : Visibility.Collapsed;
        BeforeText.Visibility = hasLast ? Visibility.Visible : Visibility.Collapsed;
        BeforeText.Text = last?.Before ?? string.Empty;
        CleanedLabel.Visibility = hasLast ? Visibility.Visible : Visibility.Collapsed;
        AfterText.Visibility = hasLast ? Visibility.Visible : Visibility.Collapsed;
        AfterText.Text = last?.After ?? string.Empty;
    }
}
