namespace AuroraTweaks.Core.Insights;

/// <summary>
/// Which tab each tweak appears in, and the curated key lists used by Quick Setup.
/// The app builds its cards from these sets so a tweak is never lost between tabs.
/// </summary>
public static class CatalogLayout
{
    /// <summary>Tweaks that exist only as presets of another card and are never shown as cards.</summary>
    public static readonly IReadOnlySet<string> InternalKeys = Set(
        "power.use-balanced-plan",
        "power.use-high-performance-plan");

    /// <summary>Preset keys of the Aurora Performance Plan card, in preset order.</summary>
    public static readonly IReadOnlyList<string> PowerPlanPresets =
    [
        "power.aurora-powerplan",
        "power.use-high-performance-plan",
        "power.use-balanced-plan",
    ];

    public static readonly IReadOnlySet<string> PowerPlanPresetSet = Set(PowerPlanPresets.ToArray());

    public static readonly IReadOnlySet<string> GeneralCore = Set(
        "perf.disable-windows-animations",
        "perf.disable-transparency",
        "perf.disable-aero-peek",
        "perf.optimize-visual-effects",
        "perf.disable-aero-shake",
        "perf.disable-drag-full-windows",
        "perf.disable-startup-delay",
        "perf.reduce-menu-show-delay",
        "perf.disable-taskbar-thumbnail-previews",
        "perf.disable-edge-background-mode",
        "perf.disable-edge-startup-boost",
        "perf.disable-background-apps",
        "perf.disable-store-auto-updates",
        "perf.disable-prefetch-superfetch",
        "perf.disable-game-dvr",
        "perf.disable-game-bar",
        "perf.enable-game-mode",
        "perf.disable-mouse-acceleration",
        "perf.disable-sticky-keys-hotkey",
        "perf.disable-toggle-keys-hotkey",
        "perf.disable-filter-keys-hotkey");

    public static readonly IReadOnlySet<string> AdvancedSystem = Set(
        "perf.win32-priority-separation",
        "perf.disable-core-parking",
        "perf.disable-cpu-idle-states",
        "perf.install-timer-resolution-holder",
        "perf.enable-global-timer-resolution",
        "perf.disable-dynamic-tick",
        "perf.disable-memory-compression",
        "perf.enable-hags",
        "perf.disable-power-throttling",
        "perf.disable-fullscreen-optimizations",
        "perf.ifeo-valorant-priority",
        "perf.disable-crash-dump",
        "perf.disable-auto-reboot-on-bugcheck",
        "perf.disable-ntfs-last-access",
        "perf.disable-8dot3-names",
        "perf.ntfs-memory-usage",
        "perf.enable-long-paths");

    public static readonly IReadOnlySet<string> AdvancedGamingExtra = Set(
        "perf.mmcss-system-responsiveness",
        "perf.mmcss-game-gpu-priority",
        "perf.mmcss-game-scheduling");

    public static readonly IReadOnlySet<string> AdvancedSecurity = Set(
        "perf.disable-vbs",
        "perf.disable-core-isolation",
        "perf.disable-spectre-meltdown-mitigations",
        "perf.defender-exclude-fortnite-folders",
        "perf.defender-realtime-off");

    public static readonly IReadOnlySet<string> NetworkCore = Set(
        "net.nagle-disable",
        "net.tcp-timestamps-disable",
        "net.tcp-chimney-disable",
        "net.disable-icmp-redirects",
        "net.disable-source-routing",
        "net.disable-router-discovery",
        "net.default-ttl-64",
        "net.ephemeral-port-range",
        "net.pmtu-settings",
        "net.disable-teredo",
        "net.disable-6to4",
        "net.disable-isatap",
        "net.disable-llmnr",
        "net.disable-mdns",
        "net.disable-smart-name-resolution",
        "net.disable-wpad",
        "net.dns-cloudflare",
        "net.dns-google",
        "net.dns-quad9",
        "net.tcp-heuristics-disable",
        "net.tcp-ecn-disable",
        "net.qos-dscp46-fortnite",
        "net.qos-dscp46-valorant",
        "net.qos-dscp46-cs2",
        "perf.disable-network-throttling");

    /// <summary>Quick Setup "Misc" group: Cortana, telemetry and background processes.</summary>
    public static readonly IReadOnlyList<string> QuickMisc =
    [
        "debloat.cortana",
        "debloat.widgets",
        "debloat.copilot",
        "debloat.recall-feature",
        "perf.disable-background-apps",
        "perf.disable-store-auto-updates",
        "perf.disable-edge-background-mode",
        "perf.disable-edge-startup-boost",
        "privacy.disable-telemetry",
        "privacy.disable-consumer-features",
        "privacy.disable-advertising-id",
        "privacy.disable-tailored-experiences",
        "privacy.disable-feedback-requests",
        "privacy.disable-cloud-content",
        "privacy.disable-app-launch-tracking",
        "privacy.disable-activity-history",
        "privacy.disable-handwriting-sharing",
        "svc.diagtrack.disabled",
        "svc.sysmain.disabled",
        "svc.wersvc.disabled",
        "task.appraiser.disabled",
        "task.programdataupdater.disabled",
        "task.startupapptask.disabled",
        "task.ceipconsolidator.disabled",
        "task.usbceip.disabled",
    ];

    private static IReadOnlySet<string> Set(params string[] keys) =>
        new HashSet<string>(keys, StringComparer.OrdinalIgnoreCase);
}
