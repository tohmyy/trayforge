using Trayforge.Core.Settings;

namespace Trayforge.Core.Shell;

/// <summary>
/// Turns the Start with Windows setting into a per-user Run value.
/// When the setting is on, the value is the quoted path of this program.
/// When it is off, that value is removed. A value that already holds the
/// same command is left in place.
/// </summary>
public sealed class WindowsStartup
{
    /// <summary>
    /// The Run value Trayforge owns. Other values under the Run key are left alone.
    /// </summary>
    public const string RunValueName = "Trayforge";

    private readonly ISettingsService _settings;
    private readonly IStartupRunKey _runKey;
    private readonly string _command;

    public WindowsStartup(ISettingsService settings, IStartupRunKey runKey, string executablePath)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(runKey);
        _settings = settings;
        _runKey = runKey;
        _command = FormatRunCommand(executablePath);
    }

    /// <summary>
    /// Whether the saved settings ask Trayforge to start at sign-in. Off until the user turns it on.
    /// </summary>
    public bool IsEnabled => _settings.StartWithWindows;

    /// <summary>
    /// Makes the Run key match the saved setting. Called when Trayforge starts,
    /// and again after a settings import replaces that setting.
    /// </summary>
    public void ApplySavedSetting() => Apply(_settings.StartWithWindows);

    /// <summary>
    /// Stores <paramref name="enabled"/> and registers or removes the Run value.
    /// When the setting is already stored, the settings file is left unchanged
    /// and only the Run key is brought into line.
    /// </summary>
    public void SetEnabled(bool enabled)
    {
        if (_settings.StartWithWindows != enabled)
        {
            _settings.SetStartWithWindows(enabled);
            _settings.Save();
        }

        Apply(enabled);
    }

    /// <summary>
    /// The command written to the Run key: the full program path, wrapped in quotes.
    /// </summary>
    public static string FormatRunCommand(string executablePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);
        if (executablePath.Contains('"', StringComparison.Ordinal))
        {
            throw new ArgumentException("The program path cannot contain a double quote.", nameof(executablePath));
        }

        var fullPath = Path.GetFullPath(executablePath);
        if (fullPath.Contains('"', StringComparison.Ordinal))
        {
            throw new ArgumentException("The program path cannot contain a double quote.", nameof(executablePath));
        }

        return "\"" + fullPath + "\"";
    }

    private void Apply(bool enabled)
    {
        if (!enabled)
        {
            _runKey.DeleteValue(RunValueName);
            return;
        }

        var existing = _runKey.GetValue(RunValueName);
        if (string.Equals(existing, _command, StringComparison.Ordinal))
        {
            return;
        }

        _runKey.SetValue(RunValueName, _command);
    }
}
