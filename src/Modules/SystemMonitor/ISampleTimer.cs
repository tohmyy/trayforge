namespace Trayforge.Modules.SystemMonitor;

/// <summary>
/// Raises <see cref="Tick"/> a few times a second while the monitor is on.
/// Tests drive the same ticks without waiting on a real clock.
/// </summary>
public interface ISampleTimer
{
    event EventHandler? Tick;

    void Start();

    /// <summary>Stops ticks. Safe to call when the timer has not started.</summary>
    void StopListening();
}
