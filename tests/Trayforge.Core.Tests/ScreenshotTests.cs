using Trayforge.Core.Modules;
using Trayforge.Core.Tests.Support;
using Trayforge.Modules.Screenshot;

namespace Trayforge.Core.Tests;

public class ScreenshotTests
{
    [Fact]
    public void Factory_metadata_matches_the_module()
    {
        using var temp = new TempDirectory();
        var capture = CreateCapture(temp.Path, new FakeRegionPicker(), new FakeScreenCapture(), new FakeBitmapWriter());
        var commands = new ScreenshotCommands(capture);
        var factory = new ScreenshotModuleFactory(commands);

        using var module = factory.Create();

        Assert.Equal(ScreenshotModule.ModuleId, factory.Id);
        Assert.Equal("screenshot", module.Id);
        Assert.Equal(factory.Name, module.Name);
        Assert.Equal(factory.Description, module.Description);
        Assert.Equal("Screenshot", factory.SettingsSection.Title);
        Assert.Empty(factory.SettingsSection.Fields);
        Assert.Empty(factory.SettingsSection.Actions);
    }

    [Fact]
    public void File_name_uses_the_local_timestamp()
    {
        var stamp = new DateTime(2026, 12, 21, 9, 20, 15);

        Assert.Equal("Screenshot 2026-12-21 092015.png", ScreenshotFileName.Create(stamp));
    }

    [Fact]
    public void Output_directory_is_Trayforge_under_Pictures()
    {
        var pictures = Path.Combine("C:", "Users", "ada", "Pictures");

        Assert.Equal(
            Path.Combine(pictures, "Trayforge"),
            ScreenshotPaths.OutputDirectory(pictures));
    }

    [Theory]
    [InlineData(10, 20, 40, 50, 10, 20, 30, 30)]
    [InlineData(40, 50, 10, 20, 10, 20, 30, 30)]
    [InlineData(-20, -10, 5, 8, -20, -10, 25, 18)]
    public void Drag_normalizes_to_a_positive_rectangle(
        int startX,
        int startY,
        int endX,
        int endY,
        int left,
        int top,
        int width,
        int height)
    {
        Assert.True(ScreenshotRegion.TryFromDrag(startX, startY, endX, endY, out var region));
        Assert.Equal(new ScreenRect(left, top, width, height), region);
    }

    [Theory]
    [InlineData(10, 20, 10, 40)]
    [InlineData(10, 20, 40, 20)]
    [InlineData(10, 20, 10, 20)]
    public void A_drag_with_no_area_is_rejected(int startX, int startY, int endX, int endY)
    {
        Assert.False(ScreenshotRegion.TryFromDrag(startX, startY, endX, endY, out var region));
        Assert.Equal(default, region);
    }

    [Fact]
    public void Full_screen_capture_writes_the_named_png_under_the_output_directory()
    {
        using var temp = new TempDirectory();
        var writer = new FakeBitmapWriter();
        var captureDevice = new FakeScreenCapture();
        var bounds = new FakeScreenBounds { VirtualScreen = new ScreenRect(-1920, 0, 3840, 1080) };
        var stamp = new DateTime(2026, 12, 21, 9, 20, 15);
        var annotator = new FakeAnnotator();
        var capture = new ScreenshotCapture(
            bounds,
            captureDevice,
            new FakeRegionPicker(),
            writer,
            annotator,
            new FakeImageClipboard(),
            temp.Path,
            () => stamp);

        var path = capture.CaptureFullScreen();

        Assert.Equal(Path.Combine(temp.Path, "Screenshot 2026-12-21 092015.png"), path);
        Assert.Equal(new ScreenRect(-1920, 0, 3840, 1080), captureDevice.LastRegion);
        Assert.Equal(1, captureDevice.CaptureCount);
        var written = Assert.Single(writer.Writes);
        Assert.Equal(path, written.Path);
        Assert.Equal(2, written.Bitmap.Width);
        Assert.Equal(2, written.Bitmap.Height);
        Assert.Equal(1, annotator.OpenCount);
        Assert.Equal(path, annotator.LastSession?.Path);
    }

    [Fact]
    public void A_cancelled_region_writes_nothing()
    {
        using var temp = new TempDirectory();
        var writer = new FakeBitmapWriter();
        var captureDevice = new FakeScreenCapture();
        var picker = new FakeRegionPicker { Cancel = true };
        var annotator = new FakeAnnotator();
        var capture = CreateCapture(temp.Path, picker, captureDevice, writer, annotator);

        Assert.Null(capture.CaptureRegion());
        Assert.Equal(1, picker.PickCount);
        Assert.Equal(0, captureDevice.CaptureCount);
        Assert.Empty(writer.Writes);
        Assert.Empty(Directory.GetFiles(temp.Path));
        Assert.Equal(0, annotator.OpenCount);
    }

    [Fact]
    public void A_region_with_no_area_writes_nothing()
    {
        using var temp = new TempDirectory();
        var writer = new FakeBitmapWriter();
        var captureDevice = new FakeScreenCapture();
        var picker = new FakeRegionPicker { Region = new ScreenRect(4, 5, 0, 12) };
        var annotator = new FakeAnnotator();
        var capture = CreateCapture(temp.Path, picker, captureDevice, writer, annotator);

        Assert.Null(capture.CaptureRegion());
        Assert.Equal(0, captureDevice.CaptureCount);
        Assert.Empty(writer.Writes);
        Assert.Empty(Directory.GetFiles(temp.Path));
        Assert.Equal(0, annotator.OpenCount);
    }

    [Fact]
    public void A_dragged_region_is_captured_and_written()
    {
        using var temp = new TempDirectory();
        var writer = new FakeBitmapWriter();
        var captureDevice = new FakeScreenCapture();
        var picker = new FakeRegionPicker { Region = new ScreenRect(12, 34, 56, 78) };
        var stamp = new DateTime(2026, 12, 21, 9, 20, 15);
        var annotator = new FakeAnnotator();
        var capture = new ScreenshotCapture(
            new FakeScreenBounds(),
            captureDevice,
            picker,
            writer,
            annotator,
            new FakeImageClipboard(),
            temp.Path,
            () => stamp);

        var path = capture.CaptureRegion();

        Assert.Equal(Path.Combine(temp.Path, "Screenshot 2026-12-21 092015.png"), path);
        Assert.Equal(new ScreenRect(12, 34, 56, 78), captureDevice.LastRegion);
        Assert.Equal(path, Assert.Single(writer.Writes).Path);
        Assert.Equal(1, annotator.OpenCount);
    }

    [Fact]
    public void A_second_capture_in_the_same_second_gets_a_suffix()
    {
        using var temp = new TempDirectory();
        var stamp = new DateTime(2026, 12, 21, 9, 20, 15);
        File.WriteAllBytes(Path.Combine(temp.Path, "Screenshot 2026-12-21 092015.png"), [1]);
        var writer = new FakeBitmapWriter();
        var capture = new ScreenshotCapture(
            new FakeScreenBounds { VirtualScreen = new ScreenRect(0, 0, 100, 80) },
            new FakeScreenCapture(),
            new FakeRegionPicker(),
            writer,
            new FakeAnnotator(),
            new FakeImageClipboard(),
            temp.Path,
            () => stamp);

        var path = capture.CaptureFullScreen();

        Assert.Equal(Path.Combine(temp.Path, "Screenshot 2026-12-21 092015-2.png"), path);
        Assert.Equal(path, Assert.Single(writer.Writes).Path);
    }

    [Fact]
    public void Tray_commands_run_only_while_the_module_is_enabled()
    {
        using var fixture = new Fixture();

        Assert.False(fixture.Commands.IsAvailable);
        Assert.Null(fixture.Commands.CaptureFullScreen());
        Assert.Null(fixture.Commands.CaptureRegion());
        Assert.Empty(fixture.Writer.Writes);
        Assert.Equal(0, fixture.CaptureDevice.CaptureCount);
        Assert.Equal(0, fixture.Picker.PickCount);
        Assert.Equal(0, fixture.Annotator.OpenCount);

        fixture.Enable();

        Assert.True(fixture.Commands.IsAvailable);
        Assert.True(fixture.Module.IsActive);
        Assert.Contains(fixture.Log.Infos, entry => entry.Message.Contains("tray menu", StringComparison.Ordinal));

        var fullPath = fixture.Commands.CaptureFullScreen();
        Assert.Equal(Path.Combine(fixture.Temp.Path, "Screenshot 2026-12-21 092015.png"), fullPath);
        Assert.Equal(fixture.Bounds.VirtualScreen, fixture.CaptureDevice.LastRegion);
        Assert.Equal(1, fixture.Annotator.OpenCount);

        fixture.Picker.Cancel = true;
        Assert.Null(fixture.Commands.CaptureRegion());
        Assert.Single(fixture.Writer.Writes);
        Assert.Equal(1, fixture.Annotator.OpenCount);

        fixture.Picker.Cancel = false;
        fixture.Picker.Region = new ScreenRect(1, 2, 3, 4);
        fixture.Clock.Now = new DateTime(2026, 12, 21, 9, 20, 16);
        var regionPath = fixture.Commands.CaptureRegion();
        Assert.Equal(Path.Combine(fixture.Temp.Path, "Screenshot 2026-12-21 092016.png"), regionPath);
        Assert.Equal(new ScreenRect(1, 2, 3, 4), fixture.CaptureDevice.LastRegion);
        Assert.Equal(2, fixture.Annotator.OpenCount);

        fixture.Module.Disable();

        Assert.False(fixture.Commands.IsAvailable);
        Assert.Null(fixture.Commands.CaptureFullScreen());
        Assert.Null(fixture.Commands.CaptureRegion());
        Assert.Equal(2, fixture.Writer.Writes.Count);
        Assert.Equal(2, fixture.Annotator.OpenCount);
    }

    [Fact]
    public void Png_writer_writes_a_png_signature_and_ihdr_size()
    {
        using var temp = new TempDirectory();
        var pixels = new byte[2 * 1 * 4];
        pixels[0] = 10;
        pixels[1] = 20;
        pixels[2] = 30;
        pixels[3] = 255;
        pixels[4] = 40;
        pixels[5] = 50;
        pixels[6] = 60;
        pixels[7] = 255;
        var bitmap = new CapturedBitmap(2, 1, pixels);
        var path = Path.Combine(temp.Path, "sample.png");

        new PngBitmapWriter().WritePng(path, bitmap);

        var bytes = File.ReadAllBytes(path);
        Assert.True(bytes.Length > 24);
        Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, bytes[..8]);
        Assert.Equal("IHDR"u8.ToArray(), bytes[12..16]);
        Assert.Equal(2, ReadBigEndianInt32(bytes, 16));
        Assert.Equal(1, ReadBigEndianInt32(bytes, 20));
    }

    private static ScreenshotCapture CreateCapture(
        string directory,
        FakeRegionPicker picker,
        FakeScreenCapture capture,
        FakeBitmapWriter writer,
        FakeAnnotator? annotator = null)
        => new(
            new FakeScreenBounds(),
            capture,
            picker,
            writer,
            annotator ?? new FakeAnnotator(),
            new FakeImageClipboard(),
            directory,
            () => new DateTime(2026, 12, 21, 9, 20, 15));

    private static int ReadBigEndianInt32(byte[] bytes, int offset)
        => (bytes[offset] << 24) | (bytes[offset + 1] << 16) | (bytes[offset + 2] << 8) | bytes[offset + 3];

    private sealed class Fixture : IDisposable
    {
        private readonly ISettingsReader _settings;

        public Fixture()
        {
            Temp = new TempDirectory();
            Bounds = new FakeScreenBounds { VirtualScreen = new ScreenRect(0, 0, 800, 600) };
            CaptureDevice = new FakeScreenCapture();
            Picker = new FakeRegionPicker { Region = new ScreenRect(8, 9, 10, 11) };
            Writer = new FakeBitmapWriter();
            Annotator = new FakeAnnotator();
            Clock = new FakeClock { Now = new DateTime(2026, 12, 21, 9, 20, 15) };
            Capture = new ScreenshotCapture(
                Bounds,
                CaptureDevice,
                Picker,
                Writer,
                Annotator,
                new FakeImageClipboard(),
                Temp.Path,
                () => Clock.Now);
            Commands = new ScreenshotCommands(Capture);
            Log = new ListModuleLog();
            (_settings, _) = SettingsFactory.Create();
            Module = new ScreenshotModule(Commands);
        }

        public TempDirectory Temp { get; }

        public FakeScreenBounds Bounds { get; }

        public FakeScreenCapture CaptureDevice { get; }

        public FakeRegionPicker Picker { get; }

        public FakeBitmapWriter Writer { get; }

        public FakeAnnotator Annotator { get; }

        public FakeClock Clock { get; }

        public ScreenshotCapture Capture { get; }

        public ScreenshotCommands Commands { get; }

        public ListModuleLog Log { get; }

        public ScreenshotModule Module { get; }

        public void Enable()
            => Module.Enable(new ModuleContext(ScreenshotModule.ModuleId, _settings, Log, Temp.Path));

        public void Dispose()
        {
            Module.Dispose();
            Temp.Dispose();
        }
    }

    private sealed class FakeClock
    {
        public DateTime Now { get; set; }
    }

    private sealed class FakeScreenBounds : IScreenBounds
    {
        public ScreenRect VirtualScreen { get; set; } = new(0, 0, 1920, 1080);

        public ScreenRect GetVirtualScreen() => VirtualScreen;
    }

    private sealed class FakeScreenCapture : IScreenCapture
    {
        public ScreenRect LastRegion { get; private set; }

        public int CaptureCount { get; private set; }

        public CapturedBitmap Capture(ScreenRect region)
        {
            LastRegion = region;
            CaptureCount++;
            return new CapturedBitmap(2, 2, new byte[2 * 2 * 4]);
        }
    }

    private sealed class FakeRegionPicker : IRegionPicker
    {
        public ScreenRect Region { get; set; } = new(0, 0, 10, 10);

        public bool Cancel { get; set; }

        public int PickCount { get; private set; }

        public bool TryPick(out ScreenRect region)
        {
            PickCount++;
            region = Region;
            return !Cancel;
        }
    }

    private sealed class FakeBitmapWriter : IBitmapWriter
    {
        public List<(string Path, CapturedBitmap Bitmap)> Writes { get; } = new();

        public void WritePng(string path, CapturedBitmap bitmap)
        {
            ArgumentNullException.ThrowIfNull(path);
            ArgumentNullException.ThrowIfNull(bitmap);
            Writes.Add((path, bitmap));
        }
    }

    private sealed class FakeAnnotator : IAnnotator
    {
        public int OpenCount { get; private set; }

        public AnnotationSession? LastSession { get; private set; }

        public Action<AnnotationSession>? OnOpen { get; set; }

        public void Open(AnnotationSession session)
        {
            ArgumentNullException.ThrowIfNull(session);
            OpenCount++;
            LastSession = session;
            OnOpen?.Invoke(session);
        }
    }

    private sealed class FakeImageClipboard : IImageClipboard
    {
        public List<CapturedBitmap> Writes { get; } = new();

        public void WriteBitmap(CapturedBitmap bitmap)
        {
            ArgumentNullException.ThrowIfNull(bitmap);
            Writes.Add(bitmap);
        }
    }
}
