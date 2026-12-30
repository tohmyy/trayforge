namespace Trayforge.Modules.WindowLayouts;

/// <summary>
/// Restores a saved layout by moving running windows whose process name matches.
/// A saved window whose process name is not running is skipped. Matching ignores
/// case, and each running window is used at most once. This type does not call Win32 or WPF.
/// </summary>
public static class WindowLayoutRestore
{
    public static LayoutRestoreResult Apply(
        WindowLayout layout,
        IReadOnlyList<TopLevelWindow> running,
        IWindowMover mover)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(running);
        ArgumentNullException.ThrowIfNull(mover);

        var used = running.Count == 0 ? Array.Empty<bool>() : new bool[running.Count];
        var restored = 0;
        var skipped = 0;

        foreach (var saved in layout.Windows)
        {
            if (saved is null)
            {
                continue;
            }

            var processName = saved.ProcessName?.Trim();
            if (string.IsNullOrEmpty(processName))
            {
                skipped++;
                continue;
            }

            var index = IndexOfMatch(running, used, processName);
            if (index < 0)
            {
                skipped++;
                continue;
            }

            used[index] = true;
            mover.Move(running[index], saved);
            restored++;
        }

        return new LayoutRestoreResult(layout.Name, restored, skipped);
    }

    private static int IndexOfMatch(IReadOnlyList<TopLevelWindow> running, bool[] used, string processName)
    {
        for (var index = 0; index < running.Count; index++)
        {
            if (used[index])
            {
                continue;
            }

            var window = running[index];
            if (window is null)
            {
                continue;
            }

            var candidate = window.ProcessName?.Trim();
            if (string.IsNullOrEmpty(candidate))
            {
                continue;
            }

            if (string.Equals(candidate, processName, StringComparison.OrdinalIgnoreCase))
            {
                return index;
            }
        }

        return -1;
    }
}
