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
}
