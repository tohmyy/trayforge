using Trayforge.Core.Modules;

namespace Trayforge.Modules.TextSnippets;

/// <summary>
/// Named text stored as JSON in the module folder. The settings window edits the list.
/// Turning the module off leaves the file where it is.
/// </summary>
public sealed class TextSnippetsModule : TrayModuleBase
{
    public const string ModuleId = "text-snippets";
    public const string DisplayName = "Text snippets";
    public const string Summary = "Keeps named bits of text on this machine. Add, edit, and delete them in Settings, and copy one to the clipboard. Snippets are stored in this module's folder.";

    private readonly TextSnippetStore _store;

    public TextSnippetsModule(TextSnippetStore store)
        : base(ModuleId, DisplayName, Summary)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
    }

    protected override void OnEnable(IModuleContext context)
    {
        context.PrepareStorageDirectory();
        _store.Reload();
        if (_store.LoadProblem is string problem)
        {
            context.Log.ReportError(Id, problem);
        }

        context.Log.Info(Id, "Edit snippets in Settings. They are saved in this module's folder.");
    }

    protected override void OnDisable()
    {
        // Snippets stay in the module folder. The settings editor keeps working.
    }
}
