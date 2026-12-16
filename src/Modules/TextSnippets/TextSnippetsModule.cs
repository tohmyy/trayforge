using Trayforge.Core.Modules;

namespace Trayforge.Modules.TextSnippets;

/// <summary>
/// Named text stored as JSON in the module folder. The settings window edits the list.
/// While the module is on, an optional prefix replaces a typed token such as <c>;addr</c>
/// with the snippet. The prefix is blank, and expansion is off, until the user sets one.
/// Turning the module off leaves the file where it is and stops the keyboard hook.
/// </summary>
public sealed class TextSnippetsModule : TrayModuleBase
{
    public const string ModuleId = "text-snippets";
    public const string DisplayName = "Text snippets";
    public const string Summary = "Keeps named bits of text on this machine. Add, edit, and delete them in Settings, and copy one to the clipboard. While this module is on, a prefix you set replaces a typed token such as ;addr with the snippet. The prefix starts blank, so expansion is off until you set one. Snippets are stored in this module's folder.";
    public const string ExpansionPrefixSetting = "expansionPrefix";

    private readonly TextSnippetStore _store;
    private readonly IKeyboardHook _keyboard;
    private SnippetExpander? _expander;

    public TextSnippetsModule(TextSnippetStore store, IKeyboardHook keyboard)
        : base(ModuleId, DisplayName, Summary)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(keyboard);
        _store = store;
        _keyboard = keyboard;
    }

    protected override void OnEnable(IModuleContext context)
    {
        context.PrepareStorageDirectory();
        _store.Reload();
        if (_store.LoadProblem is string problem)
        {
            context.Log.ReportError(Id, problem);
        }

        _expander = new SnippetExpander(() => _store.Snippets, ReadPrefix);
        var ready = false;
        try
        {
            _keyboard.CharacterTyped += OnCharacterTyped;
            _keyboard.BackspaceTyped += OnBackspaceTyped;
            _keyboard.TypingInterrupted += OnTypingInterrupted;
            _keyboard.Start();
            context.Log.Info(Id, "Edit snippets in Settings. They are saved in this module's folder.");
            context.Log.Info(Id, DescribeExpansion(ReadPrefix()));
            ready = true;
        }
        finally
        {
            if (!ready)
            {
                DetachKeyboard();
            }
        }
    }

    protected override void OnDisable() => DetachKeyboard();

    protected override void OnSettingsUpdated(IModuleContext context)
    {
        _expander?.Reset();
        context.Log.Info(Id, DescribeExpansion(ReadPrefix()));
    }

    private string? ReadPrefix()
    {
        var context = Context;
        if (context is null)
        {
            return null;
        }

        return context.Settings.GetString(Id, ExpansionPrefixSetting);
    }

    private void OnCharacterTyped(object? sender, TypedCharacterEventArgs e)
    {
        var expander = _expander;
        var context = Context;
        if (expander is null || context is null)
        {
            return;
        }

        try
        {
            e.Replacement = expander.Accept(e.Character);
        }
#pragma warning disable CA1031 // A bad key must not escape into the keyboard hook.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            expander.Reset();
            context.Log.ReportError(Id, "Couldn't expand a snippet.", ex);
        }
    }

    private void OnBackspaceTyped(object? sender, EventArgs e) => _expander?.Backspace();

    private void OnTypingInterrupted(object? sender, EventArgs e) => _expander?.Reset();

    private void DetachKeyboard()
    {
        _keyboard.CharacterTyped -= OnCharacterTyped;
        _keyboard.BackspaceTyped -= OnBackspaceTyped;
        _keyboard.TypingInterrupted -= OnTypingInterrupted;
        _keyboard.StopListening();
        _expander = null;
    }

    private static string DescribeExpansion(string? prefix)
    {
        var normalized = SnippetExpander.NormalizePrefix(prefix);
        if (normalized is null)
        {
            if (string.IsNullOrWhiteSpace(prefix))
            {
                return "Snippet expansion is off. Set a prefix in Settings to replace a typed token.";
            }

            return FormattableString.Invariant(
                $"Snippet expansion is off. The prefix needs to be 1 to {SnippetExpander.MaxPrefixLength} characters with no spaces.");
        }

        return "Snippet expansion is on. Typing " + normalized + " and a snippet name replaces that token.";
    }
}
