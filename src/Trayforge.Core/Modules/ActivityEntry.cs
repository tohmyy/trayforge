namespace Trayforge.Core.Modules;

/// <summary>
/// One <see cref="IModuleLog"/> message kept by <see cref="ActivityLog"/>.
/// <see cref="Timestamp"/> is UTC. An error's <see cref="Message"/> includes the exception type and text.
/// </summary>
public sealed record ActivityEntry(DateTimeOffset Timestamp, string ModuleId, string Message, bool IsError);
