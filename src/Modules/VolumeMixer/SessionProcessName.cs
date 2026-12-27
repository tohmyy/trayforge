namespace Trayforge.Modules.VolumeMixer;

/// <summary>
/// Chooses the name shown for an audio session. System sounds have no process.
/// A missing process falls back to a usable display name, then to Unknown.
/// </summary>
public static class SessionProcessName
{
    public const string SystemSounds = "System sounds";
    public const string Unknown = "Unknown";

    public static string Resolve(uint processId, bool systemSounds, string? processName, string? displayName)
    {
        if (systemSounds || processId == 0)
        {
            return SystemSounds;
        }

        if (!string.IsNullOrWhiteSpace(processName))
        {
            return processName.Trim();
        }

        if (IsUsableDisplayName(displayName))
        {
            return displayName!.Trim();
        }

        return Unknown;
    }

    private static bool IsUsableDisplayName(string? displayName)
    {
        if (string.IsNullOrWhiteSpace(displayName))
        {
            return false;
        }

        // Core Audio often returns an indirect resource string such as @dll,-123.
        return displayName[0] != '@';
    }
}
