namespace Trayforge.Modules.Screenshot;

/// <summary>
/// Marks drawn on one capture. The source bitmap is left unchanged.
/// Each tool records a mark here; pixels are produced later by <see cref="AnnotationRenderer"/>.
/// </summary>
public sealed class AnnotationDocument
{
    public const int DefaultThickness = 3;

    private readonly List<AnnotationMark> _marks = new();

    public AnnotationDocument(CapturedBitmap source)
    {
        ArgumentNullException.ThrowIfNull(source);
        Source = source;
    }

    public CapturedBitmap Source { get; }

    public IReadOnlyList<AnnotationMark> Marks => _marks;

    /// <summary>
    /// Records a freehand stroke. Consecutive duplicate points are dropped.
    /// Returns false when the stroke has no points.
    /// </summary>
    public bool AddPen(
        IReadOnlyList<AnnotationPoint> points,
        AnnotationColor? color = null,
        int thickness = DefaultThickness)
    {
        ArgumentNullException.ThrowIfNull(points);
        var stroke = DistinctPoints(points);
        if (stroke.Count == 0)
        {
            return false;
        }

        _marks.Add(new AnnotationMark(
            AnnotationMarkKind.Pen,
            color ?? AnnotationColor.Default,
            thickness,
            stroke));
        return true;
    }

    /// <summary>
    /// Records an arrow from <paramref name="start"/> to <paramref name="end"/>.
    /// Returns false when the two points are the same.
    /// </summary>
    public bool AddArrow(
        AnnotationPoint start,
        AnnotationPoint end,
        AnnotationColor? color = null,
        int thickness = DefaultThickness)
    {
        if (start == end)
        {
            return false;
        }

        _marks.Add(new AnnotationMark(
            AnnotationMarkKind.Arrow,
            color ?? AnnotationColor.Default,
            thickness,
            new[] { start, end }));
        return true;
    }

    /// <summary>
    /// Records a rectangle from one corner to the opposite corner.
    /// Returns false when the drag covers no pixels.
    /// </summary>
    public bool AddRectangle(
        AnnotationPoint start,
        AnnotationPoint end,
        AnnotationColor? color = null,
        int thickness = DefaultThickness)
    {
        if (start.X == end.X || start.Y == end.Y)
        {
            return false;
        }

        _marks.Add(new AnnotationMark(
            AnnotationMarkKind.Rectangle,
            color ?? AnnotationColor.Default,
            thickness,
            new[] { start, end }));
        return true;
    }

    /// <summary>
    /// Records a text label at <paramref name="origin"/>.
    /// Returns false when <paramref name="text"/> is blank.
    /// </summary>
    public bool AddText(
        AnnotationPoint origin,
        string text,
        AnnotationColor? color = null,
        int thickness = DefaultThickness)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        _marks.Add(new AnnotationMark(
            AnnotationMarkKind.Text,
            color ?? AnnotationColor.Default,
            thickness,
            new[] { origin },
            text));
        return true;
    }

    private static List<AnnotationPoint> DistinctPoints(IReadOnlyList<AnnotationPoint> points)
    {
        var stroke = new List<AnnotationPoint>(points.Count);
        foreach (var point in points)
        {
            if (stroke.Count == 0 || stroke[^1] != point)
            {
                stroke.Add(point);
            }
        }

        return stroke;
    }
}
