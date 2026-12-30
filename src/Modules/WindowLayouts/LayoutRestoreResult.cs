namespace Trayforge.Modules.WindowLayouts;

/// <summary>
/// Outcome of restoring one named layout. <see cref="Skipped"/> counts saved windows
/// whose process name was not running.
/// </summary>
public sealed record LayoutRestoreResult(string LayoutName, int Restored, int Skipped)
{
    /// <summary>Short status text that includes how many windows were skipped.</summary>
    public string Report
    {
        get
        {
            if (Skipped == 0)
            {
                return "Restored layout " + LayoutName + ". Skipped 0.";
            }

            if (Skipped == 1)
            {
                return "Restored layout " + LayoutName + ". Skipped 1 window that is not running.";
            }

            return "Restored layout " + LayoutName + ". Skipped " + Skipped + " windows that are not running.";
        }
    }
}
