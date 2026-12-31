using AuroraTweaks.Core.Engine;
using AuroraTweaks.Core.Insights;
using AuroraTweaks.Core.Models;

namespace AuroraTweaks.Tests;

public sealed class InsightsTests
{
    private static HashSet<string> CatalogKeys() =>
        TweakDiscovery.DiscoverAll().Select(t => t.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);

    [Fact]
    public void Layout_sets_only_reference_real_tweaks_and_do_not_share_keys()
    {
        var keys = CatalogKeys();
        var sets = new (string Name, IReadOnlySet<string> Keys)[]
        {
            (nameof(CatalogLayout.GeneralCore), CatalogLayout.GeneralCore),
            (nameof(CatalogLayout.AdvancedSystem), CatalogLayout.AdvancedSystem),
            (nameof(CatalogLayout.AdvancedGamingExtra), CatalogLayout.AdvancedGamingExtra),
            (nameof(CatalogLayout.AdvancedSecurity), CatalogLayout.AdvancedSecurity),
            (nameof(CatalogLayout.NetworkCore), CatalogLayout.NetworkCore),
            (nameof(CatalogLayout.InternalKeys), CatalogLayout.InternalKeys),
            (nameof(CatalogLayout.RixsmKeys), CatalogLayout.RixsmKeys),
            (nameof(CatalogLayout.ZeroDelayKeys), CatalogLayout.ZeroDelayKeys),
            (nameof(CatalogLayout.NearPingKeys), CatalogLayout.NearPingKeys),
            (nameof(CatalogLayout.PowerPlanPresetSet), CatalogLayout.PowerPlanPresetSet),
            (nameof(CatalogLayout.QuickMisc), CatalogLayout.QuickMisc.ToHashSet(StringComparer.OrdinalIgnoreCase)),
        };

        var missing = new List<string>();
        foreach (var (name, set) in sets)
        {
            foreach (var key in set)
            {
                if (!keys.Contains(key)) missing.Add($"{name}:{key}");
            }
        }
        Assert.True(missing.Count == 0, "Layout keys not in catalog: " + string.Join(", ", missing));

        // A tweak belongs to exactly one tab group, except Network throttling which is also in Network Core.
        var overlap = CatalogLayout.GeneralCore
            .Concat(CatalogLayout.AdvancedSystem)
            .Concat(CatalogLayout.AdvancedGamingExtra)
            .Concat(CatalogLayout.AdvancedSecurity)
            .Concat(CatalogLayout.NetworkCore)
            .GroupBy(k => k, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();
        // perf.disable-network-throttling is in NetworkCore only. Internal keys overlap preset set on purpose.
        Assert.True(overlap.Count == 0, "Keys placed in more than one layout set: " + string.Join(", ", overlap));
    }

    [Fact]
    public void Rixsm_pack_is_complete_and_has_no_duplicate_hidden_keys_left()
    {
        var keys = CatalogKeys();
        var missing = CatalogLayout.RixsmKeys.Where(k => !keys.Contains(k)).ToList();
        Assert.True(missing.Count == 0, "Rixsm keys not in catalog: " + string.Join(", ", missing));
        var badGroups = CatalogLayout.RixsmKeys.Where(k => !CatalogLayout.RixsmGroups.ContainsKey(k)).ToList();
        Assert.True(badGroups.Count == 0, "Rixsm keys without a group: " + string.Join(", ", badGroups));
        var hidden = CatalogLayout.RixsmReplaces.Keys.Where(k => !keys.Contains(k)).ToList();
        Assert.True(hidden.Count == 0, "Hidden keys not in catalog: " + string.Join(", ", hidden));
        var unknownReplacements = CatalogLayout.RixsmReplaces.Values
            .Where(v => v is not null && !CatalogLayout.RixsmKeys.Contains(v)).Distinct().ToList();
        Assert.True(unknownReplacements.Count == 0, "Replacements are not Rixsm keys: " + string.Join(", ", unknownReplacements));
    }

    [Fact]
    public void NoDelayPlus_and_NearPing_panels_are_complete()
    {
        var keys = CatalogKeys();

        var missingZeroDelay = CatalogLayout.ZeroDelayKeys.Where(k => !keys.Contains(k)).ToList();
        Assert.True(missingZeroDelay.Count == 0, "NoDelayPlus keys not in catalog: " + string.Join(", ", missingZeroDelay));

        var ungroupedZeroDelay = CatalogLayout.ZeroDelayKeys.Where(k => !CatalogLayout.ZeroDelayGroups.ContainsKey(k)).ToList();
        Assert.True(ungroupedZeroDelay.Count == 0, "NoDelayPlus keys without a group: " + string.Join(", ", ungroupedZeroDelay));

        var overlapWithoutGroup = CatalogLayout.ZeroDelayOverlaps.Keys.Where(k => !CatalogLayout.ZeroDelayGroups.ContainsKey(k)).ToList();
        Assert.True(overlapWithoutGroup.Count == 0, "NoDelayPlus overlap keys without a group: " + string.Join(", ", overlapWithoutGroup));

        var overlapAlsoOwnClass = CatalogLayout.ZeroDelayOverlaps.Keys.Where(k => CatalogLayout.ZeroDelayKeys.Contains(k)).ToList();
        Assert.True(overlapAlsoOwnClass.Count == 0, "NoDelayPlus overlap keys also have their own tweak class: " + string.Join(", ", overlapAlsoOwnClass));

        var overlapTargetMissing = CatalogLayout.ZeroDelayOverlaps
            .Where(kv => !keys.Contains(kv.Value) || CatalogLayout.ZeroDelayKeys.Contains(kv.Value))
            .Select(kv => kv.Key + " -> " + kv.Value).ToList();
        Assert.True(overlapTargetMissing.Count == 0, "NoDelayPlus overlap targets missing or aliasing another NoDelayPlus tweak: " + string.Join(", ", overlapTargetMissing));

        var unshownZeroDelay = CatalogLayout.ZeroDelayGroups.Keys
            .Where(k => !CatalogLayout.ZeroDelayKeys.Contains(k) && !CatalogLayout.ZeroDelayOverlaps.ContainsKey(k)).ToList();
        Assert.True(unshownZeroDelay.Count == 0, "NoDelayPlus group keys with no tweak or overlap: " + string.Join(", ", unshownZeroDelay));

        var conflictingShown = CatalogLayout.ZeroDelayConflicts.Where(k => CatalogLayout.ZeroDelayKeys.Contains(k)).ToList();
        Assert.True(conflictingShown.Count == 0, "NoDelayPlus conflict keys also exist as tweaks: " + string.Join(", ", conflictingShown));

        var zeroDelayGroupCount = CatalogLayout.ZeroDelayGroups.Values.Select(v => v.Group).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        Assert.True(zeroDelayGroupCount >= 11, $"NoDelayPlus expected at least 11 folders, found {zeroDelayGroupCount}.");
        Assert.True(CatalogLayout.ZeroDelayKeys.Count >= 100, $"NoDelayPlus expected at least 100 tweaks, found {CatalogLayout.ZeroDelayKeys.Count}.");
        Assert.True(CatalogLayout.ZeroDelayOverlaps.Count >= 15, $"NoDelayPlus expected at least 15 shared tweaks, found {CatalogLayout.ZeroDelayOverlaps.Count}.");

        Assert.Equal(11, CatalogLayout.NearPingKeys.Count);
        var missingNearPing = CatalogLayout.NearPingKeys.Where(k => !keys.Contains(k)).ToList();
        Assert.True(missingNearPing.Count == 0, "NearPing keys not in catalog: " + string.Join(", ", missingNearPing));
        var ungroupedNearPing = CatalogLayout.NearPingKeys.Where(k => !CatalogLayout.NearPingGroups.ContainsKey(k)).ToList();
        Assert.True(ungroupedNearPing.Count == 0, "NearPing keys without a group: " + string.Join(", ", ungroupedNearPing));
        var nearPingGroupCount = CatalogLayout.NearPingGroups.Values.Select(v => v.Group).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        Assert.Equal(4, nearPingGroupCount);
    }

    [Fact]
    public void Every_performance_tweak_has_a_home()
    {
        var perf = TweakDiscovery.DiscoverAll().Where(t => t.Category == TweakCategory.Performance).ToList();
        var assigned = perf.Where(t =>
            CatalogLayout.GeneralCore.Contains(t.Key) ||
            CatalogLayout.AdvancedSystem.Contains(t.Key) ||
            CatalogLayout.AdvancedGamingExtra.Contains(t.Key) ||
            CatalogLayout.AdvancedSecurity.Contains(t.Key) ||
            CatalogLayout.NetworkCore.Contains(t.Key) ||
            CatalogLayout.RixsmKeys.Contains(t.Key) ||
            CatalogLayout.ZeroDelayKeys.Contains(t.Key) ||
            CatalogLayout.NearPingKeys.Contains(t.Key)).Select(t => t.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var orphans = perf.Where(t => !assigned.Contains(t.Key)).Select(t => t.Key).ToList();
        Assert.True(orphans.Count == 0, "Performance tweaks with no tab: " + string.Join(", ", orphans));
        Assert.True(perf.Count >= 35, $"Expected the performance catalog, found {perf.Count}.");
    }

    [Fact]
    public void Every_bundle_key_exists_and_keys_are_unique_per_plan()
    {
        var keys = CatalogKeys();
        var missing = new List<string>();
        foreach (var plan in OptimizationBundles.All)
        {
            var added = plan.SafeKeys.Concat(plan.ModerateKeys).Concat(plan.MaximumKeys).ToList();
            foreach (var key in added)
            {
                if (!keys.Contains(key)) missing.Add($"{plan.Id}:{key}");
                if (CatalogLayout.InternalKeys.Contains(key)) missing.Add($"{plan.Id}:{key} (internal)");
            }
            var duplicates = added.GroupBy(k => k, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            Assert.True(duplicates.Count == 0, $"{plan.Id} lists keys twice: " + string.Join(", ", duplicates));
        }
        var miscMissing = CatalogLayout.QuickMisc.Where(k => !keys.Contains(k)).ToList();
        missing.AddRange(miscMissing.Select(k => "misc:" + k));
        Assert.True(missing.Count == 0, "Bundle keys not in catalog: " + string.Join(", ", missing));
    }

    [Fact]
    public void Tiers_are_cumulative_and_gpu_tweaks_follow_the_detected_vendor()
    {
        var safe = OptimizationBundles.KeysFor(OptimizationBundles.Cpu, OptimizeTier.Safe);
        var moderate = OptimizationBundles.KeysFor(OptimizationBundles.Cpu, OptimizeTier.Moderate);
        var maximum = OptimizationBundles.KeysFor(OptimizationBundles.Cpu, OptimizeTier.Maximum);
        Assert.True(safe.Count < moderate.Count && moderate.Count < maximum.Count);
        Assert.Superset(safe.ToHashSet(), moderate.ToHashSet());
        Assert.Superset(moderate.ToHashSet(), maximum.ToHashSet());

        var nvidia = OptimizationBundles.KeysFor(OptimizationBundles.Gpu, OptimizeTier.Maximum, "NVIDIA");
        var amd = OptimizationBundles.KeysFor(OptimizationBundles.Gpu, OptimizeTier.Maximum, "AMD");
        var unknown = OptimizationBundles.KeysFor(OptimizationBundles.Gpu, OptimizeTier.Maximum, null);
        Assert.Contains("gpu.nvidia-disable-dynamic-pstate", nvidia);
        Assert.Contains("rixsm.amd-power", amd);
        Assert.DoesNotContain("rixsm.amd-power", nvidia);
        Assert.DoesNotContain("gpu.nvidia-disable-dynamic-pstate", amd);
        Assert.DoesNotContain(nvidia, k => k.StartsWith("gpu.amd-", StringComparison.OrdinalIgnoreCase) || k.StartsWith("rixsm.amd-", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(amd, k => k.StartsWith("gpu.nvidia-", StringComparison.OrdinalIgnoreCase) || k.StartsWith("rixsm.nvidia-", StringComparison.OrdinalIgnoreCase));
        Assert.All(unknown, k => Assert.False(k.Contains("amd-") || k.Contains("nvidia-") || k.Contains("intel-")));

        Assert.Equal("Safe", OptimizationBundles.Cpu.SafeName);
        Assert.Equal("Moderate", OptimizationBundles.Cpu.ModerateName);
        Assert.Equal("Maximum", OptimizationBundles.Cpu.MaximumName);
        Assert.Equal("Light", OptimizationBundles.Apps.SafeName);
        Assert.Equal("Aggressive", OptimizationBundles.Apps.MaximumName);
    }

    [Fact]
    public void Cpu_scores_are_honest_about_mainstream_parts()
    {
        var i7 = ComponentScorer.ScoreCpu(new CpuFacts("12th Gen Intel(R) Core(TM) i7-11700F @ 2.50GHz", 8, 16, 2.5));
        Assert.InRange(i7.Score, 6.5, 7.5);
        Assert.Equal("Good, not elite", i7.Verdict);

        var ryzen3 = ComponentScorer.ScoreCpu(new CpuFacts("AMD Ryzen 3 3200G with Radeon Vega Graphics", 4, 4, 3.6));
        var ryzen5 = ComponentScorer.ScoreCpu(new CpuFacts("AMD Ryzen 5 5600X 6-Core Processor", 6, 12, 3.7));
        var ryzen7x3d = ComponentScorer.ScoreCpu(new CpuFacts("AMD Ryzen 7 7800X3D 8-Core Processor", 8, 16, 4.2));
        var i9 = ComponentScorer.ScoreCpu(new CpuFacts("13th Gen Intel(R) Core(TM) i9-13900K", 24, 32, 3.0));
        Assert.True(ryzen3.Score < ryzen5.Score);
        Assert.True(ryzen5.Score < ryzen7x3d.Score);
        Assert.True(ryzen7x3d.Score < i9.Score);
        Assert.True(i9.Score >= 8.8, $"i9-13900K scored {i9.Score}.");

        var oldI5 = ComponentScorer.ScoreCpu(new CpuFacts("Intel(R) Core(TM) i5-2500K CPU @ 3.30GHz", 4, 4, 3.3));
        Assert.InRange(oldI5.Score, 3.5, 5.0);
        Assert.True(oldI5.Score < i7.Score);
    }

    [Fact]
    public void Gpu_scores_follow_the_model_and_laptop_penalty()
    {
        var rtx4090 = ComponentScorer.ScoreGpu(new GpuFacts("NVIDIA GeForce RTX 4090", 24, false));
        var rtx4060 = ComponentScorer.ScoreGpu(new GpuFacts("NVIDIA GeForce RTX 4060", 8, false));
        var rtx4060Laptop = ComponentScorer.ScoreGpu(new GpuFacts("NVIDIA GeForce RTX 4060 Laptop GPU", 8, true));
        var uhd = ComponentScorer.ScoreGpu(new GpuFacts("Intel(R) UHD Graphics 630", 0, false));
        var rx7800 = ComponentScorer.ScoreGpu(new GpuFacts("AMD Radeon RX 7800 XT", 16, false));

        Assert.True(rtx4090.Score >= 9.5);
        Assert.True(rtx4060.Score < rtx4090.Score);
        Assert.True(rtx4060Laptop.Score < rtx4060.Score);
        Assert.True(uhd.Score < 2.0);
        Assert.InRange(rx7800.Score, 7.5, 8.2);
        Assert.NotEmpty(rtx4090.Why);
    }

    [Fact]
    public void Ram_storage_and_network_scores_order_as_expected()
    {
        var ram8 = ComponentScorer.ScoreRam(new RamFacts(8, 2, 3200, "DDR4"));
        var ram16 = ComponentScorer.ScoreRam(new RamFacts(16, 2, 3200, "DDR4"));
        var ram32 = ComponentScorer.ScoreRam(new RamFacts(32, 2, 6000, "DDR5"));
        var single = ComponentScorer.ScoreRam(new RamFacts(16, 1, 3200, "DDR4"));
        Assert.True(ram8.Score < ram16.Score && ram16.Score < ram32.Score);
        Assert.True(single.Score < ram16.Score);
        Assert.True(ram8.Score < 5.0);

        var hdd = ComponentScorer.ScoreStorage(new StorageFacts("Seagate", "HDD", "SATA", 1000, 60));
        var sata = ComponentScorer.ScoreStorage(new StorageFacts("Samsung 870", "SSD", "SATA", 1000, 60));
        var nvme = ComponentScorer.ScoreStorage(new StorageFacts("WD SN850X", "SSD", "NVMe", 2000, 60));
        var full = ComponentScorer.ScoreStorage(new StorageFacts("WD SN850X", "SSD", "NVMe", 1000, 5));
        Assert.True(hdd.Score < 3.5);
        Assert.True(hdd.Score < sata.Score && sata.Score < nvme.Score);
        Assert.True(full.Score < nvme.Score);

        var eth100 = ComponentScorer.ScoreNetwork(new NetworkFacts("Realtek PCIe GbE", "Ethernet", 100));
        var eth1g = ComponentScorer.ScoreNetwork(new NetworkFacts("Realtek PCIe GbE", "Ethernet", 1000));
        var wifi5 = ComponentScorer.ScoreNetwork(new NetworkFacts("Intel(R) Wi-Fi 5 AC 9560", "Wi-Fi", 300));
        var wifi6 = ComponentScorer.ScoreNetwork(new NetworkFacts("Intel(R) Wi-Fi 6 AX201 160MHz", "Wi-Fi", 1200));
        var none = ComponentScorer.ScoreNetwork(new NetworkFacts("", "None", 0));
        Assert.True(eth100.Score < eth1g.Score);
        Assert.True(wifi5.Score < wifi6.Score);
        Assert.True(eth1g.Score > wifi5.Score);
        Assert.True(none.Score <= 1.5);
    }
}
