namespace Trayforge.Core.Shell;

/// <summary>
/// One process's end of the "show settings" signal.
/// A second launch calls <see cref="Signal"/>. The running instance calls <see cref="Listen"/>
/// and opens its settings window. The Windows implementation is a per-session named event.
/// Tests use a stand-in so they do not start a second process.
/// </summary>
public interface IInstanceSignal : IDisposable
{
    /// <summary>
    /// Calls <paramref name="onSignaled"/> when another launch asks for settings.
    /// Signals that arrive before a listener are held and delivered once when listening
    /// starts. The callback may run on another thread, including before this method returns.
    /// </summary>
    void Listen(Action onSignaled);

    /// <summary>
    /// Asks the running instance to open its settings window.
    /// When nobody is listening yet, the request is held until <see cref="Listen"/>.
    /// </summary>
    void Signal();
}
