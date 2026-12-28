namespace AuroraTweaks.Core.Insights;

public enum OptimizeTier
{
    Safe = 0,
    Moderate = 1,
    Maximum = 2
}

/// <summary>
/// One optimization bundle. Keys in <see cref="ModerateKeys"/> and <see cref="MaximumKeys"/>
/// are additions on top of the lower tiers. Keys for one component are unique across tiers.
/// </summary>
public sealed record OptimizationPlan(
    string Id,
    string Title,
    IReadOnlyList<string> SafeKeys,
    IReadOnlyList<string> ModerateKeys,
    IReadOnlyList<string> MaximumKeys,
    string SafeName,
    string ModerateName,
    string MaximumName,
    string SafeSummary,
    string ModerateSummary,
    string MaximumSummary,
    string? ModerateWarning,
    string MaxWarning)
{
    public IReadOnlyList<string> AddedKeys(OptimizeTier tier) => tier switch
    {
        OptimizeTier.Safe => SafeKeys,
        OptimizeTier.Moderate => ModerateKeys,
        _ => MaximumKeys
    };
}

/// <summary>
/// The tweak sets behind Quick Setup components and the Debloat "Optimize apps" action.
/// Quick Setup applies every key in a tier; the user can turn any tweak off again.
/// </summary>
public static class OptimizationBundles
{
    public static readonly OptimizationPlan Cpu = new(
        "cpu", "CPU",
        SafeKeys:
        [
            "perf.mmcss-game-scheduling",
            "perf.mmcss-game-gpu-priority",
            "perf.mmcss-system-responsiveness",
            "perf.enable-global-timer-resolution",
            "perf.enable-game-mode",
            "perf.disable-windows-animations",
            "perf.disable-transparency",
            "perf.disable-taskbar-thumbnail-previews",
            "perf.reduce-menu-show-delay",
            "perf.disable-startup-delay",
            "perf.disable-background-apps",
            "perf.disable-store-auto-updates",
        ],
        ModerateKeys:
        [
            "perf.win32-priority-separation",
            "perf.ntfs-memory-usage",
            "perf.disable-ntfs-last-access",
            "perf.disable-core-parking",
            "perf.disable-cpu-idle-states",
            "perf.install-timer-resolution-holder",
            "perf.disable-memory-compression",
            "perf.disable-fullscreen-optimizations",
            "perf.disable-power-throttling",
            "power.processor-min-state-100-ac",
            "power.aggressive-processor-boost",
            "power.active-cooling-policy",
        ],
        MaximumKeys:
        [
            "perf.disable-dynamic-tick",
            "perf.disable-vbs",
            "perf.disable-core-isolation",
            "perf.disable-spectre-meltdown-mitigations",
            "power.disable-sleep-ac",
        ],
        SafeName: "Safe", ModerateName: "Moderate", MaximumName: "Maximum",
        SafeSummary: "Only tweaks that never break features, raise heat or weaken security.",
        ModerateSummary: "Adds real speed settings: all cores awake, high clocks, lower latency. Runs hotter and uses more power.",
        MaximumSummary: "Everything, including the risky CPU tweaks. Read the warning before you apply.",
        ModerateWarning: "Moderate keeps every core awake and at high clock on AC. Idle temperatures, fan noise and power draw go up; laptops drain faster on battery.",
        MaxWarning: "Maximum also turns off CPU security protections: VBS, memory integrity and the Spectre/Meltdown software mitigations. Some anti-cheat and virtualisation features may stop working, and the PC is less safe against malware. A fixed timer tick raises idle power use and can break hibernation. Expect more heat, louder fans and a real security trade-off. Do not use this on a work, school or shared PC.");

    public static readonly OptimizationPlan Gpu = new(
        "gpu", "Graphics card",
        SafeKeys:
        [
            "perf.disable-game-dvr",
            "perf.disable-game-bar",
            "perf.disable-fullscreen-optimizations",
            "perf.disable-mouse-acceleration",
            "ux.disable-window-animations",
            "ux.disable-taskbar-animations",
        ],
        ModerateKeys:
        [
            "perf.enable-hags",
            "gpu.amd-disable-ulps",
            "gpu.amd-disable-video-clock-gating",
            "gpu.amd-disable-aspm",
            "gpu.nvidia-disable-async-pstates",
            "gpu.nvidia-enable-preemption",
            "gpu.amd-enable-compute-preemption",
            "gpu.intel-disable-async-flips",
            "gpu.intel-disable-adaptive-vsync",
            "gpu.tdr-delay",
            "gpu.tdr-ddi-delay",
        ],
        MaximumKeys:
        [
            "gpu.amd-disable-power-gating",
            "gpu.nvidia-disable-dynamic-pstate",
            "gpu.msi-mode-display",
        ],
        SafeName: "Safe", ModerateName: "Moderate", MaximumName: "Maximum",
        SafeSummary: "Turns off capture overlays and fullscreen optimisations. No hardware risk.",
        ModerateSummary: "Adds GPU scheduling, vendor latency tweaks and longer driver timeouts. The card idles warmer.",
        MaximumSummary: "Everything, including power-state and interrupt tweaks that can destabilise the card. Read the warning.",
        ModerateWarning: "Moderate keeps the GPU and its PCIe link out of low-power states. Idle power draw, fan noise and laptop battery drain go up.",
        MaxWarning: "Maximum stops the graphics card from dropping to low-power states and switches it to MSI interrupts. Idle temperatures, fan noise and power draw go up sharply. Laptops can overheat or throttle, and some systems get audio crackle, driver timeouts or a black screen until you revert. Save your work before you continue.");

    public static readonly OptimizationPlan Memory = new(
        "ram", "Memory",
        SafeKeys:
        [
            "perf.disable-edge-background-mode",
            "perf.disable-edge-startup-boost",
            "task.startupapptask.disabled",
            "privacy.disable-app-launch-tracking",
            "privacy.disable-activity-history",
            "privacy.disable-feedback-requests",
            "privacy.disable-handwriting-sharing",
        ],
        ModerateKeys:
        [
            "perf.disable-memory-compression",
            "perf.disable-prefetch-superfetch",
            "svc.sysmain.disabled",
            "perf.disable-background-apps",
            "perf.disable-store-auto-updates",
            "task.regidlebackup.disabled",
        ],
        MaximumKeys:
        [
            "perf.disable-vbs",
            "perf.disable-core-isolation",
            "privacy.disable-recall",
            "debloat.recall-feature",
        ],
        SafeName: "Safe", ModerateName: "Moderate", MaximumName: "Maximum",
        SafeSummary: "Stops browser background apps and startup tracking. No trade-offs.",
        ModerateSummary: "Frees RAM by turning off compression, prefetch and background apps. Low-RAM PCs can stutter.",
        MaximumSummary: "Everything, including two security features. Read the warning before you apply.",
        ModerateWarning: "Moderate disables memory compression and SysMain. On PCs with 8 GB of RAM or less, apps can stutter or run out of memory under load.",
        MaxWarning: "Maximum turns off VBS and memory integrity, which weakens kernel and credential protection, and disables Recall. With memory compression off, PCs with 8 GB of RAM or less can stutter or run out of memory. Close heavy apps before you continue.");

    public static readonly OptimizationPlan Storage = new(
        "storage", "Storage",
        SafeKeys:
        [
            "power.disable-hard-disk-sleep",
            "task.regidlebackup.disabled",
            "task.silentcleanup.disabled",
        ],
        ModerateKeys:
        [
            "perf.disable-prefetch-superfetch",
            "svc.sysmain.disabled",
            "task.scheduleddefrag.disabled",
            "task.winsat.disabled",
            "power.disable-hibernation",
            "perf.disable-crash-dump",
            "perf.disable-auto-reboot-on-bugcheck",
            "perf.disable-ntfs-last-access",
            "perf.disable-8dot3-names",
            "perf.ntfs-memory-usage",
        ],
        MaximumKeys:
        [
            "svc.wsearch.disabled",
            "task.diskdiagnosticdatacollector.disabled",
        ],
        SafeName: "Safe", ModerateName: "Moderate", MaximumName: "Maximum",
        SafeSummary: "Stops drives parking while plugged in, plus the idle registry backup and automatic Disk Cleanup task.",
        ModerateSummary: "Cuts background disk work, removes hiberfil.sys and adds file system tweaks: no crash dumps, short names or last-access writes, plus more NTFS cache.",
        MaximumSummary: "Everything, including Windows Search indexing. Read the warning.",
        ModerateWarning: "Moderate turns off ScheduledDefrag (which includes the weekly SSD TRIM) and hibernation, stops crash dumps, 8.3 short names and last-access updates, and gives NTFS more cache memory. Older installers can fail, crash diagnosis loses its dump, and PCs with 8 GB of RAM or less lose free RAM. File system tweaks need a restart.",
        MaxWarning: "Maximum also turns off Windows Search indexing, so Start menu and File Explorer searches become slow and incomplete. Drive maintenance tasks are off: the SSD will not be trimmed automatically and hibernation is removed (hiberfil.sys is deleted). Crash dumps are off, so a blue screen gives no dump file. Temp files and error reports pile up until you clean them yourself. Every item can be turned back on below.");

    public static readonly OptimizationPlan Network = new(
        "network", "Network",
        SafeKeys:
        [
            "net.nagle-disable",
            "net.dns-cloudflare",
            "net.tcp-timestamps-disable",
            "net.tcp-chimney-disable",
            "perf.disable-network-throttling",
            "net.ephemeral-port-range",
            "net.pmtu-settings",
            "net.default-ttl-64",
            "net.tcp-heuristics-disable",
            "net.tcp-ecn-disable",
            "net.disable-teredo",
            "net.disable-6to4",
            "net.disable-isatap",
            "net.disable-llmnr",
            "net.disable-mdns",
            "net.disable-smart-name-resolution",
            "net.disable-wpad",
            "net.disable-icmp-redirects",
            "net.disable-source-routing",
            "net.disable-router-discovery",
        ],
        ModerateKeys:
        [
            "net.tcp-offload-disable",
            "net.tcp-rss-disable",
            "net.tcp-window-autotuning-off",
            "net.tcp-bbr2",
            "net.tcp-initial-rto",
            "net.lso-disable",
            "net.rsc-disable",
            "net.netbios-disable",
            "net.disable-dead-gateway-detect",
            "power.wireless-adapter-max-performance",
        ],
        MaximumKeys:
        [
            "net.disable-ipv6",
            "svc.lmhosts.disabled",
        ],
        SafeName: "Safe", ModerateName: "Moderate", MaximumName: "Maximum",
        SafeSummary: "Latency, DNS and privacy tweaks. Nothing stops working.",
        ModerateSummary: "Adds adapter offload, TCP window and Wi-Fi power tweaks. CPU load rises and older LAN devices may disappear.",
        MaximumSummary: "Everything, including disabling IPv6. Read the warning before you apply.",
        ModerateWarning: "Moderate turns off adapter offloads and receive-side scaling. CPU load rises and throughput can drop on 1 Gbps and faster links; older LAN devices may disappear once NetBIOS is off.",
        MaxWarning: "Maximum turns off IPv6 completely. Xbox Live, some VPNs, IPv6-only ISPs and some work networks can stop connecting, and the NetBIOS helper is disabled so older NAS drives and printers may vanish from the network. Disabling offloads puts more work on the CPU and can lower download speed. Revert anything below if something stops working.");

    /// <summary>Debloat page header action: remove the usual junk apps and background tasks.</summary>
    public static readonly OptimizationPlan Apps = new(
        "apps", "Optimize apps",
        SafeKeys:
        [
            "debloat.solitaire",
            "debloat.feedback-hub",
            "debloat.get-help",
            "debloat.get-started",
            "debloat.office-hub",
            "debloat.mixed-reality",
            "debloat.3d-viewer",
            "debloat.paint-3d",
            "debloat.power-automate",
            "debloat.xbox-app",
            "debloat.xbox-speech-overlay",
            "debloat.xbox-widget",
            "debloat.provisioned-xbox-app",
            "debloat.provisioned-solitaire",
            "debloat.provisioned-bing-news",
            "debloat.provisioned-bing-weather",
            "debloat.provisioned-teams",
            "debloat.provisioned-todo",
            "debloat.provisioned-power-automate",
        ],
        ModerateKeys:
        [
            "rixsm.debloat-apps",
            "debloat.bing-news",
            "debloat.bing-weather",
            "debloat.bing-search",
            "debloat.phone-link",
            "debloat.people",
            "debloat.cortana",
            "debloat.clipchamp",
            "debloat.teams-personal",
            "debloat.todo",
            "debloat.maps",
            "debloat.quick-assist",
            "debloat.family-safety",
            "debloat.onenote-uwp",
            "debloat.sticky-notes",
            "task.mapstoasttask.disabled",
            "task.mapsupdatetask.disabled",
            "task.xblgamesavetask.disabled",
            "task.xblgamesavetasklogon.disabled",
            "task.mediasharing.updatelibrary.disabled",
            "svc.diagtrack.disabled",
            "svc.dmwappushservice.disabled",
            "svc.retaildemo.disabled",
            "svc.wmpnetworksvc.disabled",
            "svc.mapsbroker.disabled",
            "svc.fax.disabled",
            "svc.phonesvc.disabled",
            "svc.tapisrv.disabled",
            "svc.semgrsvc.disabled",
            "svc.ajrouter.disabled",
            "svc.lfsvc.disabled",
            "privacy.disable-consumer-features",
            "privacy.disable-telemetry",
            "privacy.disable-advertising-id",
            "privacy.disable-tailored-experiences",
            "privacy.disable-feedback-requests",
            "task.appraiser.disabled",
            "task.programdataupdater.disabled",
            "task.startupapptask.disabled",
            "task.ceipconsolidator.disabled",
            "task.usbceip.disabled",
            "task.dmclient.disabled",
            "task.dmclientonscenariodownload.disabled",
            "task.autochkproxy.disabled",
            "privacy.disable-activity-history",
            "privacy.disable-cloud-content",
            "privacy.disable-app-launch-tracking",
        ],
        MaximumKeys:
        [
            "debloat.xbox-game-bar",
            "debloat.xbox-game-overlay",
            "debloat.xbox-identity-provider",
            "debloat.xbox-gaming-app",
            "debloat.copilot",
            "debloat.widgets",
            "debloat.dev-home",
            "debloat.outlook-new",
            "debloat.sound-recorder",
            "debloat.camera",
            "debloat.alarms-clock",
            "debloat.skype",
            "debloat.provisioned-copilot",
            "debloat.provisioned-xbox-game-bar",
            "debloat.provisioned-phone-link",
            "debloat.provisioned-widgets",
            "debloat.provisioned-clipchamp",
            "debloat.recall-feature",
            "privacy.disable-recall",
            "privacy.disable-copilot",
            "privacy.disable-online-speech",
            "svc.wersvc.disabled",
            "svc.sysmain.disabled",
            "svc.wsearch.disabled",
            "svc.trkwks.disabled",
            "svc.tabletinputservice.disabled",
            "svc.lmhosts.disabled",
            "svc.upnphost.disabled",
            "svc.ssdpsrv.disabled",
            "svc.fdrespub.disabled",
            "svc.xblauthmanager.disabled",
            "svc.xblgamesave.disabled",
            "svc.xboxnetapisvc.disabled",
            "svc.wpnservice.disabled",
            "svc.rmsvc.disabled",
            "svc.icssvc.disabled",
            "task.queuereporting.disabled",
            "task.winsat.disabled",
            "task.regidlebackup.disabled",
            "task.silentcleanup.disabled",
            "task.scheduleddefrag.disabled",
        ],
        SafeName: "Light", ModerateName: "Standard", MaximumName: "Aggressive",
        SafeSummary: "Obvious junk only: Solitaire, News, Weather, Feedback Hub, 3D Viewer, Clipchamp alternatives, Xbox legacy apps and their provisioned copies.",
        ModerateSummary: "Adds the apps and services most debloat scripts remove: telemetry, Cortana, Teams, Phone Link, Maps, Sticky Notes, Xbox save tasks and more.",
        MaximumSummary: "Everything, including Xbox sign-in, Game Pass, Widgets, Copilot, Outlook, search indexing and notifications. Read the warning.",
        ModerateWarning: "Standard removes apps some people use daily (News, Weather, Phone Link, People, Teams, Cortana, Clipchamp, Maps, Sticky Notes, OneNote) and disables telemetry services and scheduled tasks. Every item can be turned back on below.",
        MaxWarning: "Aggressive removes Xbox sign-in and Game Pass apps, Widgets, Copilot, Cortana, Outlook, Camera, Sound Recorder, Skype, search indexing, notifications and drive maintenance tasks. Some Store games will not start, Start search gets slow, and notifications stop. Removed apps can be reinstalled from the Microsoft Store; every item can be turned back on below.");

    public static IReadOnlyList<OptimizationPlan> Components { get; } = [Cpu, Gpu, Memory, Storage, Network];

    public static IReadOnlyList<OptimizationPlan> All { get; } = [Cpu, Gpu, Memory, Storage, Network, Apps];

    public static OptimizationPlan? Find(string id) =>
        All.FirstOrDefault(p => p.Id.Equals(id, StringComparison.OrdinalIgnoreCase));

    /// <summary>Effective keys for a tier: all keys from the lower tiers plus this tier's additions.</summary>
    public static IReadOnlyList<string> KeysFor(OptimizationPlan plan, OptimizeTier tier)
    {
        var raw = plan.AddedKeys(OptimizeTier.Safe)
            .Concat(tier >= OptimizeTier.Moderate ? plan.AddedKeys(OptimizeTier.Moderate) : [])
            .Concat(tier >= OptimizeTier.Maximum ? plan.AddedKeys(OptimizeTier.Maximum) : []);
        var result = new List<string>();
        foreach (var key in raw)
        {
            if (CatalogLayout.RixsmReplaces.TryGetValue(key, out var replacement))
            {
                if (replacement is not null && CatalogLayout.RixsmBundleReplacements.Contains(key))
                {
                    result.Add(replacement);
                }
                continue;
            }
            result.Add(key);
        }
        return result.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>Keys for a tier with vendor-specific GPU tweaks filtered to the detected GPU vendor.</summary>
    public static IReadOnlyList<string> KeysFor(OptimizationPlan plan, OptimizeTier tier, string? gpuVendor)
    {
        var keys = KeysFor(plan, tier);
        if (!plan.Id.Equals("gpu", StringComparison.OrdinalIgnoreCase))
        {
            return keys;
        }

        return keys.Where(key => MatchesGpuVendor(key, gpuVendor)).ToList();
    }

    public static bool MatchesGpuVendor(string key, string? vendor)
    {
        if (key.StartsWith("gpu.amd-", StringComparison.OrdinalIgnoreCase) || key.StartsWith("rixsm.amd-", StringComparison.OrdinalIgnoreCase))
            return string.Equals(vendor, "AMD", StringComparison.OrdinalIgnoreCase);
        if (key.StartsWith("gpu.nvidia-", StringComparison.OrdinalIgnoreCase) || key.StartsWith("rixsm.nvidia-", StringComparison.OrdinalIgnoreCase))
            return string.Equals(vendor, "NVIDIA", StringComparison.OrdinalIgnoreCase);
        if (key.StartsWith("gpu.intel-", StringComparison.OrdinalIgnoreCase))
            return string.Equals(vendor, "Intel", StringComparison.OrdinalIgnoreCase);
        return true;
    }
}
