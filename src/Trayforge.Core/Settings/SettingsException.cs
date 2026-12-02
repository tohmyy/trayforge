namespace Trayforge.Core.Settings;

public class SettingsException : Exception
{
    public SettingsException(string message)
        : base(message)
    {
    }

    public SettingsException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

public class SettingsLoadException : SettingsException
{
    public SettingsLoadException(string message)
        : base(message)
    {
    }

    public SettingsLoadException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

public sealed class SettingsVersionException : SettingsLoadException
{
    public SettingsVersionException(string message, int fileVersion, int supportedVersion)
        : base(message)
    {
        FileVersion = fileVersion;
        SupportedVersion = supportedVersion;
    }

    public int FileVersion { get; }

    public int SupportedVersion { get; }
}

public sealed class SettingsStoreException : SettingsException
{
    public SettingsStoreException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
