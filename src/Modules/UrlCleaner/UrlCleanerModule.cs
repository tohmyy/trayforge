using Trayforge.Core.Modules;

namespace Trayforge.Modules.UrlCleaner;

/// <summary>
/// While this module is on, a copied http or https link is put back on the clipboard
/// without the built-in tracking parameters. Other clipboard text is left as it is.
/// </summary>
public sealed class UrlCleanerModule : TrayModuleBase
{
    public const string ModuleId = "url-cleaner";
    public const string DisplayName = "URL cleaner";
    public const string Summary = "While this module is on, a copied http or https link is put back on the clipboard without tracking parameters (utm_source, utm_medium, utm_campaign, utm_term, utm_content, gclid, and fbclid). The rest of the link, including the part after #, stays. Other clipboard text is left as it is.";

    private readonly IClipboard _clipboard;
    private readonly IClipboardChangeSource _changes;
    private bool _applying;

    public UrlCleanerModule(IClipboard clipboard, IClipboardChangeSource changes)
        : base(ModuleId, DisplayName, Summary)
    {
        ArgumentNullException.ThrowIfNull(clipboard);
        ArgumentNullException.ThrowIfNull(changes);
        _clipboard = clipboard;
        _changes = changes;
    }

    protected override void OnEnable(IModuleContext context)
    {
        var ready = false;
        try
        {
            _changes.Changed += OnClipboardChanged;
            _changes.Start();
            context.Log.Info(Id, "Watching the clipboard for http and https links.");
            ready = true;
        }
        finally
        {
            if (!ready)
            {
                _changes.Changed -= OnClipboardChanged;
                _changes.StopListening();
            }
        }
    }

    protected override void OnDisable()
    {
        _changes.Changed -= OnClipboardChanged;
        _changes.StopListening();
    }

    private void OnClipboardChanged(object? sender, EventArgs e)
    {
        if (_applying)
        {
            return;
        }

        var context = Context;
        if (context is null)
        {
            return;
        }

        try
        {
            var cleaned = UrlCleaner.Clean(_clipboard.ReadText());
            if (cleaned is null)
            {
                return;
            }

            _applying = true;
            try
            {
                _clipboard.WriteText(cleaned);
            }
            finally
            {
                _applying = false;
            }
        }
#pragma warning disable CA1031 // A clipboard notification must not escape into the window procedure.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            context.Log.ReportError(Id, "Couldn't clean the copied link.", ex);
        }
    }
}
