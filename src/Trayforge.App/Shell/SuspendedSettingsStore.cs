using Trayforge.Core.Settings;

namespace Trayforge.Shell;

/// <summary>
/// Used after the on-disk settings file could not be read. Reads return nothing so the
/// shell can boot from defaults, and writes fail so a later edit cannot replace the
/// file the user still needs to fix.
/// </summary>
internal sealed class SuspendedSettingsStore : ISettingsStore
{
    private readonly string _location;

    public SuspendedSettingsStore(string location)
    {
        if (string.IsNullOrWhiteSpace(location))
        {
            throw new ArgumentException("A settings path is required.", nameof(location));
        }

        _location = location;
    }

    public bool Exists => true;

    public string Location => _location;

    public string? Read() => null;

    public void Write(string contents)
    {
        ArgumentNullException.ThrowIfNull(contents);
        throw new SettingsStoreException(
            $"Settings were not saved because {_location} could not be read. Fix or replace that file, then restart Trayforge.",
            new InvalidOperationException("Settings writes are suspended."));
    }
}
