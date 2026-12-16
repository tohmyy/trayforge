using System.Windows;
using Trayforge.Modules.TextSnippets;

namespace Trayforge.Shell;

/// <summary>
/// Writes snippet text through the WPF clipboard. Called from the settings window.
/// </summary>
internal sealed class SnippetClipboard : ISnippetClipboard
{
    public void WriteText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        Clipboard.SetText(text);
    }
}
