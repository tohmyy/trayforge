using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Trayforge.Modules.WindowSnapping;

/// <summary>
/// Registers the default snap hotkeys with <c>RegisterHotKey</c> on a thread that
/// pumps messages. Ctrl+Alt is combined with Left, Right, and 1 through 4.
/// </summary>
public sealed partial class Win32SnapHotkeys : ISnapHotkeys
{
    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint ModNoRepeat = 0x4000;
    private const uint WmHotkey = 0x0312;
    private const uint WmQuit = 0x0012;
    private const uint VkLeft = 0x25;
    private const uint VkRight = 0x27;
    private const uint Vk1 = 0x31;
    private const uint Vk2 = 0x32;
    private const uint Vk3 = 0x33;
    private const uint Vk4 = 0x34;

    private static readonly (int Id, SnapTarget Target, uint VirtualKey)[] Bindings =
    [
        (1, SnapTarget.LeftHalf, VkLeft),
        (2, SnapTarget.RightHalf, VkRight),
        (3, SnapTarget.TopLeftQuarter, Vk1),
        (4, SnapTarget.TopRightQuarter, Vk2),
        (5, SnapTarget.BottomLeftQuarter, Vk3),
        (6, SnapTarget.BottomRightQuarter, Vk4)
    ];

    private readonly object _gate = new();
    private Thread? _thread;
    private uint _threadId;
    private volatile bool _listening;
    private Exception? _startError;

    public event EventHandler<SnapHotkeyEventArgs>? Pressed;

    public void Start()
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Window snapping listens for hotkeys only on Windows.");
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
        lock (_gate)
        {
            if (_thread is not null)
            {
                throw new InvalidOperationException("The snap hotkeys are already started.");
            }

            _startError = null;
            using var ready = new ManualResetEventSlim(false);
            _thread = new Thread(() => RunLoop(ready))
            {
                IsBackground = true,
                Name = "Trayforge snap hotkeys"
            };
            _thread.SetApartmentState(ApartmentState.STA);
            _thread.Start();
            ready.Wait();
            if (_startError is not null)
            {
                var error = _startError;
                _thread = null;
                _threadId = 0;
                throw error;
            }

            _listening = true;
        }
    }

    [SupportedOSPlatform("windows")]
    private void StopNative()
    {
        Thread? thread;
        uint threadId;
        lock (_gate)
        {
            thread = _thread;
            threadId = _threadId;
            _listening = false;
            _thread = null;
            _threadId = 0;
        }

        if (thread is null)
        {
            return;
        }

        if (threadId != 0)
        {
            _ = NativeMethods.PostThreadMessage(threadId, WmQuit, IntPtr.Zero, IntPtr.Zero);
        }

        if (!thread.Join(TimeSpan.FromSeconds(2)))
        {
            Trace.TraceError("Couldn't stop the snap hotkey thread.");
        }
    }

    [SupportedOSPlatform("windows")]
    private void RunLoop(ManualResetEventSlim ready)
    {
        _threadId = NativeMethods.GetCurrentThreadId();
        var registered = 0;
        try
        {
            foreach (var binding in Bindings)
            {
                if (!NativeMethods.RegisterHotKey(
                        IntPtr.Zero,
                        binding.Id,
                        ModControl | ModAlt | ModNoRepeat,
                        binding.VirtualKey))
                {
                    throw new InvalidOperationException(
                        "Couldn't register the snap hotkey "
                        + SnapHotkeys.Describe(binding.Target)
                        + ". Win32 error "
                        + Marshal.GetLastWin32Error()
                        + ".");
                }

                registered++;
            }
        }
        catch (Exception ex)
        {
            Unregister(registered);
            _startError = ex;
            ready.Set();
            return;
        }

        ready.Set();
        try
        {
            while (NativeMethods.GetMessage(out var message, IntPtr.Zero, 0, 0) > 0)
            {
                if (message.Message != WmHotkey)
                {
                    continue;
                }

                var id = message.WParam.ToInt32();
                if (TryTarget(id, out var target))
                {
                    Raise(target);
                }
            }
        }
#pragma warning disable CA1031 // A hotkey loop failure must not tear down the process.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Trace.TraceError("Snap hotkey loop failed: " + ex);
        }
        finally
        {
            Unregister(Bindings.Length);
        }
    }

    [SupportedOSPlatform("windows")]
    private static void Unregister(int count)
    {
        for (var index = 0; index < count && index < Bindings.Length; index++)
        {
            _ = NativeMethods.UnregisterHotKey(IntPtr.Zero, Bindings[index].Id);
        }
    }

    private static bool TryTarget(int id, out SnapTarget target)
    {
        foreach (var binding in Bindings)
        {
            if (binding.Id == id)
            {
                target = binding.Target;
                return true;
            }
        }

        target = default;
        return false;
    }

    private void Raise(SnapTarget target)
    {
        if (!_listening)
        {
            return;
        }

        var handler = Pressed;
        if (handler is null)
        {
            return;
        }

        try
        {
            handler(this, new SnapHotkeyEventArgs(target));
        }
#pragma warning disable CA1031 // A listener failure must not break the hotkey loop.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Trace.TraceError("Snap hotkey handler failed: " + ex);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Msg
    {
        public IntPtr Hwnd;
        public uint Message;
        public IntPtr WParam;
        public IntPtr LParam;
        public uint Time;
        public Point Point;
        public uint Private;
    }

    [SupportedOSPlatform("windows")]
    private static partial class NativeMethods
    {
        [LibraryImport("user32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [LibraryImport("user32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool UnregisterHotKey(IntPtr hWnd, int id);

        [LibraryImport("user32.dll", EntryPoint = "GetMessageW")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial int GetMessage(out Msg lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

        [LibraryImport("user32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool PostThreadMessage(uint idThread, uint msg, IntPtr wParam, IntPtr lParam);

        [LibraryImport("kernel32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial uint GetCurrentThreadId();
    }
}
