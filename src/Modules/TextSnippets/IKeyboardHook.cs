namespace Trayforge.Modules.TextSnippets;

/// <summary>
/// Observes typed characters while snippet expansion is on.
/// <see cref="Start"/> and <see cref="StopListening"/> run on the thread that should see the keys.
/// The Windows implementation is a low-level keyboard hook and needs that thread to pump messages.
/// </summary>
public interface IKeyboardHook
{
    /// <summary>Raised with a character the user typed, before it is left in the target window.</summary>
    event EventHandler<TypedCharacterEventArgs>? CharacterTyped;

    /// <summary>Raised when Backspace is typed, so a partial token can drop its last character.</summary>
    event EventHandler? BackspaceTyped;

    /// <summary>Raised when a key breaks the token, such as an arrow key or a shortcut.</summary>
    event EventHandler? TypingInterrupted;

    void Start();

    /// <summary>Stops observing keys. Safe to call when the hook is not installed.</summary>
    void StopListening();
}
