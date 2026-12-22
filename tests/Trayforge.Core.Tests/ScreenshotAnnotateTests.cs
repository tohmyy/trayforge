using Trayforge.Core.Tests.Support;
using Trayforge.Modules.Screenshot;

namespace Trayforge.Core.Tests;

public class ScreenshotAnnotateTests
{
    [Fact]
    public void Pen_records_a_stroke_in_the_document()
    {
        var document = new AnnotationDocument(SolidBitmap(24, 16, 240, 240, 240));
        var points = new[] { new AnnotationPoint(2, 3), new AnnotationPoint(8, 3), new AnnotationPoint(8, 9) };

        Assert.True(document.AddPen(points));

        var mark = Assert.Single(document.Marks);
        Assert.Equal(AnnotationMarkKind.Pen, mark.Kind);
        Assert.Equal(points, mark.Points);
        Assert.Equal(AnnotationColor.Default, mark.Color);
    }

    [Fact]
    public void Arrow_records_start_and_end_in_the_document()
    {
        var document = new AnnotationDocument(SolidBitmap(24, 16, 240, 240, 240));

        Assert.True(document.AddArrow(new AnnotationPoint(1, 2), new AnnotationPoint(18, 12)));

        var mark = Assert.Single(document.Marks);
        Assert.Equal(AnnotationMarkKind.Arrow, mark.Kind);
        Assert.Equal(new[] { new AnnotationPoint(1, 2), new AnnotationPoint(18, 12) }, mark.Points);
    }

    [Fact]
    public void Rectangle_records_both_corners_in_the_document()
    {
        var document = new AnnotationDocument(SolidBitmap(24, 16, 240, 240, 240));

        Assert.True(document.AddRectangle(new AnnotationPoint(20, 14), new AnnotationPoint(4, 3)));

        var mark = Assert.Single(document.Marks);
        Assert.Equal(AnnotationMarkKind.Rectangle, mark.Kind);
        Assert.Equal(new[] { new AnnotationPoint(20, 14), new AnnotationPoint(4, 3) }, mark.Points);
    }

    [Fact]
    public void Text_records_the_label_in_the_document()
    {
        var document = new AnnotationDocument(SolidBitmap(48, 24, 240, 240, 240));

        Assert.True(document.AddText(new AnnotationPoint(3, 4), "Note"));

        var mark = Assert.Single(document.Marks);
        Assert.Equal(AnnotationMarkKind.Text, mark.Kind);
        Assert.Equal(new[] { new AnnotationPoint(3, 4) }, mark.Points);
        Assert.Equal("Note", mark.Text);
    }

    [Fact]
    public void Empty_gestures_do_not_record_a_mark()
    {
        var document = new AnnotationDocument(SolidBitmap(8, 8, 0, 0, 0));

        Assert.False(document.AddPen(Array.Empty<AnnotationPoint>()));
        Assert.False(document.AddArrow(new AnnotationPoint(1, 1), new AnnotationPoint(1, 1)));
        Assert.False(document.AddRectangle(new AnnotationPoint(1, 1), new AnnotationPoint(1, 4)));
        Assert.False(document.AddText(new AnnotationPoint(0, 0), "  "));
        Assert.Empty(document.Marks);
    }

    [Fact]
    public void Renderer_draws_a_pen_stroke_without_changing_the_source()
    {
        var source = SolidBitmap(24, 16, 240, 240, 240);
        var original = source.Pixels.ToArray();
        var document = new AnnotationDocument(source);
        document.AddPen(new[] { new AnnotationPoint(2, 8), new AnnotationPoint(20, 8) });

        var rendered = AnnotationRenderer.Render(document);

        Assert.Equal(original, source.Pixels.ToArray());
        AssertAccent(rendered, 10, 8);
        AssertSolid(rendered, 10, 2, 240, 240, 240);
    }

    [Fact]
    public void Renderer_draws_an_arrow_shaft_and_head()
    {
        var document = new AnnotationDocument(SolidBitmap(32, 24, 240, 240, 240));
        document.AddArrow(new AnnotationPoint(4, 12), new AnnotationPoint(26, 12));

        var rendered = AnnotationRenderer.Render(document);

        AssertAccent(rendered, 14, 12);
        AssertAccent(rendered, 26, 12);
        Assert.True(HasAccentNear(rendered, 20, 8) || HasAccentNear(rendered, 20, 16));
    }

    [Fact]
    public void Renderer_draws_a_rectangle_outline()
    {
        var document = new AnnotationDocument(SolidBitmap(24, 20, 240, 240, 240));
        document.AddRectangle(new AnnotationPoint(4, 3), new AnnotationPoint(18, 15));

        var rendered = AnnotationRenderer.Render(document);

        AssertAccent(rendered, 10, 3);
        AssertAccent(rendered, 18, 9);
        AssertSolid(rendered, 10, 9, 240, 240, 240);
    }

    [Fact]
    public void Renderer_draws_text_glyphs()
    {
        var document = new AnnotationDocument(SolidBitmap(48, 24, 240, 240, 240));
        document.AddText(new AnnotationPoint(2, 2), "A");

        var rendered = AnnotationRenderer.Render(document);

        Assert.True(CountAccent(rendered) > 8);
        AssertSolid(rendered, 40, 20, 240, 240, 240);
    }

    [Fact]
    public void Closing_the_annotator_without_saving_leaves_the_unannotated_png()
    {
        using var temp = new TempDirectory();
        var writer = new PngBitmapWriter();
        var annotator = new FakeAnnotator();
        var captureDevice = new SolidScreenCapture(8, 6, 10, 20, 30);
        var capture = new ScreenshotCapture(
            new FakeScreenBounds(),
            captureDevice,
            new FakeRegionPicker(),
            writer,
            annotator,
            new FakeImageClipboard(),
            temp.Path,
            () => new DateTime(2026, 12, 22, 9, 17, 0));

        var path = capture.CaptureFullScreen();

        Assert.Equal(1, annotator.OpenCount);
        Assert.True(File.Exists(path));
        Assert.False(annotator.LastSession!.Saved);
        var expected = Path.Combine(temp.Path, "expected.png");
        writer.WritePng(expected, captureDevice.Bitmap);
        Assert.Equal(File.ReadAllBytes(expected), File.ReadAllBytes(path));
    }

    [Fact]
    public void Save_writes_the_annotated_image_over_the_capture()
    {
        using var temp = new TempDirectory();
        var writer = new PngBitmapWriter();
        var annotator = new FakeAnnotator
        {
            OnOpen = session =>
            {
                session.Document.AddPen(new[] { new AnnotationPoint(1, 1), new AnnotationPoint(6, 4) });
                session.Save();
            }
        };
        var captureDevice = new SolidScreenCapture(8, 6, 10, 20, 30);
        var capture = new ScreenshotCapture(
            new FakeScreenBounds(),
            captureDevice,
            new FakeRegionPicker(),
            writer,
            annotator,
            new FakeImageClipboard(),
            temp.Path,
            () => new DateTime(2026, 12, 22, 9, 17, 0));

        var path = capture.CaptureFullScreen();

        Assert.True(annotator.LastSession!.Saved);
        var unannotated = Path.Combine(temp.Path, "unannotated.png");
        writer.WritePng(unannotated, captureDevice.Bitmap);
        Assert.NotEqual(File.ReadAllBytes(unannotated), File.ReadAllBytes(path));

        var annotated = Path.Combine(temp.Path, "annotated.png");
        writer.WritePng(annotated, annotator.LastSession.Render());
        Assert.Equal(File.ReadAllBytes(annotated), File.ReadAllBytes(path));
    }

    [Fact]
    public void Copy_puts_the_annotated_image_on_the_clipboard_and_leaves_the_file()
    {
        using var temp = new TempDirectory();
        var writer = new PngBitmapWriter();
        var clipboard = new FakeImageClipboard();
        var annotator = new FakeAnnotator
        {
            OnOpen = session =>
            {
                session.Document.AddRectangle(new AnnotationPoint(1, 1), new AnnotationPoint(6, 4));
                session.Copy();
            }
        };
        var captureDevice = new SolidScreenCapture(8, 6, 10, 20, 30);
        var capture = new ScreenshotCapture(
            new FakeScreenBounds(),
            captureDevice,
            new FakeRegionPicker(),
            writer,
            annotator,
            clipboard,
            temp.Path,
            () => new DateTime(2026, 12, 22, 9, 17, 0));

        var path = capture.CaptureFullScreen();

        Assert.True(annotator.LastSession!.Copied);
        Assert.False(annotator.LastSession.Saved);
        var copied = Assert.Single(clipboard.Writes);
        Assert.Equal(annotator.LastSession.Render().Pixels.ToArray(), copied.Pixels.ToArray());
        var expected = Path.Combine(temp.Path, "expected.png");
        writer.WritePng(expected, captureDevice.Bitmap);
        Assert.Equal(File.ReadAllBytes(expected), File.ReadAllBytes(path));
    }

    private static CapturedBitmap SolidBitmap(int width, int height, byte r, byte g, byte b)
    {
        var pixels = new byte[width * height * 4];
        for (var i = 0; i < pixels.Length; i += 4)
        {
            pixels[i] = b;
            pixels[i + 1] = g;
            pixels[i + 2] = r;
            pixels[i + 3] = 255;
        }

        return new CapturedBitmap(width, height, pixels);
    }

    private static void AssertAccent(CapturedBitmap bitmap, int x, int y)
        => Assert.True(IsAccent(bitmap, x, y), $"Expected accent at ({x},{y}).");

    private static void AssertSolid(CapturedBitmap bitmap, int x, int y, byte r, byte g, byte b)
    {
        var pixel = Read(bitmap, x, y);
        Assert.Equal(b, pixel.B);
        Assert.Equal(g, pixel.G);
        Assert.Equal(r, pixel.R);
    }

    private static bool HasAccentNear(CapturedBitmap bitmap, int x, int y)
    {
        for (var oy = -2; oy <= 2; oy++)
        {
            for (var ox = -2; ox <= 2; ox++)
            {
                var px = x + ox;
                var py = y + oy;
                if ((uint)px < (uint)bitmap.Width && (uint)py < (uint)bitmap.Height && IsAccent(bitmap, px, py))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static int CountAccent(CapturedBitmap bitmap)
    {
        var count = 0;
        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                if (IsAccent(bitmap, x, y))
                {
                    count++;
                }
            }
        }

        return count;
    }

    private static bool IsAccent(CapturedBitmap bitmap, int x, int y)
    {
        var pixel = Read(bitmap, x, y);
        return pixel.R == AnnotationColor.Default.R
            && pixel.G == AnnotationColor.Default.G
            && pixel.B == AnnotationColor.Default.B;
    }

    private static (byte B, byte G, byte R) Read(CapturedBitmap bitmap, int x, int y)
    {
        var i = ((y * bitmap.Width) + x) * 4;
        var pixels = bitmap.Pixels.Span;
        return (pixels[i], pixels[i + 1], pixels[i + 2]);
    }

    private sealed class FakeScreenBounds : IScreenBounds
    {
        public ScreenRect GetVirtualScreen() => new(0, 0, 800, 600);
    }

    private sealed class FakeRegionPicker : IRegionPicker
    {
        public bool TryPick(out ScreenRect region)
        {
            region = new ScreenRect(0, 0, 10, 10);
            return true;
        }
    }

    private sealed class SolidScreenCapture : IScreenCapture
    {
        public SolidScreenCapture(int width, int height, byte r, byte g, byte b)
        {
            Bitmap = SolidBitmap(width, height, r, g, b);
        }

        public CapturedBitmap Bitmap { get; }

        public CapturedBitmap Capture(ScreenRect region) => Bitmap;
    }

    private sealed class FakeAnnotator : IAnnotator
    {
        public int OpenCount { get; private set; }

        public AnnotationSession? LastSession { get; private set; }

        public Action<AnnotationSession>? OnOpen { get; set; }

        public void Open(AnnotationSession session)
        {
            OpenCount++;
            LastSession = session;
            OnOpen?.Invoke(session);
        }
    }

    private sealed class FakeImageClipboard : IImageClipboard
    {
        public List<CapturedBitmap> Writes { get; } = new();

        public void WriteBitmap(CapturedBitmap bitmap) => Writes.Add(bitmap);
    }
}
