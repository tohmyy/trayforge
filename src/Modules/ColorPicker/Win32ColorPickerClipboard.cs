using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Trayforge.Modules.ColorPicker;

/// <summary>
/// Writes copied color text to the Windows clipboard as Unicode text.
/// </summary>
public sealed partial class Win32ColorPickerClipboard : IClipboard
{
    private const uint CfUnicodeText = 13;
    private const uint GmemMoveable = 0x0002;
    private const int OpenAttempts = 8;

    public void WriteText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "The color picker writes the clipboard only on Windows.");
        }

        WriteTextNative(text);
    }

    [SupportedOSPlatform("windows")]
    private static void WriteTextNative(string text)
    {
        if (text.Length >= int.MaxValue / 2)
        {
            throw new ArgumentException("That text is too large to put on the clipboard.", nameof(text));
        }

        var bytes = (text.Length + 1) * 2;
        var memory = NativeMethods.GlobalAlloc(GmemMoveable, (nuint)bytes);
        if (memory == IntPtr.Zero)
        {
            throw new InvalidOperationException(
                "Couldn't allocate clipboard text. Win32 error " + Marshal.GetLastWin32Error() + ".");
        }

        var owned = true;
        try
        {
            var pointer = NativeMethods.GlobalLock(memory);
            if (pointer == IntPtr.Zero)
            {
                throw new InvalidOperationException(
                    "Couldn't lock clipboard text. Win32 error " + Marshal.GetLastWin32Error() + ".");
            }

            try
            {
                Marshal.Copy(text.ToCharArray(), 0, pointer, text.Length);
                Marshal.WriteInt16(pointer, text.Length * 2, 0);
            }
            finally
            {
                NativeMethods.GlobalUnlock(memory);
            }

            if (!TryOpenClipboard())
            {
                throw new InvalidOperationException("Couldn't open the clipboard to copy a color.");
            }

            try
            {
                if (!NativeMethods.EmptyClipboard())
                {
                    throw new InvalidOperationException(
                        "Couldn't clear the clipboard. Win32 error " + Marshal.GetLastWin32Error() + ".");
                }

                if (NativeMethods.SetClipboardData(CfUnicodeText, memory) == IntPtr.Zero)
                {
                    throw new InvalidOperationException(
                        "Couldn't put text on the clipboard. Win32 error " + Marshal.GetLastWin32Error() + ".");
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
