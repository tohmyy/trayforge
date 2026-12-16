using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Trayforge.Modules.TextSnippets;

namespace Trayforge.Shell;

/// <summary>
/// Settings-window editor for <see cref="TextSnippetStore"/>.
/// The store owns the list and the file. This control only shows them and sends edits.
/// </summary>
public partial class SnippetEditor : UserControl
{
    private readonly TextSnippetStore _store;
    private bool _suppress;
    private bool _listening;

    public SnippetEditor(TextSnippetStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        InitializeComponent();
        _store = store;

        AddButton.Click += (_, _) => OnAdd();
        SaveButton.Click += (_, _) => OnSave();
        DeleteButton.Click += (_, _) => OnDelete();
        CopyButton.Click += (_, _) => OnCopy();
        SnippetList.SelectionChanged += (_, _) => OnSelectionChanged();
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
        ShowSnippets(null);
        if (_store.LoadProblem is string problem)
        {
            SetStatus(problem, error: true);
        }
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

        var selected = (SnippetList.SelectedItem as SnippetListItem)?.Id;
        ShowSnippets(selected);
        if (_store.LoadProblem is string problem)
        {
            SetStatus(problem, error: true);
        }
    }

    private void OnSelectionChanged()
    {
        if (_suppress)
        {
            return;
        }

        var item = SnippetList.SelectedItem as SnippetListItem;
        Fill(item?.Snippet);
        UpdateButtons(item is not null);
    }

    private void OnAdd()
    {
        try
        {
            var created = _store.Create(NameBox.Text, BodyBox.Text);
            ShowSnippets(created.Id);
            SetStatus("Added.", error: false);
        }
        catch (ArgumentException ex)
        {
            SetStatus(ForPeople(ex), error: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SetStatus(ForPeople(ex), error: true);
        }
    }

    private void OnSave()
    {
        if (SnippetList.SelectedItem is not SnippetListItem item)
        {
            SetStatus("Select a snippet to save changes.", error: true);
            return;
        }

        try
        {
            if (!_store.Update(item.Id, NameBox.Text, BodyBox.Text))
            {
                ShowSnippets(null);
                SetStatus("That snippet is no longer in the list.", error: true);
                return;
            }
        }
        catch (ArgumentException ex)
        {
            SetStatus(ForPeople(ex), error: true);
            return;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SetStatus(ForPeople(ex), error: true);
            return;
        }

        ShowSnippets(item.Id);
        SetStatus("Saved.", error: false);
    }

    private void OnDelete()
    {
        if (SnippetList.SelectedItem is not SnippetListItem item)
        {
            return;
        }

        var answer = Ask("Delete \"" + item.Name + "\"? This cannot be undone.");
        if (answer != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            if (!_store.Delete(item.Id))
            {
                ShowSnippets(null);
                SetStatus("That snippet is no longer in the list.", error: true);
                return;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SetStatus(ForPeople(ex), error: true);
            return;
        }

        ShowSnippets(null);
        SetStatus("Deleted.", error: false);
    }

    private void OnCopy()
    {
        if (SnippetList.SelectedItem is not SnippetListItem item)
        {
            return;
        }

        try
        {
            if (!_store.Copy(item.Id))
            {
                ShowSnippets(null);
                SetStatus("That snippet is no longer in the list.", error: true);
                return;
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException
            or PlatformNotSupportedException
            or ExternalException)
        {
            SetStatus("Couldn't copy that snippet. " + ForPeople(ex), error: true);
            return;
        }

        SetStatus("Copied to the clipboard.", error: false);
    }

    private void ShowSnippets(Guid? selectId)
    {
        var snippets = _store.Snippets;
        var rows = new SnippetListItem[snippets.Count];
        SnippetListItem? match = null;
        for (var index = 0; index < snippets.Count; index++)
        {
            var row = new SnippetListItem(snippets[index]);
            rows[index] = row;
            if (selectId is Guid id && row.Id == id)
            {
                match = row;
            }
        }

        _suppress = true;
        SnippetList.ItemsSource = rows;
        SnippetList.SelectedItem = match;
        _suppress = false;

        if (match is not null)
        {
            SnippetList.ScrollIntoView(match);
        }

        Fill(match?.Snippet);
        UpdateButtons(match is not null);
        EmptyText.Visibility = snippets.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Fill(TextSnippet? snippet)
    {
        NameBox.Text = snippet?.Name ?? string.Empty;
        BodyBox.Text = snippet?.Text ?? string.Empty;
    }

    private void UpdateButtons(bool hasSelection)
    {
        SaveButton.IsEnabled = hasSelection;
        DeleteButton.IsEnabled = hasSelection;
        CopyButton.IsEnabled = hasSelection;
    }

    private void SetStatus(string message, bool error)
    {
        EditorStatus.Text = message;
        var key = error ? "DangerBrush" : "MutedBrush";
        if (TryFindResource(key) is Brush brush)
        {
            EditorStatus.Foreground = brush;
        }
    }

    private MessageBoxResult Ask(string question)
    {
        var owner = Window.GetWindow(this);
        return owner is null
            ? MessageBox.Show(question, "Trayforge", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No)
            : MessageBox.Show(owner, question, "Trayforge", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
    }

    private static string ForPeople(Exception exception)
    {
        var message = exception.Message;
        const string marker = " (Parameter '";
        var index = message.IndexOf(marker, StringComparison.Ordinal);
        if (index >= 0)
        {
            message = message[..index];
        }

        return message;
    }

    private static string OneLine(string text)
    {
        var flat = text.ReplaceLineEndings(" ").Replace('\t', ' ').Trim();
        return flat.Length == 0 ? "(blank)" : flat;
    }

    private sealed class SnippetListItem
    {
        public SnippetListItem(TextSnippet snippet)
        {
            Snippet = snippet;
            Preview = OneLine(snippet.Text);
        }

        public TextSnippet Snippet { get; }

        public Guid Id => Snippet.Id;

        public string Name => Snippet.Name;

        public string Preview { get; }
    }
}
