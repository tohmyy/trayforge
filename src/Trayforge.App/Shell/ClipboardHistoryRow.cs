using System.ComponentModel;

namespace Trayforge.Shell;

internal sealed class ClipboardHistoryRow : INotifyPropertyChanged
{
    private bool _highlighted;

    public ClipboardHistoryRow(Guid id, string preview, string when, string tip, bool highlighted)
    {
        Id = id;
        Preview = preview;
        When = when;
        Tip = tip;
        _highlighted = highlighted;
    }

    public Guid Id { get; }

    public string Preview { get; }

    public string When { get; }

    public string Tip { get; }

    public bool Highlighted
    {
        get => _highlighted;
        set
        {
            if (_highlighted == value)
            {
                return;
            }

            _highlighted = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Highlighted)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}
