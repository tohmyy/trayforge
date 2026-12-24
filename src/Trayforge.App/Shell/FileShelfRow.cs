namespace Trayforge.Shell;

internal sealed class FileShelfRow
{
    public FileShelfRow(
        Guid id,
        string name,
        string path,
        string status,
        bool missing,
        bool pinned,
        string pinLabel)
    {
        Id = id;
        Name = name;
        Path = path;
        Status = status;
        Missing = missing;
        Pinned = pinned;
        PinLabel = pinLabel;
    }

    public Guid Id { get; }

    public string Name { get; }

    public string Path { get; }

    public string Status { get; }

    public bool Missing { get; }

    public bool Pinned { get; }

    public string PinLabel { get; }
}
