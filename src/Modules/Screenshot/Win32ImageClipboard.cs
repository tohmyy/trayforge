using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Trayforge.Modules.Screenshot;

/// <summary>
/// Writes a captured bitmap to the Windows clipboard as a 32-bit DIB.
/// </summary>
public sealed partial class Win32ImageClipboard : IImageClipboard
{
    private const uint CfDib = 8;
    private const uint GmemMoveable = 0x0002;
    private const int OpenAttempts = 8;
    private const int HeaderSize = 40;
    private const uint BiRgb = 0;

    public void WriteBitmap(CapturedBitmap bitmap)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Screenshot annotate copies an image only on Windows.");
        }

        WriteBitmapNative(bitmap);
    }

    [SupportedOSPlatform("windows")]
    private static void WriteBitmapNative(CapturedBitmap bitmap)
    {
        var dib = BuildDib(bitmap);
        var memory = NativeMethods.GlobalAlloc(GmemMoveable, (nuint)dib.Length);
        if (memory == IntPtr.Zero)
        {
            throw new InvalidOperationException(
                "Couldn't allocate a clipboard image. Win32 error " + Marshal.GetLastWin32Error() + ".");
        }

        var owned = true;
        try
        {
            var pointer = NativeMethods.GlobalLock(memory);
            if (pointer == IntPtr.Zero)
            {
                throw new InvalidOperationException(
                    "Couldn't lock a clipboard image. Win32 error " + Marshal.GetLastWin32Error() + ".");
            }

            try
            {
                Marshal.Copy(dib, 0, pointer, dib.Length);
            }
            finally
            {
                NativeMethods.GlobalUnlock(memory);
            }

            if (!TryOpenClipboard())
            {
                throw new InvalidOperationException("Couldn't open the clipboard to copy a screenshot.");
            }

            try
            {
                if (!NativeMethods.EmptyClipboard())
                {
                    throw new InvalidOperationException(
                        "Couldn't clear the clipboard. Win32 error " + Marshal.GetLastWin32Error() + ".");
                }

                if (NativeMethods.SetClipboardData(CfDib, memory) == IntPtr.Zero)
                {
                    throw new InvalidOperationException(
                        "Couldn't put an image on the clipboard. Win32 error " + Marshal.GetLastWin32Error() + ".");
                }

                owned = false;
            }
            finally
            {
                NativeMethods.CloseClipboard();
            }
        }
        finally
        {
            if (owned)
            {
                NativeMethods.GlobalFree(memory);
            }
        }
    }

    internal static byte[] BuildDib(CapturedBitmap bitmap)
    {
        var width = bitmap.Width;
        var height = bitmap.Height;
        var stride = checked(width * 4);
        var imageSize = checked(stride * height);
        var dib = new byte[checked(HeaderSize + imageSize)];
        WriteInt32(dib, 0, HeaderSize);
        WriteInt32(dib, 4, width);
        WriteInt32(dib, 8, height); // bottom-up
        WriteInt16(dib, 12, 1);
        WriteInt16(dib, 14, 32);
        WriteInt32(dib, 16, (int)BiRgb);
        WriteInt32(dib, 20, imageSize);

        var source = bitmap.Pixels.Span;
        for (var y = 0; y < height; y++)
        {
            var src = y * stride;
            var dst = HeaderSize + ((height - 1 - y) * stride);
            source.Slice(src, stride).CopyTo(dib.AsSpan(dst, stride));
        }

        return dib;
    }

    private static void WriteInt32(byte[] buffer, int offset, int value)
    {
        buffer[offset] = (byte)value;
        buffer[offset + 1] = (byte)(value >> 8);
        buffer[offset + 2] = (byte)(value >> 16);
        buffer[offset + 3] = (byte)(value >> 24);
    }

    private static void WriteInt16(byte[] buffer, int offset, short value)
    {
        buffer[offset] = (byte)value;
        buffer[offset + 1] = (byte)(value >> 8);
    }

    [SupportedOSPlatform("windows")]
    private static bool TryOpenClipboard()
    {
        for (var attempt = 0; attempt < OpenAttempts; attempt++)
        {
            if (NativeMethods.OpenClipboard(IntPtr.Zero))
            {
                return true;
            }

            if (attempt < OpenAttempts - 1)
            {
                Thread.Sleep(15);
            }
        }

        return false;
    }

    [SupportedOSPlatform("windows")]
    private static partial class NativeMethods
    {
        [LibraryImport("user32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool OpenClipboard(IntPtr hWndNewOwner);

        [LibraryImport("user32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool CloseClipboard();

        [LibraryImport("user32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool EmptyClipboard();

        [LibraryImport("user32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial IntPtr SetClipboardData(uint uFormat, IntPtr hMem);

        [LibraryImport("kernel32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial IntPtr GlobalAlloc(uint uFlags, nuint dwBytes);

        [LibraryImport("kernel32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial IntPtr GlobalLock(IntPtr hMem);

        [LibraryImport("kernel32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool GlobalUnlock(IntPtr hMem);

        [LibraryImport("kernel32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial IntPtr GlobalFree(IntPtr hMem);
    }
}
