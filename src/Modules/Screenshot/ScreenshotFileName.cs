using System.Globalization;

namespace Trayforge.Modules.Screenshot;

/// <summary>
/// PNG names for captures: <c>Screenshot yyyy-MM-dd HHmmss.png</c>.
/// A second capture in the same second adds <c>-2</c>, <c>-3</c>, and so on.
/// </summary>
public static class ScreenshotFileName
{
    public const string Prefix = "Screenshot ";
    public const string Extension = ".png";

    public static string Create(DateTime localTime)
        => string.Create(
            CultureInfo.InvariantCulture,
            $"{Prefix}{localTime:yyyy-MM-dd HHmmss}{Extension}");

    /// <summary>
    /// Returns a path under <paramref name="directory"/> that does not already exist.
    /// </summary>
    public static string Allocate(string directory, DateTime localTime, Func<string, bool> exists)
    {
        if (string.IsNullOrWhiteSpace(directory))
        {
            throw new ArgumentException("A screenshot directory is required.", nameof(directory));
        }

        ArgumentNullException.ThrowIfNull(exists);

        var stem = string.Create(
            CultureInfo.InvariantCulture,
            $"{Prefix}{localTime:yyyy-MM-dd HHmmss}");
        var candidate = Path.Combine(directory, stem + Extension);
        if (!exists(candidate))
        {
            return candidate;
        }

        for (var suffix = 2; suffix < 1000; suffix++)
        {
            candidate = Path.Combine(
                directory,
                string.Create(CultureInfo.InvariantCulture, $"{stem}-{suffix}{Extension}"));
            if (!exists(candidate))
            {
                return candidate;
            }
        }

        throw new IOException("Couldn't find an unused screenshot file name.");
    }
}
