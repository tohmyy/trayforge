using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Trayforge.Modules.PastePlainText;

/// <summary>
/// Reads and writes the Windows clipboard. Writing replaces every format with Unicode text,
/// so RTF, HTML, and other data that was sitting beside the text is dropped.
/// </summary>
public sealed partial class Win32PlainTextClipboard : IClipboard
{
    private const uint CfUnicodeText = 13;
    private const uint CfBitmap = 2;
    private const uint CfDib = 8;
    private const uint CfDibV5 = 17;
    private const uint CfHdrop = 15;
    private const uint GmemMoveable = 0x0002;
    private const int OpenAttempts = 8;

    public ClipboardContents Read()
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Paste as plain text reads the clipboard only on Windows.");
        }

        return ReadNative();
    }

    public void WriteUnicodeText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Paste as plain text writes the clipboard only on Windows.");
        }

        WriteNative(text);
    }

    [SupportedOSPlatform("windows")]
    private static ClipboardContents ReadNative()
    {
        var rtf = NativeMethods.RegisterClipboardFormat(ClipboardFormat.Rtf);
        var html = NativeMethods.RegisterClipboardFormat(ClipboardFormat.Html);
        if (!TryOpenClipboard())
        {
            throw new InvalidOperationException("Couldn't open the clipboard to read it.");
        }

        try
        {
            var text = ReadUnicodeText();
            var formats = new List<string>();
            if (text is not null)
            {
                formats.Add(ClipboardFormat.UnicodeText);
            }

            AddIfPresent(formats, CfBitmap, "CF_BITMAP");
            AddIfPresent(formats, CfDib, "CF_DIB");
            AddIfPresent(formats, CfDibV5, "CF_DIBV5");
            AddIfPresent(formats, CfHdrop, "CF_HDROP");
            AddIfPresent(formats, rtf, ClipboardFormat.Rtf);
            AddIfPresent(formats, html, ClipboardFormat.Html);
            return new ClipboardContents(text, formats);
        }
        finally
        {
            NativeMethods.CloseClipboard();
        }
    }

    [SupportedOSPlatform("windows")]
    private static void AddIfPresent(List<string> formats, uint format, string name)
    {
        if (format != 0 && NativeMethods.IsClipboardFormatAvailable(format))
        {
            formats.Add(name);
        }
    }

    [SupportedOSPlatform("windows")]
    private static string? ReadUnicodeText()
    {
        if (!NativeMethods.IsClipboardFormatAvailable(CfUnicodeText))
        {
            return null;
        }

        var handle = NativeMethods.GetClipboardData(CfUnicodeText);
        if (handle == IntPtr.Zero)
        {
            return null;
        }

        var pointer = NativeMethods.GlobalLock(handle);
        if (pointer == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            return Marshal.PtrToStringUni(pointer);
        }
        finally
        {
            NativeMethods.GlobalUnlock(handle);
        }
    }

    [SupportedOSPlatform("windows")]
    private static void WriteNative(string text)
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
                throw new InvalidOperationException("Couldn't open the clipboard to copy plain text.");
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
                        "Couldn't put plain text on the clipboard. Win32 error " + Marshal.GetLastWin32Error() + ".");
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
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool IsClipboardFormatAvailable(uint format);

        [LibraryImport("user32.dll", EntryPoint = "RegisterClipboardFormatW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial uint RegisterClipboardFormat(string lpszFormat);

        [LibraryImport("user32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial IntPtr GetClipboardData(uint uFormat);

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
