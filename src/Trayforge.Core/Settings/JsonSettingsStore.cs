using System.Text;

namespace Trayforge.Core.Settings;

/// <summary>
/// Writes a settings file by replacing it atomically: the new text is written to a
/// temporary file in the same directory, then moved into place.
/// </summary>
public sealed class JsonSettingsStore : ISettingsStore
{
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    public JsonSettingsStore(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException("A settings path is required.", nameof(path));
        }

        Location = Path.GetFullPath(path);
    }

    public string Location { get; }

    public bool Exists => File.Exists(Location);

    public string? Read()
    {
        if (!File.Exists(Location))
        {
            return null;
        }

        return File.ReadAllText(Location, Utf8);
    }

    public void Write(string contents)
    {
        ArgumentNullException.ThrowIfNull(contents);
        var directory = Path.GetDirectoryName(Location)
            ?? throw new IOException($"Settings path '{Location}' has no directory.");
        Directory.CreateDirectory(directory);

        var temporary = Location + "." + Guid.NewGuid().ToString("n") + ".tmp";
        try
        {
            File.WriteAllText(temporary, contents, Utf8);
            File.Move(temporary, Location, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }
}
