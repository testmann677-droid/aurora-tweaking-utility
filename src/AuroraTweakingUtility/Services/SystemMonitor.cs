using System.IO;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using Microsoft.Win32;

namespace AuroraTweakingUtility.Services;

public sealed record SystemSnapshot(
    double CpuPercent,
    double RamPercent,
    double RamUsedGb,
    double RamTotalGb,
    double DiskPercent,
    double DiskUsedGb,
    double DiskTotalGb,
    double NetInKbps,
    double NetOutKbps,
    TimeSpan Uptime,
    string CpuName,
    int LogicalProcessors,
    string OsName,
    double[] CpuHistory,
    double[] RamHistory,
    double[] DiskHistory,
    double[] NetHistory);

/// <summary>
/// Live, read-only sampler for the Home and Performance pages.
/// CPU and memory use kernel APIs, disk uses drive counters and the network uses
/// interface byte counters. Each probe is isolated so one failure never stops the rest.
/// </summary>
public sealed class SystemMonitor
{
    public const int HistoryCapacity = 60;

    private readonly Dispatcher _dispatcher;
    private readonly DispatcherTimer _timer;
    private readonly double[] _cpuHistory = new double[HistoryCapacity];
    private readonly double[] _ramHistory = new double[HistoryCapacity];
    private readonly double[] _diskHistory = new double[HistoryCapacity];
    private readonly double[] _netHistory = new double[HistoryCapacity];

    private int _samples;
    private int _sampling;
    private volatile bool _running;
    private bool _hasCpuBaseline;
    private ulong _lastIdle;
    private ulong _lastKernel;
    private ulong _lastUser;
    private long _lastReceived;
    private long _lastSent;
    private DateTime _lastNetSample = DateTime.MinValue;

    private readonly string _cpuName;
    private readonly string _osName;
    private readonly string _systemDriveRoot;

    public event Action<SystemSnapshot>? Updated;

    public SystemSnapshot? Current { get; private set; }

    public SystemMonitor()
    {
        _dispatcher = Dispatcher.CurrentDispatcher;
        _cpuName = ReadCpuName();
        _osName = ReadOsName();
        _systemDriveRoot = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(1000) };
        _timer.Tick += (_, _) => RequestSample();
    }

    public void Start()
    {
        _running = true;
        RequestSample();
        _timer.Start();
    }

    public void Stop()
    {
        _running = false;
        _timer.Stop();
    }

    /// <summary>
    /// Samples on a worker thread so drive and network probes never block the UI thread.
    /// The finished snapshot comes back on the dispatcher, and a slow probe skips a tick
    /// instead of piling up work.
    /// </summary>
    private void RequestSample()
    {
        if (!_running || Interlocked.Exchange(ref _sampling, 1) == 1)
        {
            return;
        }

        Task.Run(() =>
        {
            SystemSnapshot? snapshot = null;
            try
            {
                snapshot = Sample();
            }
            catch
            {
                // Keep the timer alive even if a probe fails unexpectedly.
            }

            try
            {
                _dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
                {
                    Interlocked.Exchange(ref _sampling, 0);
                    if (!_running || snapshot is null)
                    {
                        return;
                    }

                    Current = snapshot;
                    Updated?.Invoke(snapshot);
                }));
            }
            catch
            {
                Interlocked.Exchange(ref _sampling, 0);
            }
        });
    }

    private SystemSnapshot Sample()
    {
        var cpu = ReadCpu();
        var (ramPercent, ramUsed, ramTotal) = ReadMemory();
        var (diskPercent, diskUsed, diskTotal) = ReadDisk();
        var (inKbps, outKbps) = ReadNetwork();

        _samples++;
        if (_samples == 2)
        {
            // The first CPU reading is always a baseline. On the second sample, fill the
            // chart with the current reading so the line spans the card from the start.
            Array.Fill(_cpuHistory, cpu);
            Array.Fill(_ramHistory, ramPercent);
            Array.Fill(_diskHistory, diskPercent);
            Array.Fill(_netHistory, inKbps);
        }
        else
        {
            Push(_cpuHistory, cpu);
            Push(_ramHistory, ramPercent);
            Push(_diskHistory, diskPercent);
            Push(_netHistory, inKbps);
        }

        var snapshot = new SystemSnapshot(
            cpu,
            ramPercent,
            ramUsed,
            ramTotal,
            diskPercent,
            diskUsed,
            diskTotal,
            inKbps,
            outKbps,
            TimeSpan.FromMilliseconds(Environment.TickCount64),
            _cpuName,
            Environment.ProcessorCount,
            _osName,
            (double[])_cpuHistory.Clone(),
            (double[])_ramHistory.Clone(),
            (double[])_diskHistory.Clone(),
            (double[])_netHistory.Clone());

        return snapshot;
    }

    private static void Push(double[] history, double value)
    {
        Array.Copy(history, 1, history, 0, history.Length - 1);
        history[^1] = value;
    }

    private double ReadCpu()
    {
        try
        {
            if (!GetSystemTimes(out var idle, out var kernel, out var user))
            {
                return 0;
            }

            var idleTicks = idle.ToUInt64();
            var kernelTicks = kernel.ToUInt64();
            var userTicks = user.ToUInt64();

            if (!_hasCpuBaseline)
            {
                _lastIdle = idleTicks;
                _lastKernel = kernelTicks;
                _lastUser = userTicks;
                _hasCpuBaseline = true;
                return 0;
            }

            var idleDelta = idleTicks - _lastIdle;
            var totalDelta = (kernelTicks - _lastKernel) + (userTicks - _lastUser);
            _lastIdle = idleTicks;
            _lastKernel = kernelTicks;
            _lastUser = userTicks;

            if (totalDelta == 0)
            {
                return 0;
            }

            return Math.Clamp((1.0 - (double)idleDelta / totalDelta) * 100.0, 0, 100);
        }
        catch
        {
            return 0;
        }
    }

    private static (double Percent, double UsedGb, double TotalGb) ReadMemory()
    {
        try
        {
            var memory = new MemoryStatusEx();
            if (!GlobalMemoryStatusEx(memory) || memory.ullTotalPhys == 0)
            {
                return (0, 0, 0);
            }

            const double gb = 1024.0 * 1024.0 * 1024.0;
            var total = memory.ullTotalPhys / gb;
            var available = memory.ullAvailPhys / gb;
            var used = Math.Max(0, total - available);
            var percent = Math.Clamp(used / total * 100.0, 0, 100);
            return (percent, used, total);
        }
        catch
        {
            return (0, 0, 0);
        }
    }

    private (double Percent, double UsedGb, double TotalGb) ReadDisk()
    {
        try
        {
            var drive = DriveInfo.GetDrives().FirstOrDefault(d =>
                            d.IsReady && d.RootDirectory.FullName.Equals(_systemDriveRoot, StringComparison.OrdinalIgnoreCase))
                        ?? DriveInfo.GetDrives().FirstOrDefault(d => d.IsReady);

            if (drive is null || drive.TotalSize <= 0)
            {
                return (0, 0, 0);
            }

            const double gb = 1024.0 * 1024.0 * 1024.0;
            var total = drive.TotalSize / gb;
            var used = (drive.TotalSize - drive.AvailableFreeSpace) / gb;
            return (Math.Clamp(used / total * 100.0, 0, 100), used, total);
        }
        catch
        {
            return (0, 0, 0);
        }
    }

    private (double InKbps, double OutKbps) ReadNetwork()
    {
        try
        {
            long received = 0;
            long sent = 0;

            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up)
                {
                    continue;
                }

                if (nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
                {
                    continue;
                }

                try
                {
                    var stats = nic.GetIPv4Statistics();
                    received += stats.BytesReceived;
                    sent += stats.BytesSent;
                }
                catch
                {
                    // Some virtual adapters throw while their state changes.
                }
            }

            var now = DateTime.UtcNow;
            if (_lastNetSample == DateTime.MinValue)
            {
                _lastNetSample = now;
                _lastReceived = received;
                _lastSent = sent;
                return (0, 0);
            }

            var seconds = Math.Max(0.25, (now - _lastNetSample).TotalSeconds);
            var inKbps = Math.Max(0, (received - _lastReceived) * 8.0 / 1000.0 / seconds);
            var outKbps = Math.Max(0, (sent - _lastSent) * 8.0 / 1000.0 / seconds);
            _lastNetSample = now;
            _lastReceived = received;
            _lastSent = sent;
            return (inKbps, outKbps);
        }
        catch
        {
            return (0, 0);
        }
    }

    private static string ReadCpuName()
    {
        try
        {
            var value = Registry.GetValue(
                @"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0",
                "ProcessorNameString",
                null) as string;
            return string.IsNullOrWhiteSpace(value) ? "Unknown processor" : value.Trim();
        }
        catch
        {
            return "Unknown processor";
        }
    }

    private static string ReadOsName()
    {
        try
        {
            var version = Environment.OSVersion.Version;
            var name = version.Build >= 22000 ? "Windows 11" : "Windows 10";
            return $"{name} · {version.Build}";
        }
        catch
        {
            return "Windows";
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FileTime
    {
        public uint Low;
        public uint High;
        public readonly ulong ToUInt64() => ((ulong)High << 32) | Low;
    }

    [StructLayout(LayoutKind.Sequential)]
    private sealed class MemoryStatusEx
    {
        public uint dwLength = (uint)Marshal.SizeOf<MemoryStatusEx>();
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemTimes(out FileTime idleTime, out FileTime kernelTime, out FileTime userTime);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx([In, Out] MemoryStatusEx buffer);
}
