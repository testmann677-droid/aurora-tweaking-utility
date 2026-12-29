using System.IO;
using System.Management;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using AuroraTweaks.Core.Insights;
using AuroraTweaks.Core.Providers;
using Microsoft.Win32;

namespace AuroraTweakingUtility.Services;

public sealed record DetectedComponent(
    string Id,
    string Title,
    string Icon,
    string Model,
    string Detail,
    double Score,
    string Verdict,
    string Why,
    string? Vendor = null);

public sealed record HardwareReport(IReadOnlyList<DetectedComponent> Components, DateTime SampledAtUtc);

/// <summary>Reads the real CPU, GPU, memory, system drive and network adapter, then scores each one.</summary>
public sealed class HardwareProbe
{
    private sealed record CacheDto(DetectedComponent[] Components, DateTime SampledAtUtc);

    private static readonly string CachePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AuroraTweakingUtility",
        "hardware-cache.json");

    private static bool _cacheLoaded;
    private static HardwareReport? _cached;

    /// <summary>The last saved hardware report, so Quick Setup shows the parts at once.</summary>
    public static HardwareReport? Cached
    {
        get
        {
            EnsureCacheLoaded();
            return _cached;
        }
    }

    private static void EnsureCacheLoaded()
    {
        if (_cacheLoaded)
        {
            return;
        }
        _cacheLoaded = true;
        try
        {
            if (!File.Exists(CachePath))
            {
                return;
            }
            var dto = JsonSerializer.Deserialize<CacheDto>(File.ReadAllText(CachePath));
            if (dto?.Components is { Length: > 0 })
            {
                _cached = new HardwareReport(dto.Components, dto.SampledAtUtc);
            }
        }
        catch
        {
            // A broken cache is ignored. A new scan replaces it.
        }
    }

    public static void SaveCache(HardwareReport report)
    {
        try
        {
            var dir = Path.GetDirectoryName(CachePath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }
            var dto = new CacheDto(report.Components.ToArray(), report.SampledAtUtc);
            File.WriteAllText(CachePath, JsonSerializer.Serialize(dto));
            _cached = report;
            _cacheLoaded = true;
        }
        catch
        {
            // The cache is an optimization only.
        }
    }

    public async Task<HardwareReport> ProbeAsync()
    {
        var wmiTask = Task.Run(ProbeWmi);
        var storageTask = Task.Run(ProbeStorage);
        var networkTask = Task.Run(ProbeNetwork);
        // Stay on the worker thread for scoring and text formatting; the caller returns to the
        // UI thread when its own await completes, so no formatting work blocks a frame.
        await Task.WhenAll(wmiTask, storageTask, networkTask).ConfigureAwait(false);

        var wmi = wmiTask.Result;
        var storage = storageTask.Result;
        var network = networkTask.Result;

        var cpuScore = ComponentScorer.ScoreCpu(wmi.Cpu);
        var gpuScore = ComponentScorer.ScoreGpu(wmi.Gpu);
        var ramScore = ComponentScorer.ScoreRam(wmi.Ram);
        var storageScore = ComponentScorer.ScoreStorage(storage);
        var networkScore = ComponentScorer.ScoreNetwork(network);

        var cpuModel = CleanName(wmi.Cpu.Name);
        var cpuDetail = $"{wmi.Cpu.Cores} cores · {Math.Max(wmi.Cpu.Threads, wmi.Cpu.Cores)} threads"
                        + (wmi.Cpu.MaxClockGhz > 0.2 ? $" · up to {wmi.Cpu.MaxClockGhz:0.0} GHz" : string.Empty);

        var gpuModel = CleanName(wmi.Gpu.Name);
        var integrated = gpuScore.Verdict.Contains("integrated", StringComparison.OrdinalIgnoreCase) || gpuScore.Score <= 2.0;
        var gpuDetail = wmi.Gpu.VramGb >= 1 && !integrated
            ? $"{wmi.Gpu.VramGb:0.#} GB VRAM{(wmi.Gpu.IsMobile ? " · laptop GPU" : string.Empty)}"
            : integrated ? "Integrated graphics" : "Dedicated graphics";

        var ramDetail = $"{wmi.Ram.TotalGb:0.#} GB {wmi.Ram.MemoryType} · {(wmi.Ram.SpeedMhz > 0 ? $"{wmi.Ram.SpeedMhz} MT/s" : "speed unknown")}"
                        + (wmi.Ram.Modules > 0 ? $" · {wmi.Ram.Modules} module{(wmi.Ram.Modules == 1 ? string.Empty : "s")}" : string.Empty);

        var kind = storage.MediaType.Contains("NVMe", StringComparison.OrdinalIgnoreCase)
            ? "NVMe SSD"
            : storage.MediaType.Equals("SSD", StringComparison.OrdinalIgnoreCase)
                ? (storage.BusType.Contains("SATA", StringComparison.OrdinalIgnoreCase) ? "SATA SSD" : "SSD")
                : storage.MediaType.Equals("HDD", StringComparison.OrdinalIgnoreCase)
                    ? "Hard drive"
                    : storage.MediaType;
        var storageModel = string.IsNullOrWhiteSpace(storage.Model) ? "System drive" : CleanName(storage.Model);
        var storageDetail = $"{storage.SizeGb:0} GB {kind} · {storage.FreePercent:0}% free";

        var netModel = string.IsNullOrWhiteSpace(network.Name) ? "No active adapter" : CleanName(network.Name);
        var netDetail = network.Kind.Equals("None", StringComparison.OrdinalIgnoreCase)
            ? "Not connected"
            : $"{network.Kind} · {(network.LinkMbps >= 1 ? $"{network.LinkMbps:0.#} Mbps link" : "link speed unknown")}";

        var components = new[]
        {
            new DetectedComponent("cpu", "CPU", "cpu", cpuModel, cpuDetail, cpuScore.Score, cpuScore.Verdict, cpuScore.Why),
            new DetectedComponent("gpu", "Graphics card", "gpu", gpuModel, gpuDetail, gpuScore.Score, gpuScore.Verdict, gpuScore.Why, DetectVendor(wmi.Gpu.Name)),
            new DetectedComponent("ram", "Memory", "ram", $"{wmi.Ram.TotalGb:0.#} GB {wmi.Ram.MemoryType}", ramDetail, ramScore.Score, ramScore.Verdict, ramScore.Why),
            new DetectedComponent("storage", "Storage", "disk", storageModel, storageDetail, storageScore.Score, storageScore.Verdict, storageScore.Why),
            new DetectedComponent("network", "Network", "network", netModel, netDetail, networkScore.Score, networkScore.Verdict, networkScore.Why),
        };

        return new HardwareReport(components, DateTime.UtcNow);
    }

    // ------------------------------------------------------------------ WMI: CPU, GPU, RAM

    private sealed record WmiFacts(CpuFacts Cpu, GpuFacts Gpu, RamFacts Ram);

    private static WmiFacts ProbeWmi()
    {
        var cpu = ReadCpu();
        var gpu = ReadGpu();
        var ram = ReadRam();
        return new WmiFacts(cpu, gpu, ram);
    }

    private static CpuFacts ReadCpu()
    {
        var name = string.Empty;
        var cores = 0;
        var threads = 0;
        var mhz = 0;
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Name, NumberOfCores, NumberOfLogicalProcessors, MaxClockSpeed FROM Win32_Processor");
            foreach (var item in searcher.Get())
            {
                using var obj = (ManagementObject)item;
                name = Convert.ToString(obj["Name"])?.Trim() ?? string.Empty;
                cores = ToInt(obj["NumberOfCores"]);
                threads = ToInt(obj["NumberOfLogicalProcessors"]);
                mhz = ToInt(obj["MaxClockSpeed"]);
                if (name.Length > 0) break;
            }
        }
        catch
        {
            // Fall through to the registry and Environment values.
        }

        if (name.Length == 0)
        {
            try
            {
                name = Registry.GetValue(
                    @"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0",
                    "ProcessorNameString", null) as string ?? string.Empty;
            }
            catch
            {
                name = string.Empty;
            }
        }

        if (name.Length == 0) name = "Unknown processor";
        if (threads <= 0) threads = Environment.ProcessorCount;
        if (cores <= 0) cores = Math.Max(1, threads / 2);
        return new CpuFacts(name, cores, threads, mhz / 1000.0);
    }

    private static GpuFacts ReadGpu()
    {
        var best = new GpuFacts("Unknown graphics", 0, false);
        var bestScore = -1.0;
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Name, AdapterRAM FROM Win32_VideoController");
            foreach (var item in searcher.Get())
            {
                using var obj = (ManagementObject)item;
                var name = Convert.ToString(obj["Name"])?.Trim() ?? string.Empty;
                if (name.Length == 0) continue;

                var raw = ToULong(obj["AdapterRAM"]);
                double vram = raw / 1073741824.0;
                if (vram > 32 || vram < 0.05) vram = 0;
                // AdapterRAM is a 32-bit field and often pins at 4 GB for larger cards. Treat that as unknown.
                if (raw >= 4_000_000_000UL) vram = 0;

                var lower = name.ToLowerInvariant();
                var mobile = lower.Contains("laptop") || lower.Contains("max-q") || lower.Contains("mobile");
                var candidate = new GpuFacts(name, vram, mobile);
                var score = ComponentScorer.ScoreGpu(candidate).Score;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = candidate;
                }
            }
        }
        catch
        {
            // Keep the fallback adapter facts.
        }

        return best;
    }

    private static RamFacts ReadRam()
    {
        double totalGb = 0;
        var modules = 0;
        var speed = 0;
        var type = "Unknown";
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Capacity, Speed, ConfiguredClockSpeed, SMBIOSMemoryType FROM Win32_PhysicalMemory");
            foreach (var item in searcher.Get())
            {
                using var obj = (ManagementObject)item;
                modules++;
                totalGb += ToULong(obj["Capacity"]) / 1073741824.0;
                var configured = ToInt(obj["ConfiguredClockSpeed"]);
                var reported = ToInt(obj["Speed"]);
                speed = Math.Max(speed, Math.Max(configured, reported));
                var smbios = ToInt(obj["SMBIOSMemoryType"]);
                if (smbios > 0)
                {
                    type = MemoryTypeName(smbios);
                }
            }
        }
        catch
        {
            // Fall through to the API total.
        }

        if (totalGb <= 0)
        {
            try
            {
                var memory = new MemoryStatusEx();
                if (GlobalMemoryStatusEx(memory))
                {
                    totalGb = memory.ullTotalPhys / 1073741824.0;
                }
            }
            catch
            {
                totalGb = 0;
            }
        }

        return new RamFacts(totalGb, modules, speed, type);
    }

    // ------------------------------------------------------------------ Storage

    private static StorageFacts ProbeStorage()
    {
        var root = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
        double sizeGb = 0;
        double freePercent = 0;
        try
        {
            var drive = new DriveInfo(root);
            if (drive.IsReady && drive.TotalSize > 0)
            {
                sizeGb = drive.TotalSize / 1073741824.0;
                freePercent = 100.0 * drive.AvailableFreeSpace / drive.TotalSize;
            }
        }
        catch
        {
            // Keep zero values.
        }

        var model = string.Empty;
        var media = "Unknown";
        var bus = "Unknown";

        // Fast WMI query with no PowerShell process. MSFT_PhysicalDisk gives the real media type.
        try
        {
            using var searcher = new ManagementObjectSearcher(
                @"root\Microsoft\Windows\Storage",
                "SELECT FriendlyName, MediaType, BusType, Size FROM MSFT_PhysicalDisk");
            ulong bestSize = 0;
            foreach (var item in searcher.Get())
            {
                using var obj = (ManagementObject)item;
                var size = ToULong(obj["Size"]);
                var name = Convert.ToString(obj["FriendlyName"])?.Trim() ?? string.Empty;
                if (name.Length == 0)
                {
                    continue;
                }
                if (string.IsNullOrEmpty(model) || size > bestSize)
                {
                    bestSize = size;
                    model = name;
                    var candidateMedia = NormalizeMedia(Convert.ToString(obj["MediaType"]));
                    var candidateBus = NormalizeBus(Convert.ToString(obj["BusType"]));
                    if (candidateMedia != "Unknown") media = candidateMedia;
                    if (candidateBus != "Unknown") bus = candidateBus;
                }
            }
        }
        catch
        {
            // Fall through to Win32_DiskDrive and the registry hint.
        }

        if (string.IsNullOrWhiteSpace(model))
        {
            try
            {
                using var searcher = new ManagementObjectSearcher("SELECT Model, Size FROM Win32_DiskDrive");
                ulong bestSize = 0;
                foreach (var item in searcher.Get())
                {
                    using var obj = (ManagementObject)item;
                    var candidate = Convert.ToString(obj["Model"])?.Trim();
                    if (string.IsNullOrWhiteSpace(candidate)) continue;
                    var size = ToULong(obj["Size"]);
                    if (string.IsNullOrEmpty(model) || size > bestSize)
                    {
                        bestSize = size;
                        model = candidate;
                    }
                }
            }
            catch
            {
                // Keep the generic name.
            }
        }

        if (media == "Unknown")
        {
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\disk\Enum");
                var hint = Convert.ToString(key?.GetValue("0")) ?? string.Empty;
                if (hint.Contains("NVME", StringComparison.OrdinalIgnoreCase))
                {
                    media = "SSD";
                    bus = "NVMe";
                }
                else if (hint.Contains("SSD", StringComparison.OrdinalIgnoreCase))
                {
                    media = "SSD";
                }
                else if (hint.Contains("USBSTOR", StringComparison.OrdinalIgnoreCase))
                {
                    bus = "USB";
                }
            }
            catch
            {
                // Leave as unknown.
            }
        }

        if (media == "SSD" && bus == "Unknown")
        {
            bus = "SATA";
        }

        return new StorageFacts(model, media, bus, sizeGb, freePercent);
    }

    // ------------------------------------------------------------------ Network

    private static NetworkFacts ProbeNetwork()
    {
        try
        {
            NetworkInterface? best = null;
            var bestKind = "None";
            double bestRank = -1;
            var bestMbps = 0.0;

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

                var description = nic.Description ?? string.Empty;
                var upper = description.ToUpperInvariant();
                if (upper.Contains("VIRTUAL") || upper.Contains("HYPER-V") || upper.Contains("VMWARE") || upper.Contains("VIRTUALBOX") ||
                    upper.Contains("TAP-") || upper.Contains("WINTUN") || upper.Contains("VPN") || upper.Contains("WAN MINIPORT") ||
                    upper.Contains("BLUETOOTH") || upper.Contains("LOOPBACK") || upper.Contains("PSEUDO") || upper.Contains("KERNEL DEBUG") ||
                    upper.Contains("NPCAP"))
                {
                    continue;
                }

                var kind = nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211
                    ? "Wi-Fi"
                    : nic.NetworkInterfaceType is NetworkInterfaceType.Ethernet or NetworkInterfaceType.GigabitEthernet or NetworkInterfaceType.FastEthernetT or NetworkInterfaceType.FastEthernetFx or NetworkInterfaceType.Ethernet3Megabit
                        ? "Ethernet"
                        : "Other";
                var mbps = nic.Speed > 0 ? nic.Speed / 1_000_000.0 : 0;
                var rank = kind == "Ethernet" ? 10_000 + mbps : kind == "Wi-Fi" ? 5_000 + mbps : 1_000 + mbps;
                if (rank > bestRank)
                {
                    bestRank = rank;
                    best = nic;
                    bestKind = kind;
                    bestMbps = mbps;
                }
            }

            return best is null
                ? new NetworkFacts(string.Empty, "None", 0)
                : new NetworkFacts(best.Description ?? "Network adapter", bestKind, bestMbps);
        }
        catch
        {
            return new NetworkFacts(string.Empty, "None", 0);
        }
    }

    // ------------------------------------------------------------------ helpers

    private static string DetectVendor(string? name)
    {
        var upper = (name ?? string.Empty).ToUpperInvariant();
        if (upper.Contains("NVIDIA") || upper.Contains("GEFORCE") || upper.Contains("QUADRO")) return "NVIDIA";
        if (upper.Contains("AMD") || upper.Contains("RADEON")) return "AMD";
        if (upper.Contains("INTEL")) return "Intel";
        return string.Empty;
    }

    private static string NormalizeMedia(string? raw)
    {
        var text = (raw ?? string.Empty).Trim();
        return text.ToUpperInvariant() switch
        {
            "" or "0" or "UNSPECIFIED" => "Unknown",
            "3" or "HDD" => "HDD",
            "4" or "SSD" => "SSD",
            "5" or "SCM" => "SSD",
            _ => text.ToUpperInvariant() switch
            {
                var t when t.Contains("SSD") => "SSD",
                var t when t.Contains("HDD") => "HDD",
                _ => "Unknown"
            }
        };
    }

    private static string NormalizeBus(string? raw)
    {
        var text = (raw ?? string.Empty).Trim();
        return text.ToUpperInvariant() switch
        {
            "" or "0" => "Unknown",
            "17" or "NVME" => "NVMe",
            "11" or "SATA" => "SATA",
            "7" or "USB" => "USB",
            "8" or "RAID" => "RAID",
            "10" or "SAS" => "SAS",
            "19" or "MMC" => "eMMC",
            _ => text
        };
    }

    private static string MemoryTypeName(int smbios) => smbios switch
    {
        20 => "DDR",
        21 => "DDR2",
        22 => "DDR2",
        24 => "DDR3",
        26 => "DDR4",
        27 or 28 or 29 or 30 or 35 or 36 => "LPDDR",
        34 => "DDR5",
        _ => "Unknown"
    };

    private static string CleanName(string? name)
    {
        var text = name ?? string.Empty;
        text = Regex.Replace(text, @"\((R|TM)\)", string.Empty, RegexOptions.IgnoreCase);
        text = Regex.Replace(text, @"\s+CPU\s+@.*$", string.Empty, RegexOptions.IgnoreCase);
        text = Regex.Replace(text, @"\s+@\s+\d.*$", string.Empty, RegexOptions.IgnoreCase);
        text = Regex.Replace(text, @"\s+Processor\b", string.Empty, RegexOptions.IgnoreCase);
        text = Regex.Replace(text, @"^(Intel|AMD)\s+", string.Empty, RegexOptions.IgnoreCase);
        text = Regex.Replace(text, @"\s+", " ").Trim();
        return text.Length > 48 ? text[..48] + "…" : text;
    }

    private static int ToInt(object? value)
    {
        try
        {
            return value is null ? 0 : Convert.ToInt32(value);
        }
        catch
        {
            return 0;
        }
    }

    private static ulong ToULong(object? value)
    {
        try
        {
            return value is null ? 0 : Convert.ToUInt64(value);
        }
        catch
        {
            return 0;
        }
    }

    private static string GetString(JsonElement element, string property)
    {
        if (!element.TryGetProperty(property, out var value)) return string.Empty;
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString() ?? string.Empty,
            JsonValueKind.Number => value.GetRawText(),
            _ => string.Empty
        };
    }

    private static double GetDouble(JsonElement element, string property)
    {
        if (!element.TryGetProperty(property, out var value)) return 0;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var number)) return number;
        if (value.ValueKind == JsonValueKind.String && double.TryParse(value.GetString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var parsed)) return parsed;
        return 0;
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
    private static extern bool GlobalMemoryStatusEx([In, Out] MemoryStatusEx buffer);
}
