using System.Windows;

namespace Trayforge.Shell;

/// <summary>
/// Asks for a layout name. Save stays on the dialog until the name is one non-blank line.
/// </summary>
public partial class LayoutNameWindow : Window
{
    public LayoutNameWindow()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            NameBox.Focus();
            NameBox.SelectAll();
        };
    }

    public string LayoutName { get; private set; } = string.Empty;

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        var name = NameBox.Text?.Trim() ?? string.Empty;
        if (name.Length == 0)
        {
            StatusText.Text = "A layout needs a name.";
            NameBox.Focus();
            return;
        }

        if (name.Contains('\r', StringComparison.Ordinal) || name.Contains('\n', StringComparison.Ordinal))
        {
            StatusText.Text = "A layout name has to be one line.";
            NameBox.Focus();
            return;
        }

        LayoutName = name;
        DialogResult = true;
    }

    private void OnCancelClick(object sender, RoutedEventArgs e) => DialogResult = false;
}
