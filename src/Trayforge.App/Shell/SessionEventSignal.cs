using System.Runtime.InteropServices;
using Trayforge.Core.Shell;

namespace Trayforge.Shell;

/// <summary>
/// Per-session named event for <see cref="IInstanceSignal"/>.
/// A second launch sets <c>Local\Trayforge.ShowSettings</c>. The running instance waits
/// and opens settings. The <c>Local\</c> prefix matches the per-session instance mutex.
/// An auto-reset event holds a signal that arrives before listening starts.
/// </summary>
internal sealed partial class SessionEventSignal : IInstanceSignal
{
    internal const string EventName = @"Local\Trayforge.ShowSettings";

    private readonly EventWaitHandle _event;
    private RegisteredWaitHandle? _registration;
    private Action? _onSignaled;
    private int _disposed;

    public SessionEventSignal()
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("Trayforge signals a second launch only on Windows.");
        }

        _event = new EventWaitHandle(false, EventResetMode.AutoReset, EventName);
    }

    public void Listen(Action onSignaled)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        ArgumentNullException.ThrowIfNull(onSignaled);
        if (_registration is not null)
        {
            throw new InvalidOperationException("This instance is already listening for a second launch.");
        }

        Volatile.Write(ref _onSignaled, onSignaled);
        _registration = ThreadPool.RegisterWaitForSingleObject(
            _event,
            static (state, timedOut) =>
            {
                if (timedOut)
                {
                    return;
                }

                var signal = (SessionEventSignal)state!;
                if (Volatile.Read(ref signal._disposed) != 0)
                {
                    return;
                }

                Volatile.Read(ref signal._onSignaled)?.Invoke();
            },
            this,
            Timeout.InfiniteTimeSpan,
            executeOnlyOnce: false);
    }

    public void Signal()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);

        // This process is the one the user just started, so it may grant foreground
        // rights. The running instance then activates its settings window.
        _ = NativeMethods.AllowSetForegroundWindow(NativeMethods.AnyProcess);
        _event.Set();
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        Volatile.Write(ref _onSignaled, null);
        var registration = _registration;
        _registration = null;
        registration?.Unregister(null);
        _event.Dispose();
    }

    private static partial class NativeMethods
    {
        /// <summary>ASFW_ANY. Lets the running instance take the foreground.</summary>
        internal const uint AnyProcess = 0xFFFF_FFFF;

        [LibraryImport("user32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool AllowSetForegroundWindow(uint dwProcessId);
    }
}
