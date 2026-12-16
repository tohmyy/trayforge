namespace Trayforge.Modules.TextSnippets;

/// <summary>
/// A character the user just typed.
/// Set <see cref="Replacement"/> to swallow the character and replace the typed token.
/// </summary>
public sealed class TypedCharacterEventArgs : EventArgs
{
    public TypedCharacterEventArgs(char character) => Character = character;

    public char Character { get; }

    /// <summary>When set, the hook does not deliver <see cref="Character"/> and applies this replacement.</summary>
    public SnippetReplacement? Replacement { get; set; }
}
