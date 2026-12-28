using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using Microsoft.Win32;

namespace AuroraTweakingUtility.Services;

public sealed record ProcessSample(string Name, double CpuPercent, double MemoryMb, int Count);

public sealed record SystemSnapshot(
    double CpuPercent,
    double RamPercent,
    double RamUsedGb,
    double RamTotalGb,
    double GpuPercent,
    double GpuUsedGb,
    double GpuTotalGb,
    string GpuName,
    TimeSpan Uptime,
    string CpuName,
    int LogicalProcessors,
    string OsName,
    double[] CpuHistory,
    double[] RamHistory,
    IReadOnlyList<ProcessSample> Processes);

/// <summary>
/// Live, read-only sampler for the Home and Performance pages.
/// CPU and memory use kernel APIs, the graphics card uses the Windows GPU performance
/// counters and the process list is grouped by name. Each probe is isolated so one failure
/// never stops the rest.
/// </summary>
public sealed class SystemMonitor
{
    public const int HistoryCapacity = 60;

    private readonly Dispatcher _dispatcher;
    private readonly DispatcherTimer _timer;
    private readonly double[] _cpuHistory = new double[HistoryCapacity];
    private readonly double[] _ramHistory = new double[HistoryCapacity];
    private readonly GpuCounter _gpuCounter;
    private readonly string _gpuName;
    private readonly double _gpuTotalGb;
    private readonly Dictionary<string, long> _lastProcessCpu = new(StringComparer.OrdinalIgnoreCase);

    private int _samples;
    private int _sampling;
    private volatile bool _running;
    private bool _hasCpuBaseline;
    private ulong _lastIdle;
    private ulong _lastKernel;
    private ulong _lastUser;
    private DateTime _lastProcessSample = DateTime.MinValue;

    private readonly string _cpuName;
    private readonly string _osName;

    public event Action<SystemSnapshot>? Updated;

    public SystemSnapshot? Current { get; private set; }

    public SystemMonitor()
    {
        _dispatcher = Dispatcher.CurrentDispatcher;
        _cpuName = ReadCpuName();
        _osName = ReadOsName();
        (_gpuName, _gpuTotalGb) = ReadGpuInfo();
        _gpuCounter = new GpuCounter();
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
    /// Samples on a worker thread so drive, GPU and process probes never block the UI thread.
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
        var (gpuPercent, gpuUsedGb) = _gpuCounter.Sample();
        var processes = ReadProcesses();

        _samples++;
        if (_samples == 2)
        {
            // The first CPU reading is always a baseline. On the second sample, fill the
            // chart with the current reading so the line spans the card from the start.
            Array.Fill(_cpuHistory, cpu);
            Array.Fill(_ramHistory, ramPercent);
        }
        else
        {
            Push(_cpuHistory, cpu);
            Push(_ramHistory, ramPercent);
        }

        var totalGpu = _gpuTotalGb > 0 ? _gpuTotalGb : 0;
        if (totalGpu > 0)
        {
            gpuUsedGb = Math.Min(gpuUsedGb, totalGpu);
        }

        return new SystemSnapshot(
            cpu,
            ramPercent,
            ramUsed,
            ramTotal,
            Math.Clamp(gpuPercent, 0, 100),
            gpuUsedGb,
            totalGpu,
            _gpuName,
            TimeSpan.FromMilliseconds(Environment.TickCount64),
            _cpuName,
            Environment.ProcessorCount,
            _osName,
            (double[])_cpuHistory.Clone(),
            (double[])_ramHistory.Clone(),
            processes);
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

    private IReadOnlyList<ProcessSample> ReadProcesses()
    {
        var result = new List<ProcessSample>();
        try
        {
            var now = DateTime.UtcNow;
            var elapsed = _lastProcessSample == DateTime.MinValue ? 0 : (now - _lastProcessSample).TotalSeconds;
            var cores = Math.Max(1, Environment.ProcessorCount);

            var cpuByName = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            var memByName = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            var countByName = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            foreach (var process in Process.GetProcesses())
            {
                try
                {
                    var name = process.ProcessName;
                    if (name.Length == 0 || name.Equals("Idle", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    long cpu = 0;
                    try { cpu = process.TotalProcessorTime.Ticks; } catch { }
                    long mem = 0;
                    try { mem = process.WorkingSet64; } catch { }

                    cpuByName[name] = cpuByName.TryGetValue(name, out var c) ? c + cpu : cpu;
                    memByName[name] = memByName.TryGetValue(name, out var m) ? m + mem : mem;
                    countByName[name] = countByName.TryGetValue(name, out var n) ? n + 1 : 1;
                }
                catch
                {
                    // A process can exit at any time. Skip it.
                }
                finally
                {
                    process.Dispose();
                }
            }

            foreach (var pair in cpuByName)
            {
                var percent = 0.0;
                if (elapsed > 0.2 && _lastProcessCpu.TryGetValue(pair.Key, out var previous))
                {
                    var delta = Math.Max(0, pair.Value - previous);
                    percent = delta / (elapsed * cores * 10_000_000.0) * 100.0;
                }

                result.Add(new ProcessSample(
                    pair.Key,
                    Math.Clamp(percent, 0, 100),
                    memByName[pair.Key] / 1048576.0,
                    countByName[pair.Key]));
            }

            _lastProcessCpu.Clear();
            foreach (var pair in cpuByName)
            {
                _lastProcessCpu[pair.Key] = pair.Value;
            }
            _lastProcessSample = now;

            return result
                .OrderByDescending(p => p.CpuPercent)
                .ThenByDescending(p => p.MemoryMb)
                .Take(9)
                .ToList();
        }
        catch
        {
            return result;
        }
    }

    private static (string Name, double TotalGb) ReadGpuInfo()
    {
        var bestName = "Graphics";
        var bestGb = 0.0;
        try
        {
            using var baseKey = Registry.LocalMachine.OpenSubKey(
                @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
            if (baseKey is null)
            {
                return (bestName, 0);
            }

            foreach (var name in baseKey.GetSubKeyNames())
            {
                if (name.Length != 4 || !name.All(char.IsDigit))
                {
                    continue;
                }

                using var key = baseKey.OpenSubKey(name);
                if (key is null)
                {
                    continue;
                }

                var desc = (key.GetValue("DriverDesc") as string ?? string.Empty).Trim();
                if (desc.Length == 0
                    || desc.Contains("Basic Display", StringComparison.OrdinalIgnoreCase)
                    || desc.Contains("Remote Display", StringComparison.OrdinalIgnoreCase)
                    || desc.Contains("Indirect Display", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var gb = 0.0;
                var qw = key.GetValue("HardwareInformation.qwMemorySize");
                if (qw is long qlong && qlong > 0)
                {
                    gb = qlong / 1073741824.0;
                }
                else if (qw is int qint && qint > 0)
                {
                    gb = (uint)qint / 1073741824.0;
                }
                else if (key.GetValue("HardwareInformation.MemorySize") is byte[] { Length: >= 4 } mem)
                {
                    gb = BitConverter.ToUInt32(mem, 0) / 1073741824.0;
                }

                if (gb > 128)
                {
                    gb = 0;
                }

                if (gb > bestGb || (bestGb <= 0 && bestName == "Graphics"))
                {
                    bestName = desc;
                    bestGb = Math.Max(0, gb);
                }
            }
        }
        catch
        {
            // Keep the generic name.
        }

        return (bestName, bestGb);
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

    /// <summary>Reads the Windows GPU performance counters (engine load and dedicated memory).</summary>
    private sealed class GpuCounter
    {
        private const uint PdhFmtDouble = 0x00000200;
        private const uint PdhMoreData = 0x800007D2;

        private IntPtr _query;
        private IntPtr _engine;
        private IntPtr _memory;
        private bool _available;

        public GpuCounter()
        {
            if (!OperatingSystem.IsWindows())
            {
                return;
            }

            try
            {
                if (PdhOpenQuery(null, IntPtr.Zero, out _query) != 0)
                {
                    return;
                }

                var engineOk = PdhAddEnglishCounter(_query, @"\GPU Engine(*)\Utilization Percentage", IntPtr.Zero, out _engine) == 0;
                var memoryOk = PdhAddEnglishCounter(_query, @"\GPU Adapter Memory(*)\Dedicated Usage", IntPtr.Zero, out _memory) == 0;
                _available = engineOk || memoryOk;
                if (!_available)
                {
                    Close();
                }
            }
            catch
            {
                Close();
            }
        }

        public (double Percent, double UsedGb) Sample()
        {
            if (!_available)
            {
                return (0, 0);
            }

            if (PdhCollectQueryData(_query) != 0)
            {
                return (0, 0);
            }

            var load = 0.0;
            var usedGb = 0.0;

            if (_engine != IntPtr.Zero)
            {
                // Group instances by engine type (3D, Copy, VideoDecode...) and take the busiest one,
                // like Task Manager does for GPU usage.
                var groups = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
                foreach (var (instance, value) in ReadArray(_engine))
                {
                    var marker = instance.IndexOf("engtype_", StringComparison.OrdinalIgnoreCase);
                    var type = marker >= 0 ? instance[(marker + 8)..] : instance;
                    groups[type] = groups.TryGetValue(type, out var sum) ? sum + value : value;
                }
                if (groups.Count > 0)
                {
                    load = groups.Values.Max();
                }
                load = Math.Clamp(load, 0, 100);
            }

            if (_memory != IntPtr.Zero)
            {
                var bytes = 0.0;
                foreach (var (_, value) in ReadArray(_memory))
                {
                    bytes += value;
                }
                usedGb = Math.Max(0, bytes) / 1073741824.0;
            }

            return (load, usedGb);
        }

        private static List<(string Name, double Value)> ReadArray(IntPtr counter)
        {
            var result = new List<(string, double)>();
            uint size = 0;
            uint count = 0;
            var status = PdhGetFormattedCounterArray(counter, PdhFmtDouble, ref size, ref count, IntPtr.Zero);
            if (status != PdhMoreData || size == 0 || count == 0)
            {
                return result;
            }

            var buffer = Marshal.AllocHGlobal((int)size);
            try
            {
                status = PdhGetFormattedCounterArray(counter, PdhFmtDouble, ref size, ref count, buffer);
                if (status != 0)
                {
                    return result;
                }

                var stride = IntPtr.Size == 8 ? 24 : 16;
                var valueOffset = IntPtr.Size == 8 ? 16 : 8;
                for (var i = 0; i < count; i++)
                {
                    var item = buffer + i * stride;
                    var namePointer = Marshal.ReadIntPtr(item);
                    var cstatus = unchecked((uint)Marshal.ReadInt32(item, IntPtr.Size));
                    if (cstatus > 1)
                    {
                        continue;
                    }

                    var name = Marshal.PtrToStringUni(namePointer) ?? string.Empty;
                    var value = BitConverter.Int64BitsToDouble(Marshal.ReadInt64(item, valueOffset));
                    if (double.IsNaN(value) || double.IsInfinity(value))
                    {
                        continue;
                    }
                    result.Add((name, value));
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }

            return result;
        }

        private void Close()
        {
            if (_query != IntPtr.Zero)
            {
                try { PdhCloseQuery(_query); } catch { }
                _query = IntPtr.Zero;
            }
            _engine = IntPtr.Zero;
            _memory = IntPtr.Zero;
            _available = false;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct FileTime
        {
            public uint Low;
            public uint High;
        }

        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        private static extern uint PdhOpenQuery(string? dataSource, IntPtr userData, out IntPtr query);

        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        private static extern uint PdhAddEnglishCounter(IntPtr query, string path, IntPtr userData, out IntPtr counter);

        [DllImport("pdh.dll")]
        private static extern uint PdhCollectQueryData(IntPtr query);

        [DllImport("pdh.dll")]
        private static extern uint PdhGetFormattedCounterArray(IntPtr counter, uint format, ref uint bufferSize, ref uint itemCount, IntPtr buffer);

        [DllImport("pdh.dll")]
        private static extern uint PdhCloseQuery(IntPtr query);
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
