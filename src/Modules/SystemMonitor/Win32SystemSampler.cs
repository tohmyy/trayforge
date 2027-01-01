using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Trayforge.Modules.SystemMonitor;

/// <summary>
/// Reads system CPU from <c>GetSystemTimes</c> and physical memory from
/// <c>GlobalMemoryStatusEx</c>. The first sample reports 0% CPU until a later
/// reading can measure a delta.
/// </summary>
public sealed partial class Win32SystemSampler : ISystemSampler
{
    private readonly object _gate = new();
    private ulong _previousIdle;
    private ulong _previousKernel;
    private ulong _previousUser;
    private bool _hasPrevious;

    public SystemSample Sample()
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "System monitor reads CPU and memory through Windows APIs that are only available on Windows.");
        }

        return SampleNative();
    }

    [SupportedOSPlatform("windows")]
    private SystemSample SampleNative()
    {
        ReadTimes(out var idle, out var kernel, out var user);
        ReadMemory(out var used, out var total);

        double cpu;
        lock (_gate)
        {
            if (!_hasPrevious)
            {
                cpu = 0;
            }
            else
            {
                cpu = CpuUsage.Percent(
                    idle - _previousIdle,
                    kernel - _previousKernel,
                    user - _previousUser);
            }

            _previousIdle = idle;
            _previousKernel = kernel;
            _previousUser = user;
            _hasPrevious = true;
        }

        return new SystemSample(cpu, used, total);
    }

    [SupportedOSPlatform("windows")]
    private static void ReadTimes(out ulong idle, out ulong kernel, out ulong user)
    {
        if (!NativeMethods.GetSystemTimes(out var idleTime, out var kernelTime, out var userTime))
        {
            var error = Marshal.GetLastWin32Error();
            throw new InvalidOperationException($"Windows rejected the CPU time reading. Win32 error {error}.");
        }

        idle = idleTime.ToUInt64();
        kernel = kernelTime.ToUInt64();
        user = userTime.ToUInt64();
    }

    [SupportedOSPlatform("windows")]
    private static void ReadMemory(out long used, out long total)
    {
        var status = new NativeMethods.MemoryStatusEx
        {
            Length = (uint)Marshal.SizeOf<NativeMethods.MemoryStatusEx>()
        };
        if (!NativeMethods.GlobalMemoryStatusEx(ref status))
        {
            var error = Marshal.GetLastWin32Error();
            throw new InvalidOperationException($"Windows rejected the memory reading. Win32 error {error}.");
        }

        total = status.TotalPhys > long.MaxValue ? long.MaxValue : (long)status.TotalPhys;
        var available = status.AvailPhys > long.MaxValue ? long.MaxValue : (long)status.AvailPhys;
        used = total - available;
        if (used < 0)
        {
            used = 0;
        }
    }

    [SupportedOSPlatform("windows")]
    private static partial class NativeMethods
    {
        [LibraryImport("kernel32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool GetSystemTimes(out FileTime idleTime, out FileTime kernelTime, out FileTime userTime);

        [LibraryImport("kernel32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);

        [StructLayout(LayoutKind.Sequential)]
        internal struct FileTime
        {
            public uint Low;
            public uint High;

            public readonly ulong ToUInt64() => ((ulong)High << 32) | Low;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct MemoryStatusEx
        {
            public uint Length;
            public uint MemoryLoad;
            public ulong TotalPhys;
            public ulong AvailPhys;
            public ulong TotalPageFile;
            public ulong AvailPageFile;
            public ulong TotalVirtual;
            public ulong AvailVirtual;
            public ulong AvailExtendedVirtual;
        }
    }
}
