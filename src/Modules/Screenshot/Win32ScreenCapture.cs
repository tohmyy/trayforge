using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Trayforge.Modules.Screenshot;

/// <summary>
/// Copies a screen rectangle with <c>BitBlt</c> from the desktop device context.
/// </summary>
public sealed partial class Win32ScreenCapture : IScreenCapture
{
    private const int SrcCopy = 0x00CC0020;
    private const int CaptureBlt = 0x40000000;
    private const uint DibRgbColors = 0;
    private const uint BiRgb = 0;

    public CapturedBitmap Capture(ScreenRect region)
    {
        if (!region.HasArea)
        {
            throw new ArgumentOutOfRangeException(nameof(region), "A capture needs a positive width and height.");
        }

        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Screenshot capture copies the screen only on Windows.");
        }

        return CaptureNative(region);
    }

    [SupportedOSPlatform("windows")]
    private static CapturedBitmap CaptureNative(ScreenRect region)
    {
        var screenDc = NativeMethods.GetDC(IntPtr.Zero);
        if (screenDc == IntPtr.Zero)
        {
            throw new InvalidOperationException(
                "Couldn't read the screen. Win32 error " + Marshal.GetLastWin32Error() + ".");
        }

        IntPtr memoryDc = IntPtr.Zero;
        IntPtr bitmap = IntPtr.Zero;
        IntPtr previous = IntPtr.Zero;
        try
        {
            memoryDc = NativeMethods.CreateCompatibleDC(screenDc);
            if (memoryDc == IntPtr.Zero)
            {
                throw new InvalidOperationException(
                    "Couldn't create a capture buffer. Win32 error " + Marshal.GetLastWin32Error() + ".");
            }

            bitmap = NativeMethods.CreateCompatibleBitmap(screenDc, region.Width, region.Height);
            if (bitmap == IntPtr.Zero)
            {
                throw new InvalidOperationException(
                    "Couldn't create a capture bitmap. Win32 error " + Marshal.GetLastWin32Error() + ".");
            }

            previous = NativeMethods.SelectObject(memoryDc, bitmap);
            if (previous == IntPtr.Zero || previous == new IntPtr(-1))
            {
                throw new InvalidOperationException("Couldn't select the capture bitmap.");
            }

            if (!NativeMethods.BitBlt(
                    memoryDc,
                    0,
                    0,
                    region.Width,
                    region.Height,
                    screenDc,
                    region.Left,
                    region.Top,
                    SrcCopy | CaptureBlt))
            {
                throw new InvalidOperationException(
                    "Couldn't copy the screen. Win32 error " + Marshal.GetLastWin32Error() + ".");
            }

            NativeMethods.SelectObject(memoryDc, previous);
            previous = IntPtr.Zero;

            var pixels = new byte[checked(region.Width * region.Height * 4)];
            var info = new BitmapInfo
            {
                Header = new BitmapInfoHeader
                {
                    Size = (uint)Marshal.SizeOf<BitmapInfoHeader>(),
                    Width = region.Width,
                    Height = -region.Height, // top-down
                    Planes = 1,
                    BitCount = 32,
                    Compression = BiRgb
                }
            };

            var copied = NativeMethods.GetDIBits(
                memoryDc,
                bitmap,
                0,
                (uint)region.Height,
                pixels,
                ref info,
                DibRgbColors);
            if (copied == 0)
            {
                throw new InvalidOperationException(
                    "Couldn't read the captured pixels. Win32 error " + Marshal.GetLastWin32Error() + ".");
            }

            return new CapturedBitmap(region.Width, region.Height, pixels);
        }
        finally
        {
            if (previous != IntPtr.Zero && memoryDc != IntPtr.Zero)
            {
                NativeMethods.SelectObject(memoryDc, previous);
            }

            if (bitmap != IntPtr.Zero)
            {
                NativeMethods.DeleteObject(bitmap);
            }

            if (memoryDc != IntPtr.Zero)
            {
                NativeMethods.DeleteDC(memoryDc);
            }

            NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        public uint Size;
        public int Width;
        public int Height;
        public ushort Planes;
        public ushort BitCount;
        public uint Compression;
        public uint SizeImage;
        public int XPelsPerMeter;
        public int YPelsPerMeter;
        public uint ClrUsed;
        public uint ClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfo
    {
        public BitmapInfoHeader Header;
    }

    [SupportedOSPlatform("windows")]
    private static partial class NativeMethods
    {
        [LibraryImport("user32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial IntPtr GetDC(IntPtr hWnd);

        [LibraryImport("user32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [LibraryImport("gdi32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial IntPtr CreateCompatibleDC(IntPtr hdc);

        [LibraryImport("gdi32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool DeleteDC(IntPtr hdc);

        [LibraryImport("gdi32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial IntPtr CreateCompatibleBitmap(IntPtr hdc, int cx, int cy);

        [LibraryImport("gdi32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial IntPtr SelectObject(IntPtr hdc, IntPtr h);

        [LibraryImport("gdi32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool DeleteObject(IntPtr ho);

        [LibraryImport("gdi32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool BitBlt(
            IntPtr hdc,
            int x,
            int y,
            int cx,
            int cy,
            IntPtr hdcSrc,
            int x1,
            int y1,
            int rop);

        [LibraryImport("gdi32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial int GetDIBits(
            IntPtr hdc,
            IntPtr hbm,
            uint start,
            uint cLines,
            byte[] lpvBits,
            ref BitmapInfo lpbmi,
            uint usage);
    }
}
