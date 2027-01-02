using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Trayforge.Core.Modules;
using Trayforge.Core.Shell;

namespace Trayforge.Shell;

/// <summary>
/// One tray icon backed by the Windows Forms notify icon. WPF has no tray icon of its own,
/// and this keeps the shell off the Windows App SDK.
/// </summary>
internal sealed class TrayIconController : IDisposable
{
    private readonly Action _showSettings;
    private readonly Action<string> _toggleModule;
    private readonly Action _quit;
    private readonly Func<IReadOnlyList<ModuleSnapshot>> _snapshots;
    private readonly Func<IReadOnlyList<TrayCommand>> _commands;
    private readonly Action? _menuOpening;
    private NotifyIcon? _notifyIcon;
    private ContextMenuStrip? _menu;
    private Icon? _icon;
    private string? _tooltipOverride;
    private bool _disposed;

    public TrayIconController(
        Action showSettings,
        Action<string> toggleModule,
        Action quit,
        Func<IReadOnlyList<ModuleSnapshot>> snapshots,
        Func<IReadOnlyList<TrayCommand>> commands,
        Action? menuOpening = null)
    {
        ArgumentNullException.ThrowIfNull(showSettings);
        ArgumentNullException.ThrowIfNull(toggleModule);
        ArgumentNullException.ThrowIfNull(quit);
        ArgumentNullException.ThrowIfNull(snapshots);
        ArgumentNullException.ThrowIfNull(commands);
        _showSettings = showSettings;
        _toggleModule = toggleModule;
        _quit = quit;
        _snapshots = snapshots;
        _commands = commands;
        _menuOpening = menuOpening;
    }

    public void Show()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_notifyIcon is not null)
        {
            return;
        }

        Application.EnableVisualStyles();
        _icon = LoadIcon();
        _menu = new ContextMenuStrip();
        _menu.Opening += (_, _) =>
        {
            // A menu opened from the keyboard does not raise the right-click below.
            // The callback can ignore this process and keep the window it already stored.
            _menuOpening?.Invoke();
            RebuildMenu();
        };

        _notifyIcon = new NotifyIcon
        {
            Icon = _icon,
            Visible = true,
            Text = "Trayforge",
            ContextMenuStrip = _menu
        };
        _notifyIcon.MouseDown += (_, args) =>
        {
            if (args.Button == MouseButtons.Right)
            {
                _menuOpening?.Invoke();
            }
        };
        _notifyIcon.MouseUp += (_, args) =>
        {
            if (args.Button == MouseButtons.Left)
            {
                _showSettings();
            }
        };
        Refresh();
    }

    public void SetTooltipOverride(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        _tooltipOverride = text;
        ApplyTooltip();
    }

    public void ClearTooltipOverride()
    {
        _tooltipOverride = null;
        ApplyTooltip();
    }

    public void ShowNotification(string title, string message)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(message);
        if (_notifyIcon is null)
        {
            return;
        }

        _notifyIcon.ShowBalloonTip(5000, title, message, ToolTipIcon.Warning);
    }

    public void Refresh()
    {
        ApplyTooltip();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_notifyIcon is not null)
        {
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
            _notifyIcon = null;
        }

        _menu?.Dispose();
        _menu = null;
        _icon?.Dispose();
        _icon = null;
    }

    private void ApplyTooltip()
    {
        if (_notifyIcon is null)
        {
            return;
        }

        var text = _tooltipOverride ?? DefaultTooltip();
        _notifyIcon.Text = text.Length <= 127 ? text : text[..124] + "...";
    }

    private string DefaultTooltip()
    {
        var active = new List<string>();
        foreach (var snapshot in _snapshots())
        {
            if (snapshot.IsActive)
            {
                active.Add(snapshot.Name);
            }
        }

        return active.Count == 0 ? "Trayforge" : "Trayforge: " + string.Join(", ", active);
    }

    private void RebuildMenu()
    {
        if (_menu is null)
        {
            return;
        }

        _menu.Items.Clear();
        _menu.Items.Add(new ToolStripMenuItem("Settings…", null, (_, _) => _showSettings()));
        _menu.Items.Add(new ToolStripSeparator());
        foreach (var snapshot in _snapshots())
        {
            var item = new ToolStripMenuItem(TrayMenuLabel.Format(snapshot))
            {
                Checked = snapshot.IsEnabledInSettings
            };
            var id = snapshot.Id;
            item.Click += (_, _) => _toggleModule(id);
            _menu.Items.Add(item);
        }

        foreach (var command in _commands())
        {
            var invoke = command.Invoke;
            _menu.Items.Add(new ToolStripMenuItem(command.Label, null, (_, _) => invoke()));
        }

        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(new ToolStripMenuItem("Quit", null, (_, _) => _quit()));
    }

    private static Icon LoadIcon()
    {
        try
        {
            var size = SystemInformation.SmallIconSize;
            return new Icon(TrayAssets.IconPath, size.Width, size.Height);
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException or FileNotFoundException)
        {
            return (Icon)SystemIcons.Application.Clone();
        }
    }
}
