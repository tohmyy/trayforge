namespace Trayforge.Modules.Screenshot;

/// <summary>
/// One mark in an annotation document. Points depend on <see cref="Kind"/>:
/// pen keeps the stroke, arrow and rectangle keep start and end, text keeps the origin.
/// </summary>
public sealed class AnnotationMark
{
    public AnnotationMark(
        AnnotationMarkKind kind,
        AnnotationColor color,
        int thickness,
        IReadOnlyList<AnnotationPoint> points,
        string? text = null)
    {
        ArgumentNullException.ThrowIfNull(points);
        if (points.Count == 0)
        {
            throw new ArgumentException("A mark needs at least one point.", nameof(points));
        }

        if (thickness < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(thickness), "A mark needs a positive thickness.");
        }

        if (kind == AnnotationMarkKind.Text && string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException("A text mark needs text.", nameof(text));
        }

        Kind = kind;
        Color = color;
        Thickness = thickness;
        Points = points;
        Text = text;
    }

    public AnnotationMarkKind Kind { get; }

    public AnnotationColor Color { get; }

    public int Thickness { get; }

    public IReadOnlyList<AnnotationPoint> Points { get; }

    public string? Text { get; }
}
