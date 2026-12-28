using AuroraTweaks.Core.Models;

namespace AuroraTweakingUtility.Data;

/// <summary>Impact rating (three bars) and icon for each tweak, derived from the tweak metadata.</summary>
internal static class TweakRating
{
    private static readonly HashSet<string> HighImpact = new(StringComparer.OrdinalIgnoreCase)
    {
        "power.aurora-powerplan",
        "power.processor-min-state-100-ac",
        "power.aggressive-processor-boost",
        "power.disable-pcie-aspm",
        "power.wireless-adapter-max-performance",
        "perf.disable-core-parking",
        "perf.disable-cpu-idle-states",
        "perf.install-timer-resolution-holder",
        "perf.disable-dynamic-tick",
        "perf.win32-priority-separation",
        "perf.disable-memory-compression",
        "perf.enable-hags",
        "perf.disable-power-throttling",
        "perf.disable-vbs",
        "perf.disable-core-isolation",
        "perf.disable-spectre-meltdown-mitigations",
        "perf.disable-fullscreen-optimizations",
        "perf.disable-prefetch-superfetch",
        "perf.optimize-visual-effects",
        "perf.disable-windows-animations",
        "perf.disable-game-dvr",
        "gpu.nvidia-disable-dynamic-pstate",
        "gpu.amd-disable-power-gating",
        "gpu.msi-mode-display",
        "net.nagle-disable",
        "net.tcp-window-autotuning-off",
        "net.tcp-bbr2",
        "net.lso-disable",
        "net.rsc-disable",
        "net.disable-network-throttling",
        "rixsm.cpu-tweaks",
        "rixsm.process-useless",
        "rixsm.process-store",
        "rixsm.amd-power",
        "rixsm.amd-clock-gating",
        "rixsm.amd-umd",
        "rixsm.win-telemetry",
    };

    private static readonly HashSet<string> MediumImpactServices = new(StringComparer.OrdinalIgnoreCase)
    {
        "svc.sysmain.disabled",
        "svc.wsearch.disabled",
    };

    public static int Impact(TweakInfo info)
    {
        if (HighImpact.Contains(info.Key))
        {
            return 3;
        }

        if (MediumImpactServices.Contains(info.Key))
        {
            return 2;
        }

        if (info.Category is TweakCategory.Privacy or TweakCategory.UserExperience or TweakCategory.Debloat or TweakCategory.ScheduledTasks)
        {
            return 1;
        }

        if (info.Key.StartsWith("svc.", StringComparison.OrdinalIgnoreCase) ||
            info.Key.StartsWith("privacy.", StringComparison.OrdinalIgnoreCase) ||
            info.Key.StartsWith("task.", StringComparison.OrdinalIgnoreCase) ||
            info.Key.StartsWith("ux.", StringComparison.OrdinalIgnoreCase))
        {
            return 1;
        }

        return 2;
    }

    public static string IconFor(TweakInfo info)
    {
        var key = info.Key;
        if (key.StartsWith("rixsm.amd-", StringComparison.OrdinalIgnoreCase) || key.StartsWith("rixsm.nvidia-", StringComparison.OrdinalIgnoreCase)) return "gpu";
        if (key.StartsWith("rixsm.net-", StringComparison.OrdinalIgnoreCase)) return "network";
        if (key.StartsWith("rixsm.mouse-", StringComparison.OrdinalIgnoreCase) || key.StartsWith("rixsm.input-", StringComparison.OrdinalIgnoreCase)) return "qol";
        if (key.StartsWith("rixsm.process-", StringComparison.OrdinalIgnoreCase) || key.StartsWith("rixsm.cpu-", StringComparison.OrdinalIgnoreCase)) return "services";
        if (key.StartsWith("rixsm.win-telemetry", StringComparison.OrdinalIgnoreCase)) return "privacy";
        if (key.StartsWith("rixsm.game-", StringComparison.OrdinalIgnoreCase)) return "gaming";
        if (key.StartsWith("rixsm.debloat-", StringComparison.OrdinalIgnoreCase)) return "apps";
        if (key.StartsWith("rixsm.clean-", StringComparison.OrdinalIgnoreCase)) return "clock";
        if (key.StartsWith("rixsm.", StringComparison.OrdinalIgnoreCase)) return "perf";
        if (key.StartsWith("power.", StringComparison.OrdinalIgnoreCase)) return "power";
        if (key.StartsWith("gpu.", StringComparison.OrdinalIgnoreCase)) return "gpu";
        if (key.StartsWith("net.", StringComparison.OrdinalIgnoreCase) || info.Category == TweakCategory.Network) return "network";
        if (key.StartsWith("privacy.", StringComparison.OrdinalIgnoreCase)) return "privacy";
        if (key.StartsWith("ux.", StringComparison.OrdinalIgnoreCase)) return "qol";
        if (key.StartsWith("task.", StringComparison.OrdinalIgnoreCase)) return "clock";
        if (key.StartsWith("svc.", StringComparison.OrdinalIgnoreCase)) return "services";
        if (key.StartsWith("debloat.", StringComparison.OrdinalIgnoreCase)) return "apps";
        if (key.StartsWith("fortnite.", StringComparison.OrdinalIgnoreCase)) return "gaming";
        if (key.StartsWith("perf.defender", StringComparison.OrdinalIgnoreCase)) return "shield";
        if (key.StartsWith("perf.", StringComparison.OrdinalIgnoreCase)) return "perf";
        return "sliders";
    }

    private static readonly HashSet<string> GameBoost = new(StringComparer.OrdinalIgnoreCase)
    {
        "power.aurora-powerplan", "power.processor-min-state-100-ac", "power.aggressive-processor-boost",
        "perf.disable-core-parking", "perf.install-timer-resolution-holder", "perf.win32-priority-separation",
        "perf.enable-hags", "perf.disable-fullscreen-optimizations", "perf.disable-game-dvr",
        "perf.disable-power-throttling", "perf.disable-vbs", "perf.disable-core-isolation",
        "gpu.nvidia-disable-dynamic-pstate", "gpu.amd-disable-power-gating", "gpu.msi-mode-display",
        "perf.optimize-visual-effects", "perf.disable-windows-animations", "net.disable-network-throttling",
    };

    private static readonly HashSet<string> PingBoost = new(StringComparer.OrdinalIgnoreCase)
    {
        "net.nagle-disable", "net.tcp-window-autotuning-off", "net.tcp-bbr2", "net.lso-disable",
        "net.rsc-disable", "net.qos-reserved-bandwidth", "net.disable-network-throttling", "net.dns-max-cache-ttl",
        "net.dns-negative-cache-ttl", "net.tcp-timed-wait-delay", "net.disable-ip-forwarding",
        "power.wireless-adapter-max-performance",
    };

    private static readonly HashSet<string> LatencyBoost = new(StringComparer.OrdinalIgnoreCase)
    {
        "power.aurora-powerplan", "power.processor-min-state-100-ac", "power.aggressive-processor-boost",
        "power.disable-pcie-aspm", "perf.disable-core-parking", "perf.install-timer-resolution-holder",
        "perf.disable-dynamic-tick", "perf.win32-priority-separation", "perf.enable-hags",
        "perf.disable-fullscreen-optimizations", "perf.optimize-visual-effects", "perf.disable-windows-animations",
        "perf.disable-game-dvr", "gpu.nvidia-disable-dynamic-pstate", "gpu.amd-disable-power-gating",
        "gpu.msi-mode-display", "net.disable-network-throttling", "net.tcp-window-autotuning-off",
        "ux.disable-recently-added-apps", "perf.disable-background-apps",
    };

    private static readonly HashSet<string> HighPrivacyKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "debloat.cortana", "debloat.copilot", "debloat.recall-feature", "debloat.widgets",
        "svc.diagtrack.disabled", "task.ceipconsolidator.disabled", "task.usbceip.disabled",
        "perf.disable-background-apps",
    };

    /// <summary>Privacy rating for the best privacy sort: 3 high, 2 good, 1 some, 0 none.</summary>
    public static int Privacy(TweakInfo info)
    {
        if (info.Key.StartsWith("privacy.", StringComparison.OrdinalIgnoreCase) || HighPrivacyKeys.Contains(info.Key))
        {
            return 3;
        }

        if (info.Category is TweakCategory.Privacy or TweakCategory.Debloat or TweakCategory.Services or TweakCategory.ScheduledTasks or TweakCategory.UserExperience)
        {
            return 2;
        }

        if (info.Key.StartsWith("task.", StringComparison.OrdinalIgnoreCase) || info.Key.StartsWith("svc.", StringComparison.OrdinalIgnoreCase))
        {
            return 2;
        }

        return 0;
    }

    /// <summary>Tested-style percentage estimate: how much more FPS a tweak can add. 0 means no measured effect.</summary>
    public static int FpsGain(TweakInfo info)
    {
        if (!GameBoost.Contains(info.Key))
        {
            return 0;
        }
        if (info.Key is "perf.disable-game-dvr" or "perf.disable-fullscreen-optimizations" or "perf.enable-hags")
        {
            return 3;
        }
        if (info.Key is "power.aurora-powerplan" or "gpu.nvidia-disable-dynamic-pstate" or "gpu.amd-disable-power-gating" or "perf.disable-core-parking" or "perf.install-timer-resolution-holder")
        {
            return 2;
        }
        return 1;
    }

    public static int LatencyGainMs(TweakInfo info)
    {
        if (!LatencyBoost.Contains(info.Key))
        {
            return 0;
        }
        if (info.Key is "perf.install-timer-resolution-holder" or "power.aurora-powerplan" or "perf.disable-game-dvr")
        {
            return 4;
        }
        if (info.Key.StartsWith("net.", StringComparison.OrdinalIgnoreCase) || info.Key.StartsWith("gpu.", StringComparison.OrdinalIgnoreCase))
        {
            return 3;
        }
        return 2;
    }

    public static int PingGainMs(TweakInfo info)
    {
        if (!PingBoost.Contains(info.Key))
        {
            return 0;
        }
        if (info.Key is "net.nagle-disable" or "net.tcp-bbr2" or "net.disable-network-throttling")
        {
            return 6;
        }
        if (info.Key is "net.qos-reserved-bandwidth" or "net.lso-disable" or "net.rsc-disable")
        {
            return 4;
        }
        return 2;
    }
}
