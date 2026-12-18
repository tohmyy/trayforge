using Trayforge.Core.Modules;

namespace Trayforge.Modules.UrlCleaner;

/// <summary>
/// While this module is on, a copied http or https link is put back on the clipboard
/// without tracking parameters. Settings name extra parameters to strip and parameters
/// to always keep. A kept name wins over the built-in list. Other clipboard text is left
/// as it is. The last link this module rewrites is kept for the settings window.
/// </summary>
public sealed class UrlCleanerModule : TrayModuleBase
{
    public const string ModuleId = "url-cleaner";
    public const string DisplayName = "URL cleaner";
    public const string Summary = "While this module is on, a copied http or https link is put back on the clipboard without tracking parameters (utm_source, utm_medium, utm_campaign, utm_term, utm_content, gclid, and fbclid). Also strip and Always keep in Settings add or protect parameter names. A kept name stays even when it is in the built-in list. The rest of the link, including the part after #, stays. Other clipboard text is left as it is. Settings shows the last link this module cleaned.";
    public const string StripParametersSetting = "stripParameters";
    public const string KeepParametersSetting = "keepParameters";

    private readonly IClipboard _clipboard;
    private readonly IClipboardChangeSource _changes;
    private readonly UrlCleanerPreviewStore _preview;
    private bool _applying;

    public UrlCleanerModule(IClipboard clipboard, IClipboardChangeSource changes, UrlCleanerPreviewStore preview)
        : base(ModuleId, DisplayName, Summary)
    {
        ArgumentNullException.ThrowIfNull(clipboard);
        ArgumentNullException.ThrowIfNull(changes);
        ArgumentNullException.ThrowIfNull(preview);
        _clipboard = clipboard;
        _changes = changes;
        _preview = preview;
    }

    protected override void OnEnable(IModuleContext context)
    {
        _preview.Reload();
        if (_preview.LoadProblem is string problem)
        {
            context.Log.ReportError(Id, problem);
        }

        var ready = false;
        try
        {
            _changes.Changed += OnClipboardChanged;
            _changes.Start();
            context.Log.Info(Id, "Watching the clipboard for http and https links.");
            context.Log.Info(Id, Describe(ReadRules(context)));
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

    protected override void OnSettingsUpdated(IModuleContext context)
        => context.Log.Info(Id, Describe(ReadRules(context)));

    private UrlParameterRules ReadRules(IModuleContext context)
        => UrlParameterRules.Parse(
            context.Settings.GetString(Id, StripParametersSetting),
            context.Settings.GetString(Id, KeepParametersSetting));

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
            var rewrite = UrlCleaner.Rewrite(_clipboard.ReadText(), ReadRules(context));
            if (rewrite is null)
            {
                return;
            }

            _applying = true;
            try
            {
                _clipboard.WriteText(rewrite.After);
            }
            finally
            {
                _applying = false;
            }

            try
            {
                _preview.Remember(rewrite.Before, rewrite.After);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                context.Log.ReportError(Id, "Couldn't save the last cleaned link.", ex);
            }
        }
#pragma warning disable CA1031 // A clipboard notification must not escape into the window procedure.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            context.Log.ReportError(Id, "Couldn't clean the copied link.", ex);
        }
    }

    private static string Describe(UrlParameterRules rules)
    {
        var strip = rules.ExtraStrip.Count == 0
            ? "No extra parameters to strip."
            : "Also stripping " + string.Join(", ", rules.ExtraStrip) + ".";
        var keep = rules.Keep.Count == 0
            ? "No parameters to always keep."
            : "Always keeping " + string.Join(", ", rules.Keep) + ".";
        return strip + " " + keep;
    }
}
