using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Trayforge.Modules.PastePlainText;

/// <summary>
/// Types Ctrl+V into the window that was foreground when the tray menu opened.
/// A menu click would otherwise leave this process in front, so the shell calls
/// <see cref="RememberForeground"/> before the menu takes focus.
/// </summary>
public sealed partial class Win32PasteKeystroke : IPasteKeystroke
{
    private const uint InputKeyboard = 1;
    private const uint KeyEventKeyUp = 0x0002;
    private const ushort VkControl = 0x11;
    private const ushort VkV = 0x56;

    private IntPtr _foreground;

    /// <summary>
    /// Remembers the foreground window when it belongs to another process.
    /// A window in this process, such as the tray menu, is ignored so a later call
    /// does not replace the window the user was working in.
    /// </summary>
    public void RememberForeground()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        RememberForegroundNative();
    }

    public void SendPaste()
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Paste as plain text sends a paste only on Windows.");
        }

        SendPasteNative();
    }

    [SupportedOSPlatform("windows")]
    private void RememberForegroundNative()
    {
        var hwnd = NativeMethods.GetForegroundWindow();
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        _ = NativeMethods.GetWindowThreadProcessId(hwnd, out var processId);
        if (processId == (uint)Environment.ProcessId)
        {
            return;
        }

        _foreground = hwnd;
    }

    [SupportedOSPlatform("windows")]
    private void SendPasteNative()
    {
        if (_foreground != IntPtr.Zero)
        {
            _ = NativeMethods.SetForegroundWindow(_foreground);
        }

        SendCtrlV();
    }

    [SupportedOSPlatform("windows")]
    private static unsafe void SendCtrlV()
    {
        // MOUSEINPUT is part of the union so INPUT is the size SendInput expects.
        // A keyboard-only struct is too small and the keystrokes are rejected.
        var inputs = stackalloc NativeMethods.INPUT[4];
        inputs[0] = NativeMethods.Key(VkControl, keyUp: false);
        inputs[1] = NativeMethods.Key(VkV, keyUp: false);
        inputs[2] = NativeMethods.Key(VkV, keyUp: true);
        inputs[3] = NativeMethods.Key(VkControl, keyUp: true);

        var sent = NativeMethods.SendInput(4, inputs, sizeof(NativeMethods.INPUT));
        if (sent != 4)
        {
            throw new InvalidOperationException(
                "Couldn't send the paste keystroke. Win32 error " + Marshal.GetLastWin32Error() + ".");
        }
    }

    [SupportedOSPlatform("windows")]
    private static unsafe partial class NativeMethods
    {
        internal static INPUT Key(ushort virtualKey, bool keyUp)
        {
            return new INPUT
            {
                type = InputKeyboard,
                U = new INPUTUNION
                {
                    ki = new KEYBDINPUT
                    {
                        wVk = virtualKey,
                        wScan = 0,
                        dwFlags = keyUp ? KeyEventKeyUp : 0,
                        time = 0,
                        dwExtraInfo = IntPtr.Zero
                    }
                }
            };
        }

        [LibraryImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial IntPtr GetForegroundWindow();

        [LibraryImport("user32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [LibraryImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool SetForegroundWindow(IntPtr hWnd);

        [LibraryImport("user32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial uint SendInput(uint cInputs, INPUT* pInputs, int cbSize);

        [StructLayout(LayoutKind.Sequential)]
        internal struct INPUT
        {
            public uint type;
            public INPUTUNION U;
        }

        [StructLayout(LayoutKind.Explicit)]
        internal struct INPUTUNION
        {
            [FieldOffset(0)]
            public MOUSEINPUT mi;

            [FieldOffset(0)]
            public KEYBDINPUT ki;

            [FieldOffset(0)]
            public HARDWAREINPUT hi;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct MOUSEINPUT
        {
            public int dx;
            public int dy;
            public uint mouseData;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct KEYBDINPUT
        {
            public ushort wVk;
            public ushort wScan;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct HARDWAREINPUT
        {
            public uint uMsg;
            public ushort wParamL;
            public ushort wParamH;
        }
    }
}
