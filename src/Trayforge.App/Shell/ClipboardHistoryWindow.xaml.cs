using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Trayforge.Modules.ClipboardHistory;

namespace Trayforge.Shell;

public partial class ClipboardHistoryWindow : Window
{
    private const int PreviewLength = 160;
    private const int TipLength = 2000;
    private const string EmptyHistoryMessage = "Nothing copied yet. Text you copy while this module is on will appear here.";
    private const string NoMatchesMessage = "No matches.";
    private const string DefaultStatus = "Click an entry to copy it, or press Enter.";

    private readonly ClipboardHistoryStore _history;
    private readonly ClipboardHistorySearch _search = new();
    private ClipboardHistoryRow[] _rows = Array.Empty<ClipboardHistoryRow>();
    private bool _closed;

    public ClipboardHistoryWindow(ClipboardHistoryStore history)
    {
        ArgumentNullException.ThrowIfNull(history);
        _history = history;

        InitializeComponent();
        _history.Changed += OnHistoryChanged;
        SearchBox.TextChanged += OnSearchChanged;
        Closed += (_, _) =>
        {
            _closed = true;
            _history.Changed -= OnHistoryChanged;
            SearchBox.TextChanged -= OnSearchChanged;
        };
        TrySetWindowIcon();
        Refresh();
    }

    internal void FocusSearch()
    {
        SearchBox.Focus();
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
        ShowEntries(_search.ReplaceEntries(entries, SearchBox.Text), entries.Count == 0);
    }

    private void OnSearchChanged(object sender, TextChangedEventArgs e)
    {
        if (_closed)
        {
            return;
        }

        var entries = _history.Entries;
        ShowEntries(_search.Filter(entries, SearchBox.Text), entries.Count == 0);
    }

    private void ShowEntries(IReadOnlyList<ClipboardHistoryEntry> visible, bool storeEmpty)
    {
        if (visible.Count == 0)
        {
            _rows = Array.Empty<ClipboardHistoryRow>();
            EmptyText.Text = storeEmpty && string.IsNullOrWhiteSpace(SearchBox.Text)
                ? EmptyHistoryMessage
                : NoMatchesMessage;
            EmptyText.Visibility = Visibility.Visible;
            EntryScroll.Visibility = Visibility.Collapsed;
            EntryList.ItemsSource = null;
            StatusText.Visibility = Visibility.Collapsed;
            return;
        }

        if (SameRows(visible))
        {
            ApplyHighlight();
            EmptyText.Visibility = Visibility.Collapsed;
            EntryScroll.Visibility = Visibility.Visible;
            ShowDefaultStatus();
            return;
        }

        var highlight = _search.HighlightIndex;
        var rows = new ClipboardHistoryRow[visible.Count];
        for (var index = 0; index < visible.Count; index++)
        {
            var entry = visible[index];
            rows[index] = new ClipboardHistoryRow(
                entry.Id,
                Preview(entry.Text),
                entry.CapturedAt.ToLocalTime().ToString("g", CultureInfo.CurrentCulture),
                Tip(entry.Text),
                index == highlight);
        }

        _rows = rows;
        EmptyText.Visibility = Visibility.Collapsed;
        EntryScroll.Visibility = Visibility.Visible;
        ShowDefaultStatus();
        EntryList.ItemsSource = rows;
        RevealHighlight();
    }

    private void ShowDefaultStatus()
    {
        StatusText.Visibility = Visibility.Visible;
        if (string.IsNullOrEmpty(StatusText.Text))
        {
            StatusText.Text = DefaultStatus;
        }
    }

    private bool SameRows(IReadOnlyList<ClipboardHistoryEntry> visible)
    {
        if (_rows.Length != visible.Count)
        {
            return false;
        }

        for (var index = 0; index < _rows.Length; index++)
        {
            if (_rows[index].Id != visible[index].Id)
            {
                return false;
            }
        }

        return true;
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.KeyboardDevice.Modifiers != ModifierKeys.None)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Up:
                if (_search.MoveUp())
                {
                    ApplyHighlight();
                }

                SearchBox.Focus();
                e.Handled = true;
                break;
            case Key.Down:
                if (_search.MoveDown())
                {
                    ApplyHighlight();
                }

                SearchBox.Focus();
                e.Handled = true;
                break;
            case Key.Enter:
                CopyHighlighted();
                e.Handled = true;
                break;
        }
    }

    private void ApplyHighlight()
    {
        var selected = _search.HighlightIndex;
        for (var index = 0; index < _rows.Length; index++)
        {
            _rows[index].Highlighted = index == selected;
        }

        RevealHighlight();
    }

    private void RevealHighlight()
    {
        if (!IsLoaded)
        {
            return;
        }

        var index = _search.HighlightIndex;
        if (index < 0)
        {
            return;
        }

        EntryList.UpdateLayout();
        if (EntryList.ItemContainerGenerator.ContainerFromIndex(index) is FrameworkElement element)
        {
            element.BringIntoView();
        }
    }

    private void OnEntryClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: Guid id })
        {
            return;
        }

        if (_search.TryHighlight(id))
        {
            ApplyHighlight();
        }

        CopyEntry(id);
    }

    private void CopyHighlighted()
    {
        var entry = _search.Highlighted;
        if (entry is null)
        {
            return;
        }

        CopyEntry(entry.Id);
    }

    private void CopyEntry(Guid id)
    {
        try
        {
            if (!_history.Copy(id))
            {
                StatusText.Text = "That entry is no longer in the list.";
                StatusText.Visibility = Visibility.Visible;
                return;
            }

            StatusText.Text = "Copied.";
            StatusText.Visibility = Visibility.Visible;
        }
        catch (Exception ex) when (ex is InvalidOperationException
            or IOException
            or UnauthorizedAccessException
            or PlatformNotSupportedException
            or ArgumentException)
        {
            StatusText.Text = ex.Message;
            StatusText.Visibility = Visibility.Visible;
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
