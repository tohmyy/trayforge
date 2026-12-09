using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Trayforge.Modules.ClipboardHistory;

namespace Trayforge.Shell;

public partial class ClipboardHistoryWindow : Window
{
    private const int PreviewLength = 160;
    private const int TipLength = 2000;

    private readonly ClipboardHistoryStore _history;
    private bool _closed;

    public ClipboardHistoryWindow(ClipboardHistoryStore history)
    {
        ArgumentNullException.ThrowIfNull(history);
        _history = history;

        InitializeComponent();
        _history.Changed += OnHistoryChanged;
        Closed += (_, _) =>
        {
            _closed = true;
            _history.Changed -= OnHistoryChanged;
        };
        TrySetWindowIcon();
        Refresh();
    }

    private void OnHistoryChanged(object? sender, EventArgs e)
    {
        if (_closed)
        {
            return;
        }

        // Defer so a click that copies an entry can finish before the row is rebuilt.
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
        var entries = _history.Entries;
        if (entries.Count == 0)
        {
            EmptyText.Visibility = Visibility.Visible;
            EntryScroll.Visibility = Visibility.Collapsed;
            EntryList.ItemsSource = null;
            StatusText.Visibility = Visibility.Collapsed;
            return;
        }

        var rows = new ClipboardHistoryRow[entries.Count];
        for (var index = 0; index < entries.Count; index++)
        {
            var entry = entries[index];
            rows[index] = new ClipboardHistoryRow(
                entry.Id,
                Preview(entry.Text),
                entry.CapturedAt.ToLocalTime().ToString("g", CultureInfo.CurrentCulture),
                Tip(entry.Text));
        }

        EmptyText.Visibility = Visibility.Collapsed;
        EntryScroll.Visibility = Visibility.Visible;
        StatusText.Visibility = Visibility.Visible;
        if (string.IsNullOrEmpty(StatusText.Text))
        {
            StatusText.Text = "Click an entry to copy it.";
        }

        EntryList.ItemsSource = rows;
        EntryScroll.ScrollToHome();
    }

    private void OnEntryClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: Guid id })
        {
            return;
        }

        try
        {
            if (!_history.Copy(id))
            {
                StatusText.Text = "That entry is no longer in the list.";
                return;
            }

            StatusText.Text = "Copied.";
        }
        catch (Exception ex) when (ex is InvalidOperationException
            or IOException
            or UnauthorizedAccessException
            or PlatformNotSupportedException
            or ArgumentException)
        {
            StatusText.Text = ex.Message;
        }
    }

    private static string Preview(string text)
    {
        var builder = new StringBuilder();
        var pendingSpace = false;
        var truncated = false;
        foreach (var character in text)
        {
            if (char.IsWhiteSpace(character))
            {
                pendingSpace = builder.Length > 0;
                continue;
            }

            if (builder.Length >= PreviewLength)
            {
                truncated = true;
                break;
            }

            if (pendingSpace)
            {
                builder.Append(' ');
                pendingSpace = false;
                if (builder.Length >= PreviewLength)
                {
                    truncated = true;
                    break;
                }
            }

            builder.Append(character);
        }

        if (builder.Length == 0)
        {
            return "(whitespace)";
        }

        if (!truncated)
        {
            return builder.ToString();
        }

        return builder.ToString().TrimEnd() + "…";
    }

    private static string Tip(string text)
    {
        if (text.Length <= TipLength)
        {
            return text;
        }

        return text[..TipLength] + "…";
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
