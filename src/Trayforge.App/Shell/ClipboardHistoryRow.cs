namespace Trayforge.Shell;

internal sealed class ClipboardHistoryRow
{
    public ClipboardHistoryRow(Guid id, string preview, string when, string tip)
    {
        Id = id;
        Preview = preview;
        When = when;
        Tip = tip;
    }

    public Guid Id { get; }

    public string Preview { get; }

    public string When { get; }

    public string Tip { get; }
}
