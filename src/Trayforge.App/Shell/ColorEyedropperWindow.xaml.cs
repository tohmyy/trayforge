using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;

namespace Trayforge.Shell;

/// <summary>
/// Full-screen overlay for one eyedropper pick. The click position comes from
/// <c>GetCursorPos</c> so it matches the screen pixel that <c>GetPixel</c> reads.
/// The window closes before the caller samples that pixel.
/// </summary>
public partial class ColorEyedropperWindow : Window
{
    public ColorEyedropperWindow()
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

    public int PixelX { get; private set; }

    public int PixelY { get; private set; }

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

        PixelX = cursor.X;
        PixelY = cursor.Y;
        DialogResult = true;
    }

    private void OnMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        DialogResult = false;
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
