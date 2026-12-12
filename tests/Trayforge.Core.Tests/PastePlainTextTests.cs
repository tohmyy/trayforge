using Trayforge.Core.Modules;
using Trayforge.Core.Tests.Support;
using Trayforge.Modules.PastePlainText;

namespace Trayforge.Core.Tests;

public class PastePlainTextTests
{
    [Fact]
    public void Factory_metadata_matches_the_module()
    {
        var commands = new PastePlainTextCommands(new FakeClipboard(), new FakePasteKeystroke());
        var factory = new PastePlainTextModuleFactory(commands);

        using var module = factory.Create();

        Assert.Equal(PastePlainTextModule.ModuleId, factory.Id);
        Assert.Equal("paste-plain-text", module.Id);
        Assert.Equal(factory.Name, module.Name);
        Assert.Equal(factory.Description, module.Description);
        Assert.Equal("Paste", factory.SettingsSection.Title);
        Assert.Empty(factory.SettingsSection.Fields);
        Assert.Empty(factory.SettingsSection.Actions);
    }

    [Fact]
    public void Rich_formats_are_dropped_and_the_unicode_text_is_kept()
    {
        var rich = Rich("Hello");

        var plain = PlainTextConversion.ToPlainText(rich);

        Assert.NotNull(plain);
        Assert.Equal("Hello", plain.UnicodeText);
        Assert.Equal(ClipboardFormat.UnicodeText, Assert.Single(plain.Formats));
        Assert.DoesNotContain(ClipboardFormat.Rtf, plain.Formats);
        Assert.DoesNotContain(ClipboardFormat.Html, plain.Formats);

        var spaced = PlainTextConversion.ToPlainText(ClipboardContents.UnicodeOnly("  "));
        Assert.NotNull(spaced);
        Assert.Equal("  ", spaced.UnicodeText);
    }

    [Fact]
    public void Conversion_returns_null_for_an_empty_or_non_text_clipboard()
    {
        Assert.Null(PlainTextConversion.ToPlainText(ClipboardContents.Empty));
        Assert.Null(PlainTextConversion.ToPlainText(
            new ClipboardContents(string.Empty, new[] { ClipboardFormat.UnicodeText })));
        Assert.Null(PlainTextConversion.ToPlainText(
            new ClipboardContents(null, new[] { "CF_BITMAP" })));
        Assert.Null(PlainTextConversion.ToPlainText(
            new ClipboardContents(null, new[] { ClipboardFormat.Rtf, ClipboardFormat.Html })));
    }

    [Fact]
    public void Rich_clipboard_data_is_rewritten_as_unicode_text_and_pasted()
    {
        var clipboard = new FakeClipboard { Contents = Rich("Hello") };
        var paste = new FakePasteKeystroke();

        Assert.True(PlainTextPaste.TryPaste(clipboard, paste));

        Assert.Equal(new[] { "Hello" }, clipboard.Writes);
        Assert.Equal("Hello", clipboard.Contents.UnicodeText);
        Assert.Equal(ClipboardFormat.UnicodeText, Assert.Single(clipboard.Contents.Formats));
        Assert.DoesNotContain(ClipboardFormat.Rtf, clipboard.Contents.Formats);
        Assert.DoesNotContain(ClipboardFormat.Html, clipboard.Contents.Formats);
        Assert.Equal(1, paste.SendCount);
    }

    [Fact]
    public void Empty_or_non_text_clipboard_does_not_rewrite_or_paste()
    {
        var clipboard = new FakeClipboard();
        var paste = new FakePasteKeystroke();

        Assert.False(PlainTextPaste.TryPaste(clipboard, paste));
        Assert.Same(ClipboardContents.Empty, clipboard.Contents);

        var blank = new ClipboardContents(string.Empty, new[] { ClipboardFormat.UnicodeText });
        clipboard.Contents = blank;
        Assert.False(PlainTextPaste.TryPaste(clipboard, paste));
        Assert.Same(blank, clipboard.Contents);

        var bitmap = new ClipboardContents(null, new[] { "CF_BITMAP" });
        clipboard.Contents = bitmap;
        Assert.False(PlainTextPaste.TryPaste(clipboard, paste));
        Assert.Same(bitmap, clipboard.Contents);

        var richWithoutText = new ClipboardContents(null, new[] { ClipboardFormat.Rtf, ClipboardFormat.Html });
        clipboard.Contents = richWithoutText;
        Assert.False(PlainTextPaste.TryPaste(clipboard, paste));
        Assert.Same(richWithoutText, clipboard.Contents);

        Assert.Empty(clipboard.Writes);
        Assert.Equal(0, paste.SendCount);
    }

    [Fact]
    public void A_failed_clipboard_read_or_write_does_not_send_a_paste()
    {
        var readFailure = new FakeClipboard
        {
            Contents = Rich("Hello"),
            ReadError = new InvalidOperationException("Couldn't open the clipboard.")
        };
        var readPaste = new FakePasteKeystroke();
        Assert.Throws<InvalidOperationException>(() => PlainTextPaste.TryPaste(readFailure, readPaste));
        Assert.Empty(readFailure.Writes);
        Assert.Equal(0, readPaste.SendCount);
        Assert.Contains(ClipboardFormat.Rtf, readFailure.Contents.Formats);

        var writeFailure = new FakeClipboard
        {
            Contents = Rich("Hello"),
            WriteError = new InvalidOperationException("Couldn't open the clipboard.")
        };
        var writePaste = new FakePasteKeystroke();
        Assert.Throws<InvalidOperationException>(() => PlainTextPaste.TryPaste(writeFailure, writePaste));
        Assert.Empty(writeFailure.Writes);
        Assert.Equal(0, writePaste.SendCount);
        Assert.Contains(ClipboardFormat.Html, writeFailure.Contents.Formats);
    }

    [Fact]
    public void Tray_command_pastes_only_while_the_module_is_enabled()
    {
        var clipboard = new FakeClipboard { Contents = Rich("Hello") };
        var paste = new FakePasteKeystroke();
        var commands = new PastePlainTextCommands(clipboard, paste);
        using var module = new PastePlainTextModule(commands);
        var (settings, _) = SettingsFactory.Create();
        var log = new ListModuleLog();
        var context = new ModuleContext(PastePlainTextModule.ModuleId, settings, log, "memory://paste-plain-text");

        Assert.False(commands.IsAvailable);
        commands.Paste();
        Assert.Empty(clipboard.Writes);
        Assert.Equal(0, paste.SendCount);

        module.Enable(context);

        Assert.True(commands.IsAvailable);
        Assert.True(module.IsActive);
        Assert.Contains(log.Infos, entry => entry.Message.Contains("tray menu", StringComparison.Ordinal));
        commands.Paste();
        Assert.Equal(new[] { "Hello" }, clipboard.Writes);
        Assert.Equal(ClipboardFormat.UnicodeText, Assert.Single(clipboard.Contents.Formats));
        Assert.Equal(1, paste.SendCount);

        module.Disable();

        Assert.False(commands.IsAvailable);
        Assert.False(module.IsActive);
        clipboard.Contents = Rich("Again");
        commands.Paste();
        Assert.Equal(new[] { "Hello" }, clipboard.Writes);
        Assert.Equal(1, paste.SendCount);
        Assert.Contains(ClipboardFormat.Rtf, clipboard.Contents.Formats);
    }

    private static ClipboardContents Rich(string text)
        => new(
            text,
            new[] { ClipboardFormat.UnicodeText, ClipboardFormat.Rtf, ClipboardFormat.Html });

    private sealed class FakeClipboard : IClipboard
    {
        public ClipboardContents Contents { get; set; } = ClipboardContents.Empty;

        public List<string> Writes { get; } = new();

        public Exception? ReadError { get; set; }

        public Exception? WriteError { get; set; }

        public ClipboardContents Read()
        {
            if (ReadError is not null)
            {
                throw ReadError;
            }

            return Contents;
        }

        public void WriteUnicodeText(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            if (WriteError is not null)
            {
                throw WriteError;
            }

            Writes.Add(text);
            Contents = ClipboardContents.UnicodeOnly(text);
        }
    }

    private sealed class FakePasteKeystroke : IPasteKeystroke
    {
        public int SendCount { get; private set; }

        public void SendPaste() => SendCount++;
    }
}
