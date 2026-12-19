using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Security;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Trayforge.Core.Modules;
using Trayforge.Core.Settings;
using Trayforge.Core.Shell;
using Trayforge.Modules.ColorPicker;
using Trayforge.Modules.TextSnippets;
using Trayforge.Modules.UrlCleaner;

namespace Trayforge.Shell;

public partial class SettingsWindow : Window
{
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    private readonly ModuleController _modules;
    private readonly ISettingsService _settings;
    private readonly SettingsWindowState _state;
    private readonly WindowsStartup _startup;
    private readonly ActivityLog _activity;
    private readonly TextSnippetStore _snippets;
    private readonly UrlCleanerPreviewStore _urlPreview;
    private readonly ColorPickerStore _recentColors;
    private readonly Action _quit;
    private readonly List<ModuleRow> _rows = new();
    private string? _fieldsFor;
    private bool _suppress;

    public SettingsWindow(
        ModuleController modules,
        ISettingsService settings,
        Action quit,
        IFileExplorer explorer,
        WindowsStartup startup,
        ActivityLog activity,
        TextSnippetStore snippets,
        UrlCleanerPreviewStore urlPreview,
        ColorPickerStore recentColors)
    {
        ArgumentNullException.ThrowIfNull(modules);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(quit);
        ArgumentNullException.ThrowIfNull(explorer);
        ArgumentNullException.ThrowIfNull(startup);
        ArgumentNullException.ThrowIfNull(activity);
        ArgumentNullException.ThrowIfNull(snippets);
        ArgumentNullException.ThrowIfNull(urlPreview);
        ArgumentNullException.ThrowIfNull(recentColors);

        InitializeComponent();
        _modules = modules;
        _settings = settings;
        _state = new SettingsWindowState(settings, explorer);
        _startup = startup;
        _activity = activity;
        _snippets = snippets;
        _urlPreview = urlPreview;
        _recentColors = recentColors;
        _quit = quit;

        var version = typeof(App).Assembly.GetName().Version;
        VersionText.Text = version?.ToString(3) ?? "0.1.0";
        PathBox.Text = settings.Location;
        TrySetWindowIcon();

        ModuleList.SelectionChanged += (_, _) =>
        {
            if (ModuleList.SelectedItem is not ModuleRow row)
            {
                return;
            }

            ShowModule(row, rebuildFields: false);
            if (!_suppress)
            {
                RememberSelection(row.Id);
            }
        };
        EnableToggle.Checked += OnEnableChanged;
        EnableToggle.Unchecked += OnEnableChanged;
        StartWithWindowsToggle.Checked += OnStartWithWindowsChanged;
        StartWithWindowsToggle.Unchecked += OnStartWithWindowsChanged;
        SyncStartWithWindows();
        OpenFolderButton.Click += (_, _) => OpenSettingsFolder();
        ImportButton.Click += (_, _) => ImportSettings();
        ExportButton.Click += (_, _) => ExportSettings();
        RetryButton.Click += (_, _) => RetrySelectedModule();
        QuitButton.Click += (_, _) => _quit();
        _modules.Changed += OnModulesChanged;
        _activity.Changed += OnActivityChanged;
        Closed += (_, _) =>
        {
            _modules.Changed -= OnModulesChanged;
            _activity.Changed -= OnActivityChanged;
        };

        Refresh();
        RefreshActivity();
    }

    private void OnModulesChanged(object? sender, EventArgs e)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.Invoke(Refresh);
            return;
        }

        Refresh();
    }

    private void OnActivityChanged(object? sender, EventArgs e)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.Invoke(RefreshActivity);
            return;
        }

        RefreshActivity();
    }

    private void RefreshActivity()
    {
        var entries = _activity.GetEntries();
        if (entries.Count == 0)
        {
            ActivityEmpty.Visibility = Visibility.Visible;
            ActivityScroll.Visibility = Visibility.Collapsed;
            ActivityList.ItemsSource = null;
            return;
        }

        var rows = new ActivityRow[entries.Count];
        for (var index = 0; index < entries.Count; index++)
        {
            rows[index] = new ActivityRow(entries[index], ModuleLabel(entries[index].ModuleId));
        }

        ActivityEmpty.Visibility = Visibility.Collapsed;
        ActivityScroll.Visibility = Visibility.Visible;
        ActivityList.ItemsSource = rows;
        ActivityScroll.ScrollToHome();
    }

    private string ModuleLabel(string moduleId)
    {
        foreach (var row in _rows)
        {
            if (string.Equals(row.Id, moduleId, StringComparison.OrdinalIgnoreCase))
            {
                return row.Name;
            }
        }

        return moduleId;
    }

    private void OnStartWithWindowsChanged(object sender, RoutedEventArgs e)
    {
        if (_suppress)
        {
            return;
        }

        try
        {
            _startup.SetEnabled(StartWithWindowsToggle.IsChecked == true);
        }
        catch (Exception ex) when (ex is SettingsException || IsStartupFailure(ex))
        {
            MessageBox.Show(
                this,
                "Couldn't update Start with Windows." + Environment.NewLine + Environment.NewLine + ex.Message,
                "Trayforge",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            SyncStartWithWindows();
        }
    }

    private void SyncStartWithWindows()
    {
        var suppressed = _suppress;
        _suppress = true;
        StartWithWindowsToggle.IsChecked = _startup.IsEnabled;
        _suppress = suppressed;
    }

    private void ApplyStartupRegistration()
    {
        try
        {
            _startup.ApplySavedSetting();
        }
        catch (Exception ex) when (IsStartupFailure(ex))
        {
            MessageBox.Show(
                this,
                "Settings were imported, but Start with Windows could not be updated."
                + Environment.NewLine + Environment.NewLine
                + ex.Message,
                "Trayforge",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private static bool IsStartupFailure(Exception exception)
        => exception is ArgumentException
            or InvalidOperationException
            or IOException
            or PlatformNotSupportedException
            or UnauthorizedAccessException
            or SecurityException;

    private void OnEnableChanged(object sender, RoutedEventArgs e)
    {
        if (_suppress || ModuleList.SelectedItem is not ModuleRow row)
        {
            return;
        }

        var enabled = EnableToggle.IsChecked == true;
        if (enabled == row.IsEnabledInSettings)
        {
            return;
        }

        try
        {
            _modules.SetEnabled(row.Id, enabled);
        }
        catch (SettingsException ex)
        {
            MessageBox.Show(this, ex.Message, "Trayforge", MessageBoxButton.OK, MessageBoxImage.Warning);
            ShowModule(row, rebuildFields: false);
        }
    }

    private void RetrySelectedModule()
    {
        if (_suppress || ModuleList.SelectedItem is not ModuleRow row)
        {
            return;
        }

        if (row.Fault is null || !row.IsEnabledInSettings || row.IsLoaded)
        {
            return;
        }

        _modules.Retry(row.Id);
    }

    private void Refresh()
    {
        var snapshots = _modules.GetSnapshots();
        if (_rows.Count != snapshots.Count || IdsDiffer(snapshots))
        {
            RebuildRows(snapshots);
        }
        else
        {
            for (var index = 0; index < snapshots.Count; index++)
            {
                _rows[index].Apply(snapshots[index]);
            }

            if (ModuleList.SelectedItem is ModuleRow selected)
            {
                ShowModule(selected, rebuildFields: false);
            }
        }

        var unknown = _modules.UnknownEnabledModules;
        if (unknown.Count == 0)
        {
            UnknownNotice.Visibility = Visibility.Collapsed;
            UnknownNotice.Text = string.Empty;
            return;
        }

        UnknownNotice.Visibility = Visibility.Visible;
        UnknownNotice.Text = "Enabled in settings, but not installed: " + string.Join(", ", unknown);
    }

    private bool IdsDiffer(IReadOnlyList<ModuleSnapshot> snapshots)
    {
        for (var index = 0; index < snapshots.Count; index++)
        {
            if (!string.Equals(_rows[index].Id, snapshots[index].Id, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private void RebuildRows(IReadOnlyList<ModuleSnapshot> snapshots)
    {
        var currentId = (ModuleList.SelectedItem as ModuleRow)?.Id;
        ModuleList.Items.Clear();
        _rows.Clear();
        _fieldsFor = null;

        var ids = new string[snapshots.Count];
        for (var index = 0; index < snapshots.Count; index++)
        {
            var row = new ModuleRow(snapshots[index]);
            _rows.Add(row);
            ModuleList.Items.Add(row);
            ids[index] = row.Id;
        }

        var chosen = _state.RestoreSelection(ids, currentId);
        ModuleRow? match = null;
        foreach (var row in _rows)
        {
            if (string.Equals(row.Id, chosen, StringComparison.Ordinal))
            {
                match = row;
                break;
            }
        }

        _suppress = true;
        ModuleList.SelectedItem = match;
        _suppress = false;
    }

    private void RememberSelection(string moduleId)
    {
        try
        {
            _state.RememberSelection(moduleId);
        }
        catch (SettingsException ex)
        {
            MessageBox.Show(this, ex.Message, "Trayforge", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OpenSettingsFolder()
    {
        try
        {
            _state.OpenSettingsFolder();
        }
        catch (Exception ex) when (ex is ArgumentException
            or InvalidOperationException
            or IOException
            or PlatformNotSupportedException
            or UnauthorizedAccessException
            or Win32Exception)
        {
            MessageBox.Show(
                this,
                "Couldn't open the settings folder." + Environment.NewLine + Environment.NewLine + ex.Message,
                "Trayforge",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void ShowModule(ModuleRow row, bool rebuildFields)
    {
        DetailName.Text = row.Name;
        DetailDescription.Text = row.Description;
        RetryButton.Visibility = row.Fault is not null && row.IsEnabledInSettings && !row.IsLoaded
            ? Visibility.Visible
            : Visibility.Collapsed;

        if (row.Fault is not null)
        {
            DetailStatus.Text = row.Fault;
            DetailStatus.Foreground = (Brush)FindResource("DangerBrush");
        }
        else if (row.IsActive)
        {
            DetailStatus.Text = "Running. This module is loaded.";
            DetailStatus.Foreground = (Brush)FindResource("OkBrush");
        }
        else
        {
            DetailStatus.Text = "Off. This module is not loaded.";
            DetailStatus.Foreground = (Brush)FindResource("MutedBrush");
        }

        var suppressed = _suppress;
        _suppress = true;
        EnableToggle.IsChecked = row.IsEnabledInSettings;
        _suppress = suppressed;

        if (rebuildFields || !string.Equals(_fieldsFor, row.Id, StringComparison.Ordinal))
        {
            RebuildFields(row);
            _fieldsFor = row.Id;
        }
    }

    private void RebuildFields(ModuleRow row)
    {
        FieldsPanel.Children.Clear();
        var snippets = string.Equals(row.Id, TextSnippetsModule.ModuleId, StringComparison.Ordinal);
        var colors = string.Equals(row.Id, ColorPickerModule.ModuleId, StringComparison.Ordinal);
        var hasOptions = row.Section.Fields.Count > 0 || row.Section.Actions.Count > 0;
        if (!hasOptions && !snippets && !colors)
        {
            FieldsPanel.Children.Add(new TextBlock
            {
                Text = "This module has no options.",
                Foreground = (Brush)FindResource("MutedBrush"),
                TextWrapping = TextWrapping.Wrap
            });
            return;
        }

        if (!hasOptions)
        {
            if (snippets)
            {
                FieldsPanel.Children.Add(new SnippetEditor(_snippets));
            }

            if (colors)
            {
                FieldsPanel.Children.Add(new RecentColorsView(_recentColors));
            }

            return;
        }

        FieldsPanel.Children.Add(new TextBlock
        {
            Text = row.Section.Title,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 4)
        });

        foreach (var field in row.Section.Fields)
        {
            switch (field.Kind)
            {
                case SettingKind.Boolean:
                    AddBooleanField(row.Id, field);
                    break;
                case SettingKind.Number:
                    AddIntegerField(row.Id, field);
                    break;
                case SettingKind.Text:
                    AddStringField(row.Id, field);
                    break;
                default:
                    FieldsPanel.Children.Add(new TextBlock
                    {
                        Text = field.Label + " is not editable in this version.",
                        Margin = new Thickness(0, 8, 0, 0),
                        TextWrapping = TextWrapping.Wrap
                    });
                    break;
            }
        }

        foreach (var action in row.Section.Actions)
        {
            AddAction(row.Id, action);
        }

        if (snippets)
        {
            FieldsPanel.Children.Add(new SnippetEditor(_snippets) { Margin = new Thickness(0, 16, 0, 0) });
        }

        if (string.Equals(row.Id, UrlCleanerModule.ModuleId, StringComparison.Ordinal))
        {
            FieldsPanel.Children.Add(new UrlCleanerPreviewView(_urlPreview) { Margin = new Thickness(0, 16, 0, 0) });
        }

        if (colors)
        {
            FieldsPanel.Children.Add(new RecentColorsView(_recentColors) { Margin = new Thickness(0, 16, 0, 0) });
        }
    }

    private void AddBooleanField(string moduleId, SettingField field)
    {
        var box = new CheckBox
        {
            Content = field.Label,
            Margin = new Thickness(0, 8, 0, 0),
            IsChecked = _settings.GetBoolean(moduleId, field.Key, field.BoolDefault)
        };
        var key = field.Key;
        box.Checked += (_, _) => SaveBoolean(moduleId, key, true);
        box.Unchecked += (_, _) => SaveBoolean(moduleId, key, false);
        FieldsPanel.Children.Add(box);
        AddFieldDescription(field.Description);
    }

    private void AddIntegerField(string moduleId, SettingField field)
    {
        FieldsPanel.Children.Add(new TextBlock
        {
            Text = field.Label,
            Margin = new Thickness(0, 10, 0, 4)
        });
        var box = new TextBox
        {
            Text = EffectiveInteger(field, _settings.GetInteger(moduleId, field.Key, field.IntDefault))
                .ToString(CultureInfo.InvariantCulture),
            Width = 120,
            HorizontalAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(8, 6, 8, 6)
        };
        box.LostFocus += (_, _) => SaveInteger(moduleId, field, box);
        FieldsPanel.Children.Add(box);
        AddFieldDescription(field.Description);
    }

    private void AddAction(string moduleId, SettingAction action)
    {
        var button = new Button
        {
            Content = action.Label,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 12, 0, 0),
            Padding = new Thickness(12, 6, 12, 6),
            Cursor = Cursors.Hand
        };
        button.Click += (_, _) => RunModuleAction(moduleId, action);
        FieldsPanel.Children.Add(button);
        AddFieldDescription(action.Description);
    }

    private void AddStringField(string moduleId, SettingField field)
    {
        FieldsPanel.Children.Add(new TextBlock
        {
            Text = field.Label,
            Margin = new Thickness(0, 10, 0, 4)
        });
        var box = new TextBox
        {
            Text = _settings.GetString(moduleId, field.Key) ?? field.StringDefault ?? string.Empty,
            Padding = new Thickness(8, 6, 8, 6)
        };
        if (IsParameterList(moduleId, field.Key))
        {
            box.AcceptsReturn = true;
            box.TextWrapping = TextWrapping.Wrap;
            box.MinHeight = 72;
            box.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        }
        var key = field.Key;
        box.LostFocus += (_, _) => SaveString(moduleId, key, box.Text);
        FieldsPanel.Children.Add(box);
        AddFieldDescription(field.Description);
    }

    private static bool IsParameterList(string moduleId, string key)
        => string.Equals(moduleId, UrlCleanerModule.ModuleId, StringComparison.Ordinal)
           && (string.Equals(key, UrlCleanerModule.StripParametersSetting, StringComparison.Ordinal)
               || string.Equals(key, UrlCleanerModule.KeepParametersSetting, StringComparison.Ordinal));

    private void AddFieldDescription(string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            return;
        }

        FieldsPanel.Children.Add(new TextBlock
        {
            Text = description,
            Margin = new Thickness(0, 2, 0, 4),
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            Foreground = (Brush)FindResource("MutedBrush")
        });
    }

    private void SaveBoolean(string moduleId, string key, bool value)
    {
        try
        {
            _modules.SetBoolean(moduleId, key, value);
        }
        catch (SettingsException ex)
        {
            MessageBox.Show(this, ex.Message, "Trayforge", MessageBoxButton.OK, MessageBoxImage.Warning);
            _fieldsFor = null;
            if (ModuleList.SelectedItem is ModuleRow row)
            {
                ShowModule(row, rebuildFields: true);
            }
        }
    }

    private void SaveInteger(string moduleId, SettingField field, TextBox box)
    {
        var stored = _settings.GetInteger(moduleId, field.Key, field.IntDefault);
        var current = EffectiveInteger(field, stored);
        if (!int.TryParse(box.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            || !IsInIntegerRange(field, value))
        {
            box.Text = current.ToString(CultureInfo.InvariantCulture);
            MessageBox.Show(
                this,
                IntegerRangeMessage(field),
                "Trayforge",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        box.Text = value.ToString(CultureInfo.InvariantCulture);
        if (value == stored)
        {
            return;
        }

        try
        {
            _modules.SetInteger(moduleId, field.Key, value);
        }
        catch (SettingsException ex)
        {
            MessageBox.Show(this, ex.Message, "Trayforge", MessageBoxButton.OK, MessageBoxImage.Warning);
            _fieldsFor = null;
            if (ModuleList.SelectedItem is ModuleRow row)
            {
                ShowModule(row, rebuildFields: true);
            }
        }
    }

    private static int EffectiveInteger(SettingField field, int stored)
    {
        if (field.IntMinimum is int minimum && stored < minimum)
        {
            return field.IntDefault;
        }

        if (field.IntMaximum is int maximum && stored > maximum)
        {
            return field.IntDefault;
        }

        return stored;
    }

    private static bool IsInIntegerRange(SettingField field, int value)
    {
        if (field.IntMinimum is int minimum && value < minimum)
        {
            return false;
        }

        if (field.IntMaximum is int maximum && value > maximum)
        {
            return false;
        }

        return true;
    }

    private static string IntegerRangeMessage(SettingField field)
    {
        if (field.IntMinimum is int minimum && field.IntMaximum is int maximum)
        {
            return field.Label
                + " must be a whole number from "
                + minimum.ToString(CultureInfo.InvariantCulture)
                + " to "
                + maximum.ToString(CultureInfo.InvariantCulture)
                + ".";
        }

        return field.Label + " must be a whole number.";
    }

    private void RunModuleAction(string moduleId, SettingAction action)
    {
        if (!string.IsNullOrEmpty(action.Confirmation))
        {
            var answer = MessageBox.Show(
                this,
                action.Confirmation,
                "Trayforge",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question,
                MessageBoxResult.No);
            if (answer != MessageBoxResult.Yes)
            {
                return;
            }
        }

        try
        {
            if (!_modules.RunAction(moduleId, action.Key))
            {
                MessageBox.Show(
                    this,
                    "That action is not available.",
                    "Trayforge",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(
                this,
                "Couldn't complete that action." + Environment.NewLine + Environment.NewLine + ex.Message,
                "Trayforge",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void SaveString(string moduleId, string key, string value)
    {
        if (string.Equals(_settings.GetString(moduleId, key) ?? string.Empty, value, StringComparison.Ordinal))
        {
            return;
        }

        try
        {
            _modules.SetString(moduleId, key, value);
        }
        catch (SettingsException ex)
        {
            MessageBox.Show(this, ex.Message, "Trayforge", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ExportSettings()
    {
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Export settings",
            Filter = "JSON files (*.json)|*.json|All files (*.*)|*.*",
            FileName = "trayforge-settings.json",
            DefaultExt = "json",
            AddExtension = true,
            OverwritePrompt = true
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            File.WriteAllText(dialog.FileName, _settings.ExportDocument(), Utf8);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(
                this,
                "Couldn't export settings." + Environment.NewLine + Environment.NewLine + ex.Message,
                "Trayforge",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void ImportSettings()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Import settings",
            Filter = "JSON files (*.json)|*.json|All files (*.*)|*.*",
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        string json;
        try
        {
            json = File.ReadAllText(dialog.FileName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(
                this,
                "Couldn't read that file. The current settings were left unchanged."
                + Environment.NewLine + Environment.NewLine
                + ex.Message,
                "Trayforge",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        try
        {
            _settings.ValidateImport(json);
        }
        catch (SettingsException ex)
        {
            MessageBox.Show(
                this,
                "Couldn't import that file. The current settings were left unchanged."
                + Environment.NewLine + Environment.NewLine
                + ex.Message,
                "Trayforge",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        var replace = MessageBox.Show(
            this,
            "Replace the current settings with this file?"
            + Environment.NewLine + Environment.NewLine
            + dialog.FileName,
            "Trayforge",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question,
            MessageBoxResult.No);
        if (replace != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            _modules.ImportDocument(json);
            SyncStartWithWindows();
            ApplyStartupRegistration();
        }
        catch (SettingsException ex)
        {
            MessageBox.Show(this, ex.Message, "Trayforge", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        _fieldsFor = null;
        Refresh();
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
