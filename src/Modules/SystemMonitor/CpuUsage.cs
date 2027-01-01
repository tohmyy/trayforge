namespace Trayforge.Modules.SystemMonitor;

/// <summary>
/// Turns Windows processor times into a CPU percentage.
/// Kernel time includes idle time, matching <c>GetSystemTimes</c>.
/// </summary>
public static class CpuUsage
{
    public static double Percent(ulong idleDelta, ulong kernelDelta, ulong userDelta)
    {
        var total = kernelDelta + userDelta;
        if (total == 0)
        {
            return 0;
        }

        if (idleDelta > total)
        {
            idleDelta = total;
        }

        var busy = total - idleDelta;
        return 100.0 * busy / total;
    }
}
