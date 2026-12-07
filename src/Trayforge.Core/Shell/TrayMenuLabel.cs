using System.Text;
using Trayforge.Core.Modules;

namespace Trayforge.Core.Shell;

/// <summary>
/// Text for one module row in the tray menu. When the snapshot carries a fault,
/// the label includes a shortened copy of that text. A module with no fault is
/// labeled with its name alone, so a recovered module does not keep a stale fault.
/// </summary>
public static class TrayMenuLabel
{
    /// <summary>Maximum number of characters of fault text included in the menu label.</summary>
    public const int MaxFaultLength = 80;

    /// <summary>
    /// Menu text for <paramref name="snapshot"/>. A shortened fault is included when
    /// the snapshot has one. The name alone is used when there is no fault to show.
    /// </summary>
    public static string Format(ModuleSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (snapshot.Fault is null)
        {
            return snapshot.Name;
        }

        var fault = Shorten(snapshot.Fault);
        if (fault.Length == 0)
        {
            return snapshot.Name + " (failed)";
        }

        return snapshot.Name + " (failed: " + fault + ")";
    }

    private static string Shorten(string fault)
    {
        var builder = new StringBuilder(fault.Length);
        var pendingSpace = false;
        foreach (var character in fault)
        {
            if (char.IsWhiteSpace(character))
            {
                pendingSpace = builder.Length > 0;
                continue;
            }

            if (pendingSpace)
            {
                builder.Append(' ');
                pendingSpace = false;
            }

            builder.Append(character);
        }

        if (builder.Length <= MaxFaultLength)
        {
            return builder.ToString();
        }

        var cut = MaxFaultLength - 3;
        while (cut > 0 && builder[cut - 1] == ' ')
        {
            cut--;
        }

        builder.Length = cut;
        builder.Append("...");
        return builder.ToString();
    }
}
