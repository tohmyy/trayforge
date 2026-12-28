namespace Trayforge.Modules.VolumeMixer;

/// <summary>
/// Volume and mute state remembered for one process name.
/// </summary>
public sealed record SavedVolume(string ProcessName, float Volume, bool Muted);
