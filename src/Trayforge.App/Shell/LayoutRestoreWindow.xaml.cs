using System.Windows;
using System.Windows.Input;

namespace Trayforge.Shell;

/// <summary>
/// Asks which saved layout to restore. Restore stays on the dialog until a name is chosen.
/// </summary>
public partial class LayoutRestoreWindow : Window
{
    public LayoutRestoreWindow(IReadOnlyList<string> layoutNames)
    {
        ArgumentNullException.ThrowIfNull(layoutNames);
        InitializeComponent();
        foreach (var name in layoutNames)
        {
            if (!string.IsNullOrWhiteSpace(name))
            {
                LayoutList.Items.Add(name);
            }
        }

        if (LayoutList.Items.Count == 0)
        {
            StatusText.Text = "No saved layouts.";
            RestoreButton.IsEnabled = false;
        }
        else
        {
            LayoutList.SelectedIndex = 0;
        }

        Loaded += (_, _) => LayoutList.Focus();
    }

    public string LayoutName { get; private set; } = string.Empty;

    private void OnRestoreClick(object sender, RoutedEventArgs e) => AcceptSelection();

    private void OnLayoutDoubleClick(object sender, MouseButtonEventArgs e) => AcceptSelection();

    private void OnCancelClick(object sender, RoutedEventArgs e) => DialogResult = false;

    private void AcceptSelection()
    {
        if (LayoutList.SelectedItem is not string name || string.IsNullOrWhiteSpace(name))
        {
            StatusText.Text = LayoutList.Items.Count == 0
                ? "No saved layouts."
                : "Choose a layout to restore.";
            LayoutList.Focus();
            return;
        }

        LayoutName = name;
        DialogResult = true;
    }
}
