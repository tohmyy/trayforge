using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Trayforge.Modules.UrlCleaner;

/// <summary>
/// Raises <see cref="Changed"/> when Windows reports a clipboard update.
/// <see cref="Start"/> creates a message-only window on the calling thread, which has to
/// keep pumping messages. The notification is posted back to that window so a caller
/// that just wrote the clipboard can finish before the text is read.
/// The window class belongs to this module, so it can listen while another module
/// is listening too.
/// </summary>
public sealed partial class Win32UrlCleanerChangeSource : IClipboardChangeSource
{
    private const uint WmDestroy = 0x0002;
    private const uint WmNcCreate = 0x0081;
    private const uint WmClipboardUpdate = 0x031D;
    private const uint WmRecordClipboard = 0x8000 + 1;
    private const int ErrorClassAlreadyExists = 1410;
    private const string ClassName = "TrayforgeUrlCleanerClipboardListener";

    private static readonly object ClassGate = new();
    private static readonly object WindowGate = new();
    private static readonly Dictionary<IntPtr, Win32UrlCleanerChangeSource> Windows = new();
    private static readonly IntPtr HwndMessage = new(-3);
    private static WindowProcedure? _windowProcedure;
    private static bool _classRegistered;

    private IntPtr _hwnd;

    public event EventHandler? Changed;

    public void Start()
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "URL cleaner listens for clipboard changes only on Windows.");
        }

        StartNative();
    }

    public void StopListening()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        StopNative();
    }

    [SupportedOSPlatform("windows")]
    private void StartNative()
    {
        if (_hwnd != IntPtr.Zero)
        {
            throw new InvalidOperationException("Clipboard listening is already started.");
        }

        EnsureClass();
        var error = 0;
        var pinned = GCHandle.Alloc(this);
        try
        {
            _hwnd = NativeMethods.CreateWindowEx(
                0,
                ClassName,
                string.Empty,
                0,
                0,
                0,
                0,
                0,
                HwndMessage,
                IntPtr.Zero,
                NativeMethods.GetModuleHandle(null),
                GCHandle.ToIntPtr(pinned));
            if (_hwnd == IntPtr.Zero)
            {
                error = Marshal.GetLastWin32Error();
            }
        }
        finally
        {
            pinned.Free();
        }

        if (_hwnd == IntPtr.Zero)
        {
            throw new InvalidOperationException(
                "Couldn't create the clipboard listener. Win32 error " + error + ".");
        }

        if (!NativeMethods.AddClipboardFormatListener(_hwnd))
        {
            error = Marshal.GetLastWin32Error();
            DestroyListenerWindow();
            throw new InvalidOperationException(
                "Couldn't listen for clipboard changes. Win32 error " + error + ".");
        }
    }

    [SupportedOSPlatform("windows")]
    private void StopNative() => DestroyListenerWindow();

    [SupportedOSPlatform("windows")]
    private void DestroyListenerWindow()
    {
        var hwnd = _hwnd;
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        _hwnd = IntPtr.Zero;
        NativeMethods.RemoveClipboardFormatListener(hwnd);
        NativeMethods.DestroyWindow(hwnd);
        lock (WindowGate)
        {
            Windows.Remove(hwnd);
        }
    }

    [SupportedOSPlatform("windows")]
    private static unsafe void EnsureClass()
    {
        lock (ClassGate)
        {
            if (_classRegistered)
            {
                return;
            }

            _windowProcedure = StaticWndProc;
            fixed (char* name = ClassName)
            {
                var windowClass = new WindowClass
                {
                    LpfnWndProc = Marshal.GetFunctionPointerForDelegate(_windowProcedure),
                    HInstance = NativeMethods.GetModuleHandle(null),
                    LpszClassName = (IntPtr)name
                };

                var atom = NativeMethods.RegisterClass(ref windowClass);
                if (atom == 0)
                {
                    var error = Marshal.GetLastWin32Error();
                    if (error != ErrorClassAlreadyExists)
                    {
                        throw new InvalidOperationException(
                            "Couldn't register the clipboard listener window. Win32 error " + error + ".");
                    }
                }
            }

            _classRegistered = true;
        }
    }

    [SupportedOSPlatform("windows")]
    private static IntPtr StaticWndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == WmNcCreate)
        {
            Remember(hWnd, lParam);
        }

        Win32UrlCleanerChangeSource? source;
        lock (WindowGate)
        {
            Windows.TryGetValue(hWnd, out source);
        }

        if (source is null)
        {
            return NativeMethods.DefWindowProc(hWnd, msg, wParam, lParam);
        }

        return source.HandleMessage(hWnd, msg, wParam, lParam);
    }

    private static void Remember(IntPtr hWnd, IntPtr lParam)
    {
        var createParams = Marshal.ReadIntPtr(lParam);
        if (createParams == IntPtr.Zero)
        {
            return;
        }

        var handle = GCHandle.FromIntPtr(createParams);
        if (handle.Target is Win32UrlCleanerChangeSource source)
        {
            lock (WindowGate)
            {
                Windows[hWnd] = source;
            }
        }
    }

    [SupportedOSPlatform("windows")]
    private IntPtr HandleMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        switch (msg)
        {
            case WmClipboardUpdate:
                // Posted, not raised here, so the writer can finish and the window
                // procedure is not re-entered while the clipboard is still closing.
                if (!NativeMethods.PostMessage(hWnd, WmRecordClipboard, IntPtr.Zero, IntPtr.Zero))
                {
                    RaiseChanged();
                }

                return IntPtr.Zero;
            case WmRecordClipboard:
                RaiseChanged();
                return IntPtr.Zero;
            case WmDestroy:
                lock (WindowGate)
                {
                    Windows.Remove(hWnd);
                }

                return IntPtr.Zero;
            default:
                return NativeMethods.DefWindowProc(hWnd, msg, wParam, lParam);
        }
    }

    private void RaiseChanged()
    {
        if (_hwnd == IntPtr.Zero)
        {
            return;
        }

        var handler = Changed;
        if (handler is null)
        {
            return;
        }

        try
        {
            handler(this, EventArgs.Empty);
        }
#pragma warning disable CA1031 // A failure in a subscriber must not tear down the message loop.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Trace.TraceError("Clipboard change handler failed: " + ex);
        }
    }

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate IntPtr WindowProcedure(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    /// <summary>Native <c>WNDCLASSW</c>. Field order matches the Windows layout.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct WindowClass
    {
        public uint Style;
        public IntPtr LpfnWndProc;
        public int CbClsExtra;
        public int CbWndExtra;
        public IntPtr HInstance;
        public IntPtr HIcon;
        public IntPtr HCursor;
        public IntPtr HbrBackground;
        public IntPtr LpszMenuName;
        public IntPtr LpszClassName;
    }

    [SupportedOSPlatform("windows")]
    private static partial class NativeMethods
    {
        [LibraryImport("user32.dll", EntryPoint = "RegisterClassW", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial ushort RegisterClass(ref WindowClass lpWndClass);

        [LibraryImport("user32.dll", EntryPoint = "CreateWindowExW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial IntPtr CreateWindowEx(
            uint dwExStyle,
            string lpClassName,
            string lpWindowName,
            uint dwStyle,
            int x,
            int y,
            int nWidth,
            int nHeight,
            IntPtr hWndParent,
            IntPtr hMenu,
            IntPtr hInstance,
            IntPtr lpParam);

        [LibraryImport("user32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool DestroyWindow(IntPtr hWnd);

        [LibraryImport("user32.dll", EntryPoint = "DefWindowProcW")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial IntPtr DefWindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [LibraryImport("user32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool AddClipboardFormatListener(IntPtr hwnd);

        [LibraryImport("user32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool RemoveClipboardFormatListener(IntPtr hwnd);

        [LibraryImport("user32.dll", EntryPoint = "PostMessageW", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [LibraryImport("kernel32.dll", EntryPoint = "GetModuleHandleW", StringMarshalling = StringMarshalling.Utf16)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial IntPtr GetModuleHandle(string? lpModuleName);
    }
}
