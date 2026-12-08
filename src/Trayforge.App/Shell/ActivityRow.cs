using System.Globalization;
using Trayforge.Core.Modules;

namespace Trayforge.Shell;

internal sealed class ActivityRow
{
    public ActivityRow(ActivityEntry entry, string moduleLabel)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (string.IsNullOrWhiteSpace(moduleLabel))
        {
            throw new ArgumentException("An activity row needs a module label.", nameof(moduleLabel));
        }

        TimeText = entry.Timestamp.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture);
        ModuleLabel = moduleLabel;
        Message = entry.Message;
        IsError = entry.IsError;
    }

    public string TimeText { get; }

    public string ModuleLabel { get; }

    public string Message { get; }

    public bool IsError { get; }
}
