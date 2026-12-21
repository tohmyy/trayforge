namespace Trayforge.Modules.Screenshot;

/// <summary>
/// Turns a drag from one screen point to another into a rectangle.
/// A drag that does not cover at least one pixel is treated as a cancel.
/// </summary>
public static class ScreenshotRegion
{
    public static bool TryFromDrag(int startX, int startY, int endX, int endY, out ScreenRect region)
    {
        var left = Math.Min(startX, endX);
        var top = Math.Min(startY, endY);
        var width = Math.Abs(endX - startX);
        var height = Math.Abs(endY - startY);
        if (width <= 0 || height <= 0)
        {
            region = default;
            return false;
        }

        region = new ScreenRect(left, top, width, height);
        return true;
    }
}
