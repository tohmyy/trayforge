namespace Trayforge.Modules.Screenshot;

/// <summary>
/// Captures are written under <c>Pictures\Trayforge</c>.
/// </summary>
public static class ScreenshotPaths
{
    public const string FolderName = "Trayforge";

    public static string OutputDirectory(string? picturesRoot = null)
    {
        var root = string.IsNullOrWhiteSpace(picturesRoot)
            ? Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)
            : picturesRoot;
        if (string.IsNullOrWhiteSpace(root))
        {
            throw new InvalidOperationException("The Pictures folder is not available.");
        }

        return Path.Combine(root, FolderName);
    }
}
