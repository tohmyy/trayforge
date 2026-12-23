using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Trayforge.Modules.FileShelf;

namespace Trayforge.Shell;

public partial class FileShelfWindow : Window
{
    private const string EntryIdFormat = "Trayforge.FileShelf.EntryId";
    private const string DefaultStatus = "Drop files here. Drag an entry out, or drag it onto another row to reorder.";
    private const string MissingStatus = "Missing";

    private readonly FileShelfStore _shelf;
    private Point _dragStart;
    private Guid? _pressedId;
    private bool _closed;

    public FileShelfWindow(FileShelfStore shelf)
    {
        ArgumentNullException.ThrowIfNull(shelf);
        _shelf = shelf;

        InitializeComponent();
        _shelf.Changed += OnShelfChanged;
        Closed += (_, _) =>
        {
            _closed = true;
            _shelf.Changed -= OnShelfChanged;
        };
        TrySetWindowIcon();
        Refresh();
    }

    private void OnShelfChanged(object? sender, EventArgs e)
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
        var entries = _shelf.Entries;
        if (entries.Count == 0)
        {
            EmptyText.Visibility = Visibility.Visible;
            EntryScroll.Visibility = Visibility.Collapsed;
            EntryList.ItemsSource = null;
            StatusText.Text = DefaultStatus;
            return;
        }

        var rows = new FileShelfRow[entries.Count];
        for (var index = 0; index < entries.Count; index++)
        {
            var entry = entries[index];
            var missing = !PathExists(entry.Path);
            rows[index] = new FileShelfRow(
                entry.Id,
                DisplayName(entry.Path),
                entry.Path,
                missing ? MissingStatus : string.Empty,
                missing);
        }

        EmptyText.Visibility = Visibility.Collapsed;
        EntryScroll.Visibility = Visibility.Visible;
        EntryList.ItemsSource = rows;
        StatusText.Text = DefaultStatus;
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.Effects = DropEffects(e);
        e.Handled = true;
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        e.Handled = true;
        try
        {
            if (TryReadEntryId(e.Data, out var id))
            {
                ReorderDropped(id, DropIndex(sender, e));
                return;
            }

            if (!e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                return;
            }

            if (e.Data.GetData(DataFormats.FileDrop) is not string[] paths || paths.Length == 0)
            {
                return;
            }

            var before = _shelf.Entries.Count;
            foreach (var path in paths)
            {
                if (string.IsNullOrWhiteSpace(path))
                {
                    continue;
                }

                _shelf.Add(path);
            }

            var added = _shelf.Entries.Count - before;
            StatusText.Text = added == 1 ? "Added 1 path." : "Added " + added + " paths.";
        }
        catch (Exception ex) when (ex is ArgumentException
            or IOException
            or UnauthorizedAccessException
            or InvalidOperationException)
        {
            StatusText.Text = ex.Message;
        }
    }

    private void OnEntryMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: Guid id })
        {
            return;
        }

        _pressedId = id;
        _dragStart = e.GetPosition(this);
    }

    private void OnEntryMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _pressedId is not Guid id)
        {
            return;
        }

        var position = e.GetPosition(this);
        if (Math.Abs(position.X - _dragStart.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(position.Y - _dragStart.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        var entry = _shelf.Find(id);
        _pressedId = null;
        if (entry is null || sender is not DependencyObject source)
        {
            return;
        }

        var data = new DataObject();
        data.SetData(EntryIdFormat, id.ToString("D"));
        if (PathExists(entry.Path))
        {
            data.SetData(DataFormats.FileDrop, new[] { entry.Path });
        }

        try
        {
            DragDrop.DoDragDrop(source, data, DragDropEffects.Copy | DragDropEffects.Move);
        }
        catch (InvalidOperationException ex)
        {
            StatusText.Text = ex.Message;
        }
    }

    private void ReorderDropped(Guid id, int index)
    {
        var entries = _shelf.Entries;
        if (entries.Count == 0)
        {
            return;
        }

        var target = index;
        if (target < 0)
        {
            target = entries.Count - 1;
        }

        if (target >= entries.Count)
        {
            target = entries.Count - 1;
        }

        if (!_shelf.Move(id, target))
        {
            StatusText.Text = "That entry is no longer on the shelf.";
            return;
        }

        StatusText.Text = "Reordered.";
    }

    private int DropIndex(object sender, DragEventArgs e)
    {
        if (sender is FrameworkElement { Tag: Guid id })
        {
            var entries = _shelf.Entries;
            for (var index = 0; index < entries.Count; index++)
            {
                if (entries[index].Id == id)
                {
                    return index;
                }
            }
        }

        if (sender is UIElement element)
        {
            var position = e.GetPosition(element);
            if (position.Y >= element.RenderSize.Height / 2 && _shelf.Entries.Count > 0)
            {
                return _shelf.Entries.Count - 1;
            }
        }

        return 0;
    }

    private static DragDropEffects DropEffects(DragEventArgs e)
    {
        if (TryReadEntryId(e.Data, out _))
        {
            return DragDropEffects.Move;
        }

        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            return DragDropEffects.Copy;
        }

        return DragDropEffects.None;
    }

    private static bool TryReadEntryId(IDataObject data, out Guid id)
    {
        id = Guid.Empty;
        if (!data.GetDataPresent(EntryIdFormat))
        {
            return false;
        }

        return data.GetData(EntryIdFormat) is string text && Guid.TryParse(text, out id) && id != Guid.Empty;
    }

    private static bool PathExists(string path)
    {
        try
        {
            return File.Exists(path) || Directory.Exists(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return false;
        }
    }

    private static string DisplayName(string path)
    {
        try
        {
            var name = Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            return string.IsNullOrEmpty(name) ? path : name;
        }
        catch (ArgumentException)
        {
            return path;
        }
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
