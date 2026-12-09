namespace Trayforge.Shell;

internal sealed class TrayCommand
{
    public TrayCommand(string label, Action invoke)
    {
        if (string.IsNullOrWhiteSpace(label))
        {
            throw new ArgumentException("A tray command needs a label.", nameof(label));
        }

        ArgumentNullException.ThrowIfNull(invoke);
        Label = label.Trim();
        Invoke = invoke;
    }

    public string Label { get; }

    public Action Invoke { get; }
}
