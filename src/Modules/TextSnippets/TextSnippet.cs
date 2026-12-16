namespace Trayforge.Modules.TextSnippets;

/// <summary>
/// One named piece of text saved on this machine.
/// </summary>
public sealed record TextSnippet(Guid Id, string Name, string Text);
