namespace Trayforge.Core.Settings;

/// <summary>
/// Where a settings document is read and written. <see cref="Read"/> returns null when
/// nothing has been stored yet.
/// </summary>
public interface ISettingsStore
{
    bool Exists { get; }

    string Location { get; }

    string? Read();

    void Write(string contents);
}
