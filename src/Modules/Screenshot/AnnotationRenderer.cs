namespace Trayforge.Modules.Screenshot;

/// <summary>
/// Draws annotation marks onto a copy of the source bitmap.
/// The source pixels are not modified. Tests can read the returned BGRA buffer.
/// </summary>
public static class AnnotationRenderer
{
    public const int TextScale = 2;

    /// <summary>
    /// Renders every mark in <paramref name="document"/> onto a copy of its source.
    /// </summary>
    public static CapturedBitmap Render(AnnotationDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return Render(document.Source, document.Marks);
    }

    /// <summary>
    /// Renders <paramref name="marks"/> onto a copy of <paramref name="source"/>.
    /// </summary>
    public static CapturedBitmap Render(CapturedBitmap source, IReadOnlyList<AnnotationMark> marks)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(marks);

        var pixels = source.Pixels.ToArray();
        foreach (var mark in marks)
        {
            Draw(pixels, source.Width, source.Height, mark);
        }

        return new CapturedBitmap(source.Width, source.Height, pixels);
    }

    private static void Draw(byte[] pixels, int width, int height, AnnotationMark mark)
    {
        switch (mark.Kind)
        {
            case AnnotationMarkKind.Pen:
                DrawPen(pixels, width, height, mark);
                break;
            case AnnotationMarkKind.Arrow:
                DrawArrow(pixels, width, height, mark);
                break;
            case AnnotationMarkKind.Rectangle:
                DrawRectangle(pixels, width, height, mark);
                break;
            case AnnotationMarkKind.Text:
                DrawText(pixels, width, height, mark);
                break;
        }
    }

    private static void DrawPen(byte[] pixels, int width, int height, AnnotationMark mark)
    {
        var points = mark.Points;
        if (points.Count == 1)
        {
            Stamp(pixels, width, height, points[0].X, points[0].Y, mark);
            return;
        }

        for (var i = 1; i < points.Count; i++)
        {
            DrawLine(pixels, width, height, points[i - 1], points[i], mark);
        }
    }

    private static void DrawArrow(byte[] pixels, int width, int height, AnnotationMark mark)
    {
        var start = mark.Points[0];
        var end = mark.Points[1];
        DrawLine(pixels, width, height, start, end, mark);

        var dx = end.X - start.X;
        var dy = end.Y - start.Y;
        var length = Math.Sqrt((dx * dx) + (dy * dy));
        if (length < 1)
        {
            return;
        }

        var head = Math.Max(8, mark.Thickness * 4);
        var ux = dx / length;
        var uy = dy / length;
        var px = -uy;
        var py = ux;
        var left = new AnnotationPoint(
            (int)Math.Round(end.X - (ux * head) + (px * head * 0.5)),
            (int)Math.Round(end.Y - (uy * head) + (py * head * 0.5)));
        var right = new AnnotationPoint(
            (int)Math.Round(end.X - (ux * head) - (px * head * 0.5)),
            (int)Math.Round(end.Y - (uy * head) - (py * head * 0.5)));
        DrawLine(pixels, width, height, end, left, mark);
        DrawLine(pixels, width, height, end, right, mark);
    }

    private static void DrawRectangle(byte[] pixels, int width, int height, AnnotationMark mark)
    {
        var start = mark.Points[0];
        var end = mark.Points[1];
        var left = Math.Min(start.X, end.X);
        var top = Math.Min(start.Y, end.Y);
        var right = Math.Max(start.X, end.X);
        var bottom = Math.Max(start.Y, end.Y);
        DrawLine(pixels, width, height, new AnnotationPoint(left, top), new AnnotationPoint(right, top), mark);
        DrawLine(pixels, width, height, new AnnotationPoint(right, top), new AnnotationPoint(right, bottom), mark);
        DrawLine(pixels, width, height, new AnnotationPoint(right, bottom), new AnnotationPoint(left, bottom), mark);
        DrawLine(pixels, width, height, new AnnotationPoint(left, bottom), new AnnotationPoint(left, top), mark);
    }

    private static void DrawText(byte[] pixels, int width, int height, AnnotationMark mark)
    {
        var text = mark.Text ?? string.Empty;
        var origin = mark.Points[0];
        var scale = Math.Max(1, mark.Thickness >= 3 ? TextScale : 1);
        var cursor = origin.X;
        foreach (var ch in text)
        {
            var columns = AnnotationFont.Columns(ch);
            for (var column = 0; column < AnnotationFont.GlyphWidth; column++)
            {
                var bits = columns[column];
                for (var row = 0; row < AnnotationFont.GlyphHeight; row++)
                {
                    if ((bits & (1 << row)) == 0)
                    {
                        continue;
                    }

                    for (var sy = 0; sy < scale; sy++)
                    {
                        for (var sx = 0; sx < scale; sx++)
                        {
                            Plot(
                                pixels,
                                width,
                                height,
                                cursor + (column * scale) + sx,
                                origin.Y + (row * scale) + sy,
                                mark.Color);
                        }
                    }
                }
            }

            cursor += AnnotationFont.Advance * scale;
        }
    }

    private static void DrawLine(
        byte[] pixels,
        int width,
        int height,
        AnnotationPoint start,
        AnnotationPoint end,
        AnnotationMark mark)
    {
        var x0 = start.X;
        var y0 = start.Y;
        var x1 = end.X;
        var y1 = end.Y;
        var dx = Math.Abs(x1 - x0);
        var dy = Math.Abs(y1 - y0);
        var sx = x0 < x1 ? 1 : -1;
        var sy = y0 < y1 ? 1 : -1;
        var err = dx - dy;

        while (true)
        {
            Stamp(pixels, width, height, x0, y0, mark);
            if (x0 == x1 && y0 == y1)
            {
                break;
            }

            var e2 = 2 * err;
            if (e2 > -dy)
            {
                err -= dy;
                x0 += sx;
            }

            if (e2 < dx)
            {
                err += dx;
                y0 += sy;
            }
        }
    }

    private static void Stamp(byte[] pixels, int width, int height, int x, int y, AnnotationMark mark)
    {
        var radius = Math.Max(0, (mark.Thickness - 1) / 2);
        for (var oy = -radius; oy <= radius; oy++)
        {
            for (var ox = -radius; ox <= radius; ox++)
            {
                Plot(pixels, width, height, x + ox, y + oy, mark.Color);
            }
        }
    }

    private static void Plot(byte[] pixels, int width, int height, int x, int y, AnnotationColor color)
    {
        if ((uint)x >= (uint)width || (uint)y >= (uint)height)
        {
            return;
        }

        var i = ((y * width) + x) * 4;
        pixels[i] = color.B;
        pixels[i + 1] = color.G;
        pixels[i + 2] = color.R;
        pixels[i + 3] = 255;
    }
}
