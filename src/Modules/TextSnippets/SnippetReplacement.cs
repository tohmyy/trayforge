namespace Trayforge.Modules.TextSnippets;

/// <summary>
/// A typed token, such as <c>;addr</c>, that a snippet replaces.
/// <see cref="CharactersAlreadyTyped"/> of those characters are already in the target window.
/// The hook deletes them and inserts <see cref="InsertText"/>.
/// </summary>
public sealed class SnippetReplacement
{
    public SnippetReplacement(string trigger, string text)
    {
        ArgumentNullException.ThrowIfNull(trigger);
        ArgumentNullException.ThrowIfNull(text);
        if (trigger.Length == 0)
        {
            throw new ArgumentException("A replacement needs the typed trigger.", nameof(trigger));
        }

        Trigger = trigger;
        Text = text;
    }

    /// <summary>The prefix plus the snippet name that was typed.</summary>
    public string Trigger { get; }

    /// <summary>The snippet body that replaces <see cref="Trigger"/>.</summary>
    public string Text { get; }

    /// <summary>
    /// A character that ended the token and is not part of <see cref="Trigger"/>.
    /// The hook types it after the snippet. Null when the last character of the trigger completed the match.
    /// </summary>
    public char? Following { get; init; }

    /// <summary>
    /// How many characters of <see cref="Trigger"/> are already in the target window.
    /// The character that completed the match has not been delivered yet.
    /// </summary>
    public int CharactersAlreadyTyped => Following is null ? Trigger.Length - 1 : Trigger.Length;

    /// <summary>The snippet body, then <see cref="Following"/> when that character should still appear.</summary>
    public string InsertText => Following is char extra ? Text + extra : Text;
}
