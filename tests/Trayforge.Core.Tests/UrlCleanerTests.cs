using Trayforge.Core.Modules;
using Trayforge.Core.Tests.Support;
using Trayforge.Modules.UrlCleaner;

namespace Trayforge.Core.Tests;

public class UrlCleanerTests
{
    private static readonly string[] TrackingParameters =
    {
        "utm_source",
        "utm_medium",
        "utm_campaign",
        "utm_term",
        "utm_content",
        "gclid",
        "fbclid"
    };

    [Fact]
    public void Factory_metadata_matches_the_module()
    {
        using var temp = new TempDirectory();
        var factory = new UrlCleanerModuleFactory(
            new FakeClipboard(),
            new FakeClipboardChanges(),
            UrlCleanerPreviewStore.Load(temp.Path));

        using var module = factory.Create();

        Assert.Equal(UrlCleanerModule.ModuleId, factory.Id);
        Assert.Equal("url-cleaner", module.Id);
        Assert.Equal(factory.Name, module.Name);
        Assert.Equal(factory.Description, module.Description);
        Assert.Equal("Links", factory.SettingsSection.Title);
        Assert.Empty(factory.SettingsSection.Actions);
        Assert.Equal(2, factory.SettingsSection.Fields.Count);

        var strip = factory.SettingsSection.Fields[0];
        var keep = factory.SettingsSection.Fields[1];
        Assert.Equal(UrlCleanerModule.StripParametersSetting, strip.Key);
        Assert.Equal("Also strip", strip.Label);
        Assert.Equal(SettingKind.Text, strip.Kind);
        Assert.Equal(string.Empty, strip.StringDefault);
        Assert.Contains("utm does not remove utm_source", strip.Description, StringComparison.Ordinal);
        Assert.Equal(UrlCleanerModule.KeepParametersSetting, keep.Key);
        Assert.Equal("Always keep", keep.Label);
        Assert.Equal(SettingKind.Text, keep.Kind);
        Assert.Equal(string.Empty, keep.StringDefault);
        Assert.Contains("built-in list", keep.Description, StringComparison.Ordinal);
    }

    [Fact]
    public void The_built_in_parameter_list_is_the_tracking_set()
    {
        Assert.Equal(TrackingParameters, UrlCleaner.TrackingParameters);
    }

    [Fact]
    public void Each_tracking_parameter_is_removed_and_other_parameters_stay()
    {
        foreach (var name in TrackingParameters)
        {
            var cleaned = UrlCleaner.Clean($"https://example.com/watch?v=1&{name}=abc");
            Assert.Equal("https://example.com/watch?v=1", cleaned);

            var leading = UrlCleaner.Clean($"http://example.com/watch?{name}=abc&v=1");
            Assert.Equal("http://example.com/watch?v=1", leading);

            var cased = UrlCleaner.Clean($"https://example.com/watch?{name.ToUpperInvariant()}=abc&list=PL");
            Assert.Equal("https://example.com/watch?list=PL", cased);
        }

        var all = "HTTPS://Example.COM/watch?utm_source=a&v=1&UTM_MEDIUM=b&utm_campaign=c&list=PL&utm_term=d&Utm_Content=e&gclid=f&fbclid=g&q=a%20b";
        Assert.Equal("HTTPS://Example.COM/watch?v=1&list=PL&q=a%20b", UrlCleaner.Clean(all));

        Assert.Equal(
            "https://example.com/a?q=",
            UrlCleaner.Clean("https://example.com/a?q=&utm_source=x"));
        Assert.Equal(
            "https://example.com/a?id=1",
            UrlCleaner.Clean("https://example.com/a?fbclid&id=1"));
        Assert.Equal(
            "https://example.com/a?a=1&b=2",
            UrlCleaner.Clean("https://example.com/a?a=1&&utm_source=x&b=2"));
        Assert.Equal(
            "https://user:pass@example.com:8443/a",
            UrlCleaner.Clean("https://user:pass@example.com:8443/a?gclid=1&fbclid=2"));

        Assert.Null(UrlCleaner.Clean("https://example.com/watch?v=1&list=PL&q=utm_source"));
        Assert.Null(UrlCleaner.Clean("https://example.com/utm_source?utm_id=1&gclid_debug=2&fbclid_extra=3"));
        Assert.Null(UrlCleaner.Clean("http://example.com/a"));
    }

    [Fact]
    public void The_fragment_is_preserved_and_is_not_searched_for_tracking_parameters()
    {
        Assert.Equal(
            "https://example.com/a?id=7#section",
            UrlCleaner.Clean("https://example.com/a?utm_source=news&id=7#section"));
        Assert.Equal(
            "https://example.com/a#section",
            UrlCleaner.Clean("https://example.com/a?utm_medium=email#section"));
        Assert.Equal(
            "https://example.com/a#",
            UrlCleaner.Clean("https://example.com/a?utm_campaign=spring#"));
        Assert.Equal(
            "https://example.com/a?id=7#utm_source=still-here",
            UrlCleaner.Clean("https://example.com/a?fbclid=abc&id=7#utm_source=still-here"));
        Assert.Equal(
            "https://example.com/a?id=1#foo#bar",
            UrlCleaner.Clean("https://example.com/a?gclid=1&id=1#foo#bar"));
        Assert.Equal(
            "https://example.com/#/route",
            UrlCleaner.Clean("https://example.com/?utm_source=x&utm_medium=y#/route"));
        Assert.Equal(
            "https://example.com/a?id=7#a%20b",
            UrlCleaner.Clean("https://example.com/a?utm_content=a%23b&id=7#a%20b"));

        Assert.Null(UrlCleaner.Clean("https://example.com/app#/path?utm_source=news&id=7"));
        Assert.Null(UrlCleaner.Clean("https://example.com/a#utm_source=news"));
        Assert.Null(UrlCleaner.Clean("https://example.com/a?id=7#section"));
        Assert.Null(UrlCleaner.Clean("https://example.com/a#section"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not a url")]
    [InlineData("see https://example.com/a?utm_source=news")]
    [InlineData("https://example.com/a?utm_source=news and more")]
    [InlineData("ftp://example.com/a?utm_source=news")]
    [InlineData("file:///tmp/a?utm_source=news")]
    [InlineData("mailto:a@example.com?utm_source=news")]
    [InlineData("www.example.com/a?utm_source=news")]
    [InlineData("http://")]
    [InlineData("https://")]
    [InlineData("http:///missing-host?utm_source=news")]
    public void Non_urls_are_left_alone(string? text)
    {
        Assert.Null(UrlCleaner.Clean(text));
    }

    [Fact]
    public void Surrounding_whitespace_does_not_keep_a_tracking_parameter()
    {
        Assert.Equal(
            "https://example.com/a?id=1",
            UrlCleaner.Clean("  https://example.com/a?utm_source=news&id=1\r\n"));
        Assert.Null(UrlCleaner.Clean("  https://example.com/a?id=1  "));
    }

    [Fact]
    public void A_copied_http_or_https_link_is_rewritten_and_other_text_is_left_alone()
    {
        using var fixture = new Fixture();
        fixture.Enable();

        fixture.Clipboard.Text = "https://example.com/a?utm_source=news&id=7#section";
        fixture.Changes.Raise();

        Assert.Equal(new[] { "https://example.com/a?id=7#section" }, fixture.Clipboard.Writes.ToArray());
        Assert.Equal("https://example.com/a?id=7#section", fixture.Clipboard.Text);
        Assert.True(fixture.Module.IsActive);
        Assert.Contains(fixture.Log.Infos, entry => entry.Message.Contains("http and https", StringComparison.Ordinal));

        fixture.Clipboard.Writes.Clear();
        fixture.Clipboard.Text = "notes, not a link";
        fixture.Changes.Raise();
        fixture.Clipboard.Text = "ftp://example.com/a?utm_source=news";
        fixture.Changes.Raise();
        fixture.Clipboard.Text = "https://example.com/a?id=7#section";
        fixture.Changes.Raise();

        Assert.Empty(fixture.Clipboard.Writes);
        Assert.Empty(fixture.Log.Errors);
    }

    [Fact]
    public void Writing_the_cleaned_link_does_not_clean_it_again()
    {
        using var fixture = new Fixture();
        fixture.Enable();
        fixture.Clipboard.RaiseOnWrite = true;

        fixture.Clipboard.Text = "https://example.com/a?gclid=abc&fbclid=def";
        fixture.Changes.Raise();

        Assert.Equal(new[] { "https://example.com/a" }, fixture.Clipboard.Writes.ToArray());
        Assert.Equal("https://example.com/a", fixture.Clipboard.Text);

        fixture.Changes.Raise();
        Assert.Equal(new[] { "https://example.com/a" }, fixture.Clipboard.Writes.ToArray());
    }

    [Fact]
    public void Disable_stops_listening_and_a_later_copy_is_ignored()
    {
        using var fixture = new Fixture();
        fixture.Enable();
        fixture.Clipboard.Text = "https://example.com/a?utm_term=one";
        fixture.Changes.Raise();

        fixture.Module.Disable();
        fixture.Clipboard.Text = "https://example.com/a?utm_term=two";
        fixture.Changes.Raise();

        Assert.Equal(1, fixture.Changes.StopCount);
        Assert.False(fixture.Module.IsActive);
        Assert.Equal(new[] { "https://example.com/a" }, fixture.Clipboard.Writes.ToArray());
        Assert.Equal("https://example.com/a?utm_term=two", fixture.Clipboard.Text);
    }

    [Fact]
    public void A_listener_that_fails_to_start_is_not_left_active()
    {
        var clipboard = new FakeClipboard();
        var changes = new FakeClipboardChanges
        {
            StartError = new InvalidOperationException("Couldn't create the clipboard listener.")
        };
        using var storage = new TempDirectory();
        using var module = new UrlCleanerModule(clipboard, changes, UrlCleanerPreviewStore.Load(storage.Path));
        var (settings, _) = SettingsFactory.Create();
        var context = new ModuleContext(UrlCleanerModule.ModuleId, settings, new ListModuleLog(), "memory://url-cleaner");

        Assert.Throws<InvalidOperationException>(() => module.Enable(context));

        Assert.False(module.IsActive);
        Assert.Equal(1, changes.StopCount);
        clipboard.Text = "https://example.com/a?utm_source=news";
        changes.Raise();
        Assert.Empty(clipboard.Writes);
    }

    [Fact]
    public void A_clipboard_failure_is_logged_and_the_module_stays_on()
    {
        using var fixture = new Fixture();
        fixture.Enable();
        fixture.Clipboard.Text = "https://example.com/a?utm_source=news";
        fixture.Clipboard.ReadError = new InvalidOperationException("Couldn't open the clipboard.");

        fixture.Changes.Raise();

        Assert.Empty(fixture.Clipboard.Writes);
        Assert.True(fixture.Module.IsActive);
        Assert.Contains(fixture.Log.Errors, entry => entry.Message.Contains("copied link", StringComparison.Ordinal));

        fixture.Clipboard.ReadError = null;
        fixture.Clipboard.WriteError = new InvalidOperationException("Couldn't open the clipboard.");
        fixture.Changes.Raise();

        Assert.Empty(fixture.Clipboard.Writes);
        Assert.Equal("https://example.com/a?utm_source=news", fixture.Clipboard.Text);
        Assert.True(fixture.Module.IsActive);
        Assert.Equal(2, fixture.Log.Errors.Count);
    }

    private sealed class Fixture : IDisposable
    {
        private readonly ISettingsReader _settings;
        private readonly TempDirectory _storage = new();

        public Fixture()
        {
            Clipboard = new FakeClipboard();
            Changes = new FakeClipboardChanges();
            Log = new ListModuleLog();
            (_settings, _) = SettingsFactory.Create();
            Module = new UrlCleanerModule(Clipboard, Changes, UrlCleanerPreviewStore.Load(_storage.Path));
            Clipboard.OnWrite = () =>
            {
                if (Clipboard.RaiseOnWrite)
                {
                    Changes.Raise();
                }
            };
        }

        public FakeClipboard Clipboard { get; }

        public FakeClipboardChanges Changes { get; }

        public ListModuleLog Log { get; }

        public UrlCleanerModule Module { get; }

        public void Enable()
            => Module.Enable(new ModuleContext(UrlCleanerModule.ModuleId, _settings, Log, "memory://url-cleaner"));

        public void Dispose()
        {
            Module.Dispose();
            _storage.Dispose();
        }
    }

    private sealed class FakeClipboard : IClipboard
    {
        public string? Text { get; set; }

        public List<string> Writes { get; } = new();

        public Exception? ReadError { get; set; }

        public Exception? WriteError { get; set; }

        public bool RaiseOnWrite { get; set; }

        public Action? OnWrite { get; set; }

        public string? ReadText()
        {
            if (ReadError is not null)
            {
                throw ReadError;
            }

            return Text;
        }

        public void WriteText(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            if (WriteError is not null)
            {
                throw WriteError;
            }

            Writes.Add(text);
            Text = text;
            OnWrite?.Invoke();
        }
    }

    private sealed class FakeClipboardChanges : IClipboardChangeSource
    {
        public int StartCount { get; private set; }

        public int StopCount { get; private set; }

        public Exception? StartError { get; set; }

        public event EventHandler? Changed;

        public void Start()
        {
            StartCount++;
            if (StartError is not null)
            {
                throw StartError;
            }
        }

        public void StopListening() => StopCount++;

        public void Raise() => Changed?.Invoke(this, EventArgs.Empty);
    }
}
