namespace Trayforge.Shell;

internal sealed class FileShelfRow
{
    public FileShelfRow(Guid id, string name, string path, string status, bool missing)
    {
        Id = id;
        Name = name;
        Path = path;
        Status = status;
        Missing = missing;
    }

    public Guid Id { get; }

    public string Name { get; }

    public string Path { get; }

    public string Status { get; }

    public bool Missing { get; }
}
