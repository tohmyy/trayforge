using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Trayforge.Modules.Screenshot;

namespace Trayforge.Shell;

/// <summary>
/// Full-screen overlay for one region drag. Start and end points come from
/// <c>GetCursorPos</c> so they match the screen pixels that <c>BitBlt</c> copies.
/// The window closes before the caller captures that region.
/// </summary>
public partial class ScreenshotRegionWindow : Window
{
    private bool _dragging;
    private int _startX;
    private int _startY;

    public ScreenshotRegionWindow()
    {
        InitializeComponent();
        Left = SystemParameters.VirtualScreenLeft;
        Top = SystemParameters.VirtualScreenTop;
        Width = SystemParameters.VirtualScreenWidth;
        Height = SystemParameters.VirtualScreenHeight;
        Loaded += (_, _) =>
        {
            Activate();
            Focus();
        };
    }

    public ScreenRect Region { get; private set; }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape)
        {
            return;
        }

        e.Handled = true;
        DialogResult = false;
    }

    private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (!NativeMethods.GetCursorPos(out var cursor))
        {
            DialogResult = false;
            return;
        }

        _dragging = true;
        _startX = cursor.X;
        _startY = cursor.Y;
        CaptureMouse();
        UpdateSelection(cursor.X, cursor.Y);
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (!_dragging)
        {
            return;
        }

        if (!NativeMethods.GetCursorPos(out var cursor))
        {
            return;
        }

        UpdateSelection(cursor.X, cursor.Y);
    }

    private void OnMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (!_dragging)
        {
            return;
        }

        _dragging = false;
        if (IsMouseCaptured)
        {
            ReleaseMouseCapture();
        }

        if (!NativeMethods.GetCursorPos(out var cursor)
            || !ScreenshotRegion.TryFromDrag(_startX, _startY, cursor.X, cursor.Y, out var region))
        {
            DialogResult = false;
            return;
        }

        Region = region;
        DialogResult = true;
    }

    private void OnMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        DialogResult = false;
    }

    private void UpdateSelection(int currentX, int currentY)
    {
        if (!ScreenshotRegion.TryFromDrag(_startX, _startY, currentX, currentY, out var region))
        {
            SelectionBorder.Visibility = Visibility.Collapsed;
            return;
        }

        var topLeft = PointFromScreen(new Point(region.Left, region.Top));
        var bottomRight = PointFromScreen(new Point(region.Right, region.Bottom));
        Canvas.SetLeft(SelectionBorder, topLeft.X);
        Canvas.SetTop(SelectionBorder, topLeft.Y);
        SelectionBorder.Width = Math.Max(0, bottomRight.X - topLeft.X);
        SelectionBorder.Height = Math.Max(0, bottomRight.Y - topLeft.Y);
        SelectionBorder.Visibility = Visibility.Visible;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    private static partial class NativeMethods
    {
        [LibraryImport("user32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool GetCursorPos(out NativePoint lpPoint);
    }
}
