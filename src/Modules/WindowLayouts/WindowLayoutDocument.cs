namespace Trayforge.Modules.WindowLayouts;

/// <summary>
/// Builds a layout document from a window list. Capture does not call Win32 or WPF.
/// A minimized window is stored with the rest and marked minimized.
/// A window with a blank process name is skipped.
/// </summary>
public static class WindowLayoutDocument
{
    private static readonly char[] LineBreaks = { '\r', '\n' };

    public static WindowLayout Capture(string name, IReadOnlyList<TopLevelWindow> windows)
    {
        ArgumentNullException.ThrowIfNull(windows);
        var layoutName = NormalizeName(name);
        var saved = new List<SavedWindow>();
        foreach (var window in windows)
        {
            if (window is null)
            {
                continue;
            }

            var processName = window.ProcessName?.Trim();
            if (string.IsNullOrEmpty(processName))
            {
                continue;
            }

            saved.Add(new SavedWindow(
                processName,
                window.Left,
                window.Top,
                window.Width,
                window.Height,
                window.Minimized));
        }

        return new WindowLayout(layoutName, saved);
    }

    internal static string NormalizeName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var trimmed = name.Trim();
        if (trimmed.Length == 0)
        {
            throw new ArgumentException("A layout needs a name.", nameof(name));
        }

        if (trimmed.IndexOfAny(LineBreaks) >= 0)
        {
            throw new ArgumentException("A layout name has to be one line.", nameof(name));
        }

        return trimmed;
    }
}
