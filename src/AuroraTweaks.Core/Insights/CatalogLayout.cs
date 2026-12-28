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

    /// <summary>The Rixsm Tweaks pack shown on the Advanced page.</summary>
    public static readonly IReadOnlySet<string> RixsmKeys = Set(
        "rixsm.process-bluetooth",
        "rixsm.process-store",
        "rixsm.process-printer",
        "rixsm.process-useless",
        "rixsm.mouse-extras",
        "rixsm.input-queue",
        "rixsm.net-afd",
        "rixsm.net-unlimited",
        "rixsm.win-telemetry",
        "rixsm.win-settings",
        "rixsm.win-io",
        "rixsm.win-kill-time",
        "rixsm.cpu-tweaks",
        "rixsm.clean-temp",
        "rixsm.debloat-apps",
        "rixsm.debloat-edge",
        "rixsm.game-fortnite-settings",
        "rixsm.nvidia-debloat",
        "rixsm.amd-power",
        "rixsm.amd-clock-gating",
        "rixsm.amd-latency",
        "rixsm.amd-media",
        "rixsm.amd-umd",
        "rixsm.amd-services");

    /// <summary>Card groups inside the Rixsm Tweaks tab: name and display order.</summary>
    public static readonly IReadOnlyDictionary<string, (string Group, int Order)> RixsmGroups =
        new Dictionary<string, (string Group, int Order)>(StringComparer.OrdinalIgnoreCase)
        {
            ["rixsm.process-bluetooth"] = ("Lowering Processes", 10),
            ["rixsm.process-store"] = ("Lowering Processes", 10),
            ["rixsm.process-printer"] = ("Lowering Processes", 10),
            ["rixsm.process-useless"] = ("Lowering Processes", 10),
            ["rixsm.mouse-extras"] = ("Mouse and Input", 20),
            ["rixsm.input-queue"] = ("Mouse and Input", 20),
            ["rixsm.net-afd"] = ("Network", 30),
            ["rixsm.net-unlimited"] = ("Network", 30),
            ["rixsm.win-telemetry"] = ("Windows, Privacy and CPU", 40),
            ["rixsm.win-settings"] = ("Windows, Privacy and CPU", 40),
            ["rixsm.win-io"] = ("Windows, Privacy and CPU", 40),
            ["rixsm.win-kill-time"] = ("Windows, Privacy and CPU", 40),
            ["rixsm.cpu-tweaks"] = ("Windows, Privacy and CPU", 40),
            ["rixsm.clean-temp"] = ("Cleanup and Debloat", 50),
            ["rixsm.debloat-apps"] = ("Cleanup and Debloat", 50),
            ["rixsm.debloat-edge"] = ("Cleanup and Debloat", 50),
            ["rixsm.game-fortnite-settings"] = ("Gaming", 60),
            ["rixsm.nvidia-debloat"] = ("NVIDIA Pack", 70),
            ["rixsm.amd-power"] = ("AMD Pack", 80),
            ["rixsm.amd-clock-gating"] = ("AMD Pack", 80),
            ["rixsm.amd-latency"] = ("AMD Pack", 80),
            ["rixsm.amd-media"] = ("AMD Pack", 80),
            ["rixsm.amd-umd"] = ("AMD Pack", 80),
            ["rixsm.amd-services"] = ("AMD Pack", 80),
        };

    /// <summary>
    /// Aurora tweaks hidden because a Rixsm tweak does the same job. The value is the replacement
    /// card key, or null when there is no drop-in replacement (conflicts and bundled items).
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string?> RixsmReplaces =
        new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        {
            ["privacy.disable-telemetry"] = "rixsm.win-telemetry",
            ["privacy.disable-tailored-experiences"] = "rixsm.win-telemetry",
            ["privacy.disable-location"] = "rixsm.win-telemetry",
            ["privacy.disable-activity-history"] = "rixsm.win-telemetry",
            ["privacy.disable-online-speech"] = "rixsm.win-telemetry",
            ["privacy.disable-inking-typing"] = "rixsm.win-telemetry",
            ["privacy.disable-handwriting-sharing"] = "rixsm.win-telemetry",
            ["privacy.disable-input-personalization"] = "rixsm.win-telemetry",
            ["privacy.disable-consumer-features"] = "rixsm.win-telemetry",
            ["privacy.disable-remote-assistance"] = "rixsm.win-settings",
            ["perf.disable-mouse-acceleration"] = "rixsm.mouse-extras",
            ["perf.disable-windows-animations"] = "rixsm.win-telemetry",
            ["ux.disable-window-animations"] = "rixsm.win-telemetry",
            ["ux.disable-taskbar-animations"] = "rixsm.win-telemetry",
            ["perf.disable-aero-peek"] = "rixsm.win-telemetry",
            ["perf.optimize-visual-effects"] = "rixsm.win-telemetry",
            ["perf.reduce-menu-show-delay"] = "rixsm.win-kill-time",
            ["perf.disable-background-apps"] = "rixsm.win-telemetry",
            ["perf.disable-edge-background-mode"] = "rixsm.win-telemetry",
            ["perf.disable-edge-startup-boost"] = "rixsm.win-telemetry",
            ["perf.disable-power-throttling"] = "rixsm.cpu-tweaks",
            ["perf.disable-game-dvr"] = null,
            ["perf.enable-game-mode"] = null,
            ["perf.disable-cpu-idle-states"] = "rixsm.cpu-tweaks",
            ["net.tcp-heuristics-disable"] = "rixsm.net-unlimited",
            ["gpu.amd-disable-ulps"] = "rixsm.amd-power",
            ["gpu.amd-disable-power-gating"] = "rixsm.amd-power",
            ["gpu.amd-disable-video-clock-gating"] = "rixsm.amd-media",
            ["gpu.amd-disable-aspm"] = "rixsm.amd-power",
            ["fortnite.performance-game-user-settings"] = "rixsm.game-fortnite-settings",
            ["svc.diagtrack.disabled"] = null,
            ["svc.dusmsvc.disabled"] = null,
            ["svc.retaildemo.disabled"] = null,
            ["svc.fax.disabled"] = null,
            ["svc.lfsvc.disabled"] = null,
            ["svc.phonesvc.disabled"] = null,
            ["svc.tapisrv.disabled"] = null,
            ["svc.stisvc.disabled"] = null,
            ["svc.wbiosrvc.disabled"] = null,
            ["svc.xboxgipsvc.disabled"] = null,
            ["svc.xblauthmanager.disabled"] = null,
            ["svc.xboxnetapisvc.disabled"] = null,
            ["svc.xblgamesave.disabled"] = null,
            ["svc.semgrsvc.disabled"] = null,
            ["svc.dmwappushservice.disabled"] = null,
            ["svc.trkwks.disabled"] = null,
            ["svc.fdrespub.disabled"] = null,
            ["svc.pcasvc.disabled"] = null,
            ["svc.ssdpsrv.disabled"] = null,
            ["svc.sysmain.disabled"] = null,
            ["svc.wersvc.disabled"] = null,
            ["svc.dsmsvc.disabled"] = null,
            ["svc.pushtoinstall.disabled"] = null,
            ["svc.spooler.disabled"] = null,
            ["task.appraiser.disabled"] = null,
            ["task.programdataupdater.disabled"] = null,
            ["task.startupapptask.disabled"] = null,
            ["task.autochkproxy.disabled"] = null,
            ["task.ceipconsolidator.disabled"] = null,
            ["task.usbceip.disabled"] = null,
            ["task.scheduleddefrag.disabled"] = null,
            ["task.silentcleanup.disabled"] = null,
            ["task.diskdiagnosticdatacollector.disabled"] = null,
            ["task.dmclient.disabled"] = null,
            ["task.dmclientonscenariodownload.disabled"] = null,
            ["task.winsat.disabled"] = null,
            ["task.mapstoasttask.disabled"] = null,
            ["task.mapsupdatetask.disabled"] = null,
            ["debloat.alarms-clock"] = null,
            ["debloat.camera"] = null,
            ["debloat.media-player"] = null,
            ["debloat.movies-tv"] = null,
            ["debloat.onenote-uwp"] = null,
            ["debloat.people"] = null,
            ["debloat.solitaire"] = null,
            ["debloat.sticky-notes"] = null,
            ["debloat.xbox-app"] = null,
            ["debloat.xbox-game-bar"] = null,
            ["debloat.paint-3d"] = null,
            ["debloat.phone-link"] = null,
            ["debloat.mixed-reality"] = null,
        };

    /// <summary>Hidden keys that Quick Setup maps to the matching Rixsm card instead of dropping.</summary>
    public static readonly IReadOnlySet<string> RixsmBundleReplacements = Set(
        "gpu.amd-disable-ulps",
        "gpu.amd-disable-power-gating",
        "gpu.amd-disable-video-clock-gating",
        "gpu.amd-disable-aspm",
        "perf.reduce-menu-show-delay",
        "fortnite.performance-game-user-settings");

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
