namespace Trayforge.Modules.KeepAwake;

[Flags]
public enum AwakeRequirements
{
    None = 0,
    System = 1,
    Display = 2
}

/// <summary>
/// Asks the operating system to stay awake. A later <see cref="Apply"/> replaces the
/// previous request. <see cref="Release"/> lets the system sleep again.
/// The Windows implementation is per thread, so callers should use a thread that
/// stays alive for the whole request, such as the application UI thread.
/// </summary>
public interface IPowerRequest
{
    void Apply(AwakeRequirements requirements);

    void Release();
}
