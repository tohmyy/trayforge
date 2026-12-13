namespace Trayforge.Modules.TextSnippets;

/// <summary>
/// Writes snippet text to the clipboard. The settings editor calls this when the user copies a snippet.
/// </summary>
public interface ISnippetClipboard
{
    /// <summary>Replaces the clipboard contents with <paramref name="text"/>.</summary>
    void WriteText(string text);
}
