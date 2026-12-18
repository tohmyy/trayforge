namespace Trayforge.Modules.UrlCleaner;

/// <summary>
/// A copied link and the link that replaced it on the clipboard.
/// <see cref="Before"/> is the trimmed URL that was copied.
/// <see cref="After"/> is what the cleaner wrote back.
/// </summary>
public sealed record UrlCleanerPreview(string Before, string After);
