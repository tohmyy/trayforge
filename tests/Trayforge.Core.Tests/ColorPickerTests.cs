using System.Text.Json;
using Trayforge.Core.Modules;
using Trayforge.Core.Tests.Support;
using Trayforge.Modules.ColorPicker;

namespace Trayforge.Core.Tests;

public class ColorPickerTests
{
    [Fact]
    public void Factory_metadata_matches_the_module()
    {
        using var temp = new TempDirectory();
        var clipboard = new FakeClipboard();
        var store = ColorPickerStore.Load(temp.Path, clipboard);
        var commands = new ColorPickerCommands(new FakeEyedropper(), new FakePixelReader(), clipboard, store);
        var factory = new ColorPickerModuleFactory(commands, store);

        using var module = factory.Create();

        Assert.Equal(ColorPickerModule.ModuleId, factory.Id);
        Assert.Equal("color-picker", module.Id);
        Assert.Equal(factory.Name, module.Name);
        Assert.Equal(factory.Description, module.Description);
        Assert.Equal("Colors", factory.SettingsSection.Title);
        Assert.Empty(factory.SettingsSection.Fields);
        Assert.Empty(factory.SettingsSection.Actions);
    }

    [Theory]
    [InlineData(0, 0, 0, "#000000")]
    [InlineData(255, 255, 255, "#FFFFFF")]
    [InlineData(128, 128, 128, "#808080")]
    [InlineData(196, 85, 26, "#C4551A")]
    [InlineData(1, 2, 3, "#010203")]
    [InlineData(15, 16, 17, "#0F1011")]
    public void Hex_formatting_uses_uppercase_rrggbb(byte red, byte green, byte blue, string expected)
    {
        Assert.Equal(expected, ColorHex.Format(new ScreenColor(red, green, blue)));
    }

    [Theory]
    [InlineData("#C4551A", 196, 85, 26)]
    [InlineData("c4551a", 196, 85, 26)]
    [InlineData("  #000000  ", 0, 0, 0)]
    [InlineData("#ffffff", 255, 255, 255)]
    public void Hex_parsing_accepts_optional_hash_and_ignores_case(string text, byte red, byte green, byte blue)
    {
        Assert.True(ColorHex.TryParse(text, out var color));
        Assert.Equal(new ScreenColor(red, green, blue), color);
        Assert.True(ColorHex.TryNormalize(text, out var hex));
        Assert.Equal(ColorHex.Format(color), hex);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("#FFF")]
    [InlineData("#GG0000")]
    [InlineData("not-a-color")]
    [InlineData("#C4551A00")]
    public void Hex_parsing_rejects_values_that_are_not_six_digits(string? text)
    {
        Assert.False(ColorHex.TryParse(text, out _));
        Assert.False(ColorHex.TryNormalize(text, out var hex));
        Assert.Equal(string.Empty, hex);
    }

    [Fact]
    public void A_cancelled_pick_does_not_read_the_screen()
    {
        var eyedropper = new FakeEyedropper { Cancel = true };
        var reader = new FakePixelReader { Color = new ScreenColor(196, 85, 26) };

        Assert.Null(ColorPick.Sample(eyedropper, reader));
        Assert.Equal(1, eyedropper.PickCount);
        Assert.Equal(0, reader.ReadCount);
    }

    [Fact]
    public void A_pick_reads_the_chosen_pixel()
    {
        var eyedropper = new FakeEyedropper { X = 12, Y = 34 };
        var reader = new FakePixelReader { Color = new ScreenColor(196, 85, 26) };

        var color = ColorPick.Sample(eyedropper, reader);

        Assert.Equal(new ScreenColor(196, 85, 26), color);
        Assert.Equal(12, reader.LastX);
        Assert.Equal(34, reader.LastY);
        Assert.Equal(1, reader.ReadCount);
    }

    [Fact]
    public void Remember_keeps_newest_first_and_drops_the_oldest_past_the_bound()
    {
        using var temp = new TempDirectory();
        var store = ColorPickerStore.Load(temp.Path, new FakeClipboard());

        for (var index = 0; index < ColorPickerStore.MaxColors + 2; index++)
        {
            store.Remember(ColorHex.Format(new ScreenColor((byte)index, 0, 0)));
        }

        Assert.Equal(ColorPickerStore.MaxColors, store.Colors.Count);
        Assert.Equal("#090000", store.Colors[0]);
        Assert.Equal("#020000", store.Colors[^1]);
        Assert.DoesNotContain("#000000", store.Colors);
        Assert.DoesNotContain("#010000", store.Colors);

        var loaded = ColorPickerStore.Load(temp.Path, new FakeClipboard());
        Assert.Equal(store.Colors, loaded.Colors);
        Assert.Empty(Directory.GetFiles(temp.Path, "*.tmp"));

        var path = Path.Combine(temp.Path, ColorPickerStore.FileName);
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        Assert.Equal(1, document.RootElement.GetProperty("version").GetInt32());
        Assert.Equal(ColorPickerStore.MaxColors, document.RootElement.GetProperty("colors").GetArrayLength());
    }

    [Fact]
    public void Remember_moves_a_repeated_color_to_the_front()
    {
        using var temp = new TempDirectory();
        var store = ColorPickerStore.Load(temp.Path, new FakeClipboard());
        store.Remember("#112233");
        store.Remember("#AABBCC");
        store.Remember("112233");

        Assert.Equal(new[] { "#112233", "#AABBCC" }, store.Colors);
        Assert.Equal(new[] { "#112233", "#AABBCC" }, ColorPickerStore.Load(temp.Path, new FakeClipboard()).Colors);
    }

    [Fact]
    public void Copy_writes_the_hex_and_moves_that_color_to_the_front()
    {
        using var temp = new TempDirectory();
        var clipboard = new FakeClipboard();
        var store = ColorPickerStore.Load(temp.Path, clipboard);
        store.Remember("#112233");
        store.Remember("#AABBCC");

        Assert.True(store.Copy("#112233"));
        Assert.Equal(new[] { "#112233" }, clipboard.Writes);
        Assert.Equal(new[] { "#112233", "#AABBCC" }, store.Colors);
        Assert.False(store.Copy("#FFFFFF"));
        Assert.Equal(new[] { "#112233" }, clipboard.Writes);
    }

    [Fact]
    public void Load_skips_invalid_entries_and_quarantines_a_file_that_is_not_json()
    {
        using var temp = new TempDirectory();
        var path = Path.Combine(temp.Path, ColorPickerStore.FileName);
        File.WriteAllText(path, """{"version":1,"colors":["#112233","nope","#112233","aabbcc"]}""");

        var store = ColorPickerStore.Load(temp.Path, new FakeClipboard());
        Assert.Equal(new[] { "#112233", "#AABBCC" }, store.Colors);
        Assert.Null(store.LoadProblem);

        File.WriteAllText(path, "not json");
        store.Reload();
        Assert.Empty(store.Colors);
        Assert.Equal("Couldn't read recent colors. The file was kept aside and the list is empty.", store.LoadProblem);
        Assert.True(File.Exists(Path.Combine(temp.Path, ColorPickerStore.UnreadableFileName)));
    }

    [Fact]
    public void Tray_command_picks_only_while_the_module_is_enabled()
    {
        using var fixture = new Fixture();

        Assert.False(fixture.Commands.IsAvailable);
        Assert.Null(fixture.Commands.Pick());
        Assert.Empty(fixture.Clipboard.Writes);
        Assert.Equal(0, fixture.Eyedropper.PickCount);

        fixture.Enable();

        Assert.True(fixture.Commands.IsAvailable);
        Assert.True(fixture.Module.IsActive);
        Assert.Contains(fixture.Log.Infos, entry => entry.Message.Contains("tray menu", StringComparison.Ordinal));

        fixture.Eyedropper.X = 8;
        fixture.Eyedropper.Y = 9;
        fixture.Reader.Color = new ScreenColor(196, 85, 26);
        Assert.Equal("#C4551A", fixture.Commands.Pick());
        Assert.Equal(new[] { "#C4551A" }, fixture.Clipboard.Writes);
        Assert.Equal(new[] { "#C4551A" }, fixture.Store.Colors);
        Assert.Equal(8, fixture.Reader.LastX);
        Assert.Equal(9, fixture.Reader.LastY);

        fixture.Eyedropper.Cancel = true;
        Assert.Null(fixture.Commands.Pick());
        Assert.Equal(new[] { "#C4551A" }, fixture.Clipboard.Writes);
        Assert.Equal(1, fixture.Reader.ReadCount);

        fixture.Module.Disable();

        Assert.False(fixture.Commands.IsAvailable);
        fixture.Eyedropper.Cancel = false;
        fixture.Reader.Color = new ScreenColor(0, 0, 0);
        Assert.Null(fixture.Commands.Pick());
        Assert.Equal(new[] { "#C4551A" }, fixture.Clipboard.Writes);
        Assert.Equal(new[] { "#C4551A" }, ColorPickerStore.Load(fixture.Temp.Path, fixture.Clipboard).Colors);
    }

    [Fact]
    public void Copy_again_works_from_the_saved_list_after_the_module_is_off()
    {
        using var fixture = new Fixture();
        fixture.Enable();
        fixture.Reader.Color = new ScreenColor(0, 0, 0);
        fixture.Commands.Pick();
        fixture.Reader.Color = new ScreenColor(255, 255, 255);
        fixture.Commands.Pick();
        fixture.Module.Disable();

        Assert.True(fixture.Store.Copy("#000000"));
        Assert.Equal("#000000", fixture.Clipboard.Writes[^1]);
        Assert.Equal(new[] { "#000000", "#FFFFFF" }, fixture.Store.Colors);
    }

    [Fact]
    public void A_new_store_copies_hex_until_another_format_is_chosen()
    {
        using var temp = new TempDirectory();
        var store = ColorPickerStore.Load(temp.Path, new FakeClipboard());

        Assert.Equal(ColorFormat.Hex, store.Format);
        Assert.False(File.Exists(Path.Combine(temp.Path, ColorPickerStore.FileName)));
    }

    [Fact]
    public void SetFormat_is_remembered_across_reload_and_does_not_rewrite_the_same_choice()
    {
        using var temp = new TempDirectory();
        var store = ColorPickerStore.Load(temp.Path, new FakeClipboard());
        store.Remember("#C4551A");

        store.SetFormat(ColorFormat.Rgb);
        Assert.Equal(ColorFormat.Rgb, store.Format);

        var path = Path.Combine(temp.Path, ColorPickerStore.FileName);
        var written = File.ReadAllText(path);
        store.SetFormat(ColorFormat.Rgb);
        Assert.Equal(written, File.ReadAllText(path));

        var loaded = ColorPickerStore.Load(temp.Path, new FakeClipboard());
        Assert.Equal(ColorFormat.Rgb, loaded.Format);
        Assert.Equal(new[] { "#C4551A" }, loaded.Colors);

        using var document = JsonDocument.Parse(File.ReadAllText(path));
        Assert.Equal("rgb", document.RootElement.GetProperty("format").GetString());
        Assert.Equal("#C4551A", document.RootElement.GetProperty("colors")[0].GetString());
    }

    [Fact]
    public void Remember_keeps_the_last_format_and_an_older_file_without_a_format_uses_hex()
    {
        using var temp = new TempDirectory();
        var path = Path.Combine(temp.Path, ColorPickerStore.FileName);
        File.WriteAllText(path, """{"version":1,"colors":["#112233"]}""");

        var store = ColorPickerStore.Load(temp.Path, new FakeClipboard());
        Assert.Equal(ColorFormat.Hex, store.Format);
        Assert.Equal(new[] { "#112233" }, store.Colors);

        store.SetFormat(ColorFormat.Hsl);
        store.Remember("#AABBCC");

        var loaded = ColorPickerStore.Load(temp.Path, new FakeClipboard());
        Assert.Equal(ColorFormat.Hsl, loaded.Format);
        Assert.Equal(new[] { "#AABBCC", "#112233" }, loaded.Colors);
    }

    [Fact]
    public void An_unknown_saved_format_falls_back_to_hex()
    {
        using var temp = new TempDirectory();
        var path = Path.Combine(temp.Path, ColorPickerStore.FileName);
        File.WriteAllText(path, """{"version":1,"format":"cmyk","colors":["#808080"]}""");

        var store = ColorPickerStore.Load(temp.Path, new FakeClipboard());
        Assert.Equal(ColorFormat.Hex, store.Format);
        Assert.Equal(new[] { "#808080" }, store.Colors);
    }

    [Fact]
    public void Copy_writes_the_remembered_format()
    {
        using var temp = new TempDirectory();
        var clipboard = new FakeClipboard();
        var store = ColorPickerStore.Load(temp.Path, clipboard);
        store.Remember("#000000");
        store.Remember("#FFFFFF");
        store.Remember("#808080");
        store.SetFormat(ColorFormat.Rgb);

        Assert.True(store.Copy("#000000"));
        Assert.Equal("rgb(0, 0, 0)", clipboard.Writes[^1]);
        Assert.Equal(new[] { "#000000", "#808080", "#FFFFFF" }, store.Colors);

        store.SetFormat(ColorFormat.Hsl);
        Assert.True(store.Copy("#FFFFFF"));
        Assert.Equal("hsl(0, 0%, 100%)", clipboard.Writes[^1]);
        Assert.True(store.Copy("#808080"));
        Assert.Equal("hsl(0, 0%, 50%)", clipboard.Writes[^1]);
        Assert.Equal(new[] { "#808080", "#FFFFFF", "#000000" }, store.Colors);
    }

    [Fact]
    public void Pick_copies_the_remembered_format_and_still_stores_hex()
    {
        using var fixture = new Fixture();
        fixture.Enable();
        fixture.Store.SetFormat(ColorFormat.Rgb);
        fixture.Reader.Color = new ScreenColor(196, 85, 26);

        Assert.Equal("rgb(196, 85, 26)", fixture.Commands.Pick());
        Assert.Equal(new[] { "rgb(196, 85, 26)" }, fixture.Clipboard.Writes);
        Assert.Equal(new[] { "#C4551A" }, fixture.Store.Colors);

        fixture.Store.SetFormat(ColorFormat.Hsl);
        fixture.Reader.Color = new ScreenColor(128, 128, 128);
        Assert.Equal("hsl(0, 0%, 50%)", fixture.Commands.Pick());
        Assert.Equal("hsl(0, 0%, 50%)", fixture.Clipboard.Writes[^1]);
        Assert.Equal(new[] { "#808080", "#C4551A" }, fixture.Store.Colors);
    }

    [Fact]
    public void SetFormat_rejects_a_value_that_is_not_hex_rgb_or_hsl()
    {
        using var temp = new TempDirectory();
        var store = ColorPickerStore.Load(temp.Path, new FakeClipboard());

        Assert.Throws<ArgumentOutOfRangeException>(() => store.SetFormat((ColorFormat)9));
        Assert.Equal(ColorFormat.Hex, store.Format);
    }

    private sealed class Fixture : IDisposable
    {
        private readonly ISettingsReader _settings;

        public Fixture()
        {
            Temp = new TempDirectory();
            Clipboard = new FakeClipboard();
            Eyedropper = new FakeEyedropper();
            Reader = new FakePixelReader();
            Store = ColorPickerStore.Load(Temp.Path, Clipboard);
            Commands = new ColorPickerCommands(Eyedropper, Reader, Clipboard, Store);
            Log = new ListModuleLog();
            (_settings, _) = SettingsFactory.Create();
            Module = new ColorPickerModule(Commands, Store);
        }

        public TempDirectory Temp { get; }

        public FakeClipboard Clipboard { get; }

        public FakeEyedropper Eyedropper { get; }

        public FakePixelReader Reader { get; }

        public ColorPickerStore Store { get; }

        public ColorPickerCommands Commands { get; }

        public ListModuleLog Log { get; }

        public ColorPickerModule Module { get; }

        public void Enable()
            => Module.Enable(new ModuleContext(ColorPickerModule.ModuleId, _settings, Log, Temp.Path));

        public void Dispose()
        {
            Module.Dispose();
            Temp.Dispose();
        }
    }

    private sealed class FakeClipboard : IClipboard
    {
        public List<string> Writes { get; } = new();

        public Exception? WriteError { get; set; }

        public void WriteText(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            if (WriteError is not null)
            {
                throw WriteError;
            }

            Writes.Add(text);
        }
    }

    private sealed class FakeEyedropper : IEyedropper
    {
        public int X { get; set; }

        public int Y { get; set; }

        public bool Cancel { get; set; }

        public int PickCount { get; private set; }

        public bool TryPick(out int x, out int y)
        {
            PickCount++;
            x = X;
            y = Y;
            return !Cancel;
        }
    }

    private sealed class FakePixelReader : IScreenPixelReader
    {
        public ScreenColor Color { get; set; }

        public int LastX { get; private set; }

        public int LastY { get; private set; }

        public int ReadCount { get; private set; }

        public ScreenColor ReadPixel(int x, int y)
        {
            LastX = x;
            LastY = y;
            ReadCount++;
            return Color;
        }
    }
}
