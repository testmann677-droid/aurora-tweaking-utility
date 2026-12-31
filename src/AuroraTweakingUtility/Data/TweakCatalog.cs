using AuroraTweaks.Core.Engine;
using AuroraTweaks.Core.Insights;
using AuroraTweaks.Core.Models;
using AuroraTweakingUtility.Models;

namespace AuroraTweakingUtility.Data;

/// <summary>
/// Builds the card catalog from the real tweak engine catalog and places every tweak in a tab.
/// </summary>
public static class TweakCatalog
{
    private static readonly Dictionary<string, TweakCard> CardsByKey = new(StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyList<TweakPage> Pages { get; private set; } = Array.Empty<TweakPage>();
    public static IReadOnlyList<TweakCard> AllCards { get; private set; } = Array.Empty<TweakCard>();
    public static IReadOnlyList<TweakCard> QuickMisc { get; private set; } = Array.Empty<TweakCard>();
    public static IReadOnlyList<TweakCard> QuickQol { get; private set; } = Array.Empty<TweakCard>();
    public static IReadOnlyList<TweakCard> RixsmCards { get; private set; } = Array.Empty<TweakCard>();
    public static IReadOnlyList<TweakPack> RixsmPacks { get; private set; } = Array.Empty<TweakPack>();
    public static IReadOnlyList<TweakCard> ZeroDelayCards { get; private set; } = Array.Empty<TweakCard>();
    public static IReadOnlyList<TweakPack> ZeroDelayPacks { get; private set; } = Array.Empty<TweakPack>();
    public static IReadOnlyList<TweakCard> NearPingCards { get; private set; } = Array.Empty<TweakCard>();
    public static IReadOnlyList<TweakPack> NearPingPacks { get; private set; } = Array.Empty<TweakPack>();

    public static TweakCard? Find(string key) => CardsByKey.TryGetValue(key, out var card) ? card : null;

    public static IReadOnlyList<TweakCard> CardsFor(IEnumerable<string> keys)
    {
        var list = new List<TweakCard>();
        foreach (var key in keys)
        {
            if (CardsByKey.TryGetValue(key, out var card) && !list.Contains(card))
            {
                list.Add(card);
            }
        }
        return list;
    }

    public static void Build()
    {
        CardsByKey.Clear();
        var discovered = TweakDiscovery.DiscoverAll();

        var generalCore = new List<TweakCard>();
        var generalPrivacy = new List<TweakCard>();
        var generalPower = new List<TweakCard>();
        var debloatApps = new List<TweakCard>();
        var debloatNewUsers = new List<TweakCard>();
        var debloatServices = new List<TweakCard>();
        var debloatTasks = new List<TweakCard>();
        var networkCore = new List<TweakCard>();
        var networkAdvanced = new List<TweakCard>();
        var advSystem = new List<TweakCard>();
        var advGaming = new List<TweakCard>();
        var advGpu = new List<TweakCard>();
        var advSecurity = new List<TweakCard>();
        var advRixsm = new List<TweakCard>();
        var advZeroDelay = new List<(TweakCard Card, string Group, int Order)>();
        var advNearPing = new List<(TweakCard Card, string Group, int Order)>();
        var qol = new List<TweakCard>();

        foreach (var tweak in discovered)
        {
            if (CatalogLayout.InternalKeys.Contains(tweak.Key) || CatalogLayout.RixsmReplaces.ContainsKey(tweak.Key))
            {
                continue;
            }

            var group = string.Empty;
            var groupOrder = 0;
            if (CatalogLayout.RixsmGroups.TryGetValue(tweak.Key, out var groupInfo)
                || CatalogLayout.ZeroDelayGroups.TryGetValue(tweak.Key, out groupInfo)
                || CatalogLayout.NearPingGroups.TryGetValue(tweak.Key, out groupInfo))
            {
                group = groupInfo.Group;
                groupOrder = groupInfo.Order;
            }
            var card = CreateCard(tweak, group, groupOrder);
            CardsByKey[card.Key] = card;

            if (CatalogLayout.ZeroDelayKeys.Contains(tweak.Key))
            {
                advZeroDelay.Add((card, group, groupOrder));
                continue;
            }

            if (CatalogLayout.NearPingKeys.Contains(tweak.Key))
            {
                advNearPing.Add((card, group, groupOrder));
                continue;
            }

            if (CatalogLayout.RixsmKeys.Contains(tweak.Key))
            {
                advRixsm.Add(card);
                continue;
            }

            switch (tweak.Category)
            {
                case TweakCategory.Performance:
                    if (tweak.Key.Equals("perf.disable-network-throttling", StringComparison.OrdinalIgnoreCase))
                        networkCore.Add(card);
                    else if (CatalogLayout.GeneralCore.Contains(tweak.Key))
                        generalCore.Add(card);
                    else if (CatalogLayout.AdvancedGamingExtra.Contains(tweak.Key))
                        advGaming.Add(card);
                    else if (CatalogLayout.AdvancedSecurity.Contains(tweak.Key))
                        advSecurity.Add(card);
                    else
                        advSystem.Add(card);
                    break;
                case TweakCategory.Fortnite:
                    advGaming.Add(card);
                    break;
                case TweakCategory.Gpu:
                    advGpu.Add(card);
                    break;
                case TweakCategory.Network:
                    (CatalogLayout.NetworkCore.Contains(tweak.Key) ? networkCore : networkAdvanced).Add(card);
                    break;
                case TweakCategory.Power:
                    generalPower.Add(card);
                    break;
                case TweakCategory.Privacy:
                    generalPrivacy.Add(card);
                    break;
                case TweakCategory.UserExperience:
                    qol.Add(card);
                    break;
                case TweakCategory.Debloat:
                    (tweak.Key.StartsWith("debloat.provisioned-", StringComparison.OrdinalIgnoreCase) ? debloatNewUsers : debloatApps).Add(card);
                    break;
                case TweakCategory.Services:
                    debloatServices.Add(card);
                    break;
                case TweakCategory.ScheduledTasks:
                    debloatTasks.Add(card);
                    break;
            }
        }

        static IReadOnlyList<TweakCard> Sorted(List<TweakCard> cards) => cards
            .OrderBy(c => c.Risk == TweakRisk.Safe ? 0 : c.Risk == TweakRisk.Caution ? 1 : 2)
            .ThenByDescending(c => c.Impact)
            .ThenBy(c => c.Title, StringComparer.OrdinalIgnoreCase)
            .ToList();

        static IReadOnlyList<TweakCard> SortedRixsm(List<TweakCard> cards) => cards
            .OrderBy(c => c.GroupOrder)
            .ThenBy(c => c.Risk == TweakRisk.Safe ? 0 : c.Risk == TweakRisk.Caution ? 1 : 2)
            .ThenByDescending(c => c.Impact)
            .ThenBy(c => c.Title, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var debloatAll = Sorted(debloatApps
            .Concat(debloatServices)
            .Concat(debloatTasks)
            .Concat(debloatNewUsers)
            .ToList());

        var generalAll = Sorted(generalCore
            .Concat(advSystem)
            .Concat(advGaming)
            .Concat(advGpu)
            .Concat(advSecurity)
            .Concat(generalPrivacy)
            .Concat(generalPower)
            .ToList());

        Pages = new[]
        {
            new TweakPage(
                "general",
                "General",
                "Every everyday tweak plus the system, gaming, GPU and security tweaks from Advanced, and the Aurora Performance Plan.",
                new[]
                {
                    new TweakTab("All", generalAll),
                }),
            new TweakPage(
                "debloat",
                "Debloat",
                "Remove preinstalled apps, background services and scheduled tasks.",
                new[]
                {
                    new TweakTab("All", debloatAll),
                    new TweakTab("Apps", Sorted(debloatApps)),
                    new TweakTab("Services", Sorted(debloatServices)),
                    new TweakTab("Tasks", Sorted(debloatTasks)),
                    new TweakTab("New users", Sorted(debloatNewUsers)),
                }),
            new TweakPage(
                "network",
                "Network",
                "Every network tweak: lower latency, steadier connections and fewer background name lookups.",
                new[]
                {
                    new TweakTab("All", Sorted(networkCore.Concat(networkAdvanced).ToList())),
                }),
        };

        RixsmCards = SortedRixsm(advRixsm);
        RixsmPacks = BuildRixsmPacks(RixsmCards);

        // NoDelayPlus tweaks that do the same as an Aurora tweak reuse the same card, so both
        // panels show the same on/off state.
        foreach (var (zdKey, auroraKey) in CatalogLayout.ZeroDelayOverlaps)
        {
            if (CardsByKey.TryGetValue(auroraKey, out var shared) && CatalogLayout.ZeroDelayGroups.TryGetValue(zdKey, out var groupInfo))
            {
                advZeroDelay.Add((shared, groupInfo.Group, groupInfo.Order));
            }
        }

        ZeroDelayCards = advZeroDelay.Select(entry => entry.Card).Distinct().ToList();
        ZeroDelayPacks = BuildPanelPacks(advZeroDelay, ZeroDelayPackInfo);
        NearPingCards = advNearPing.Select(entry => entry.Card).OrderBy(c => c.Title, StringComparer.OrdinalIgnoreCase).ToList();
        NearPingPacks = BuildPanelPacks(advNearPing, NearPingPackInfo);
        AllCards = CardsByKey.Values.ToList();
        QuickMisc = CardsFor(CatalogLayout.QuickMisc);
        QuickQol = Sorted(qol);
    }

    private static readonly IReadOnlyDictionary<string, (string Description, string Icon)> PackInfo =
        new Dictionary<string, (string Description, string Icon)>(StringComparer.OrdinalIgnoreCase)
        {
            ["Lowering Processes"] = ("Stops background processes you do not need: Bluetooth, Store, printer and more.", "cpu"),
            ["Mouse Tweaks"] = ("Mouse acceleration and input queue tweaks for a faster, more direct feel.", "sliders"),
            ["Network"] = ("AFD and network throttling tweaks for lower ping and steadier online play.", "network"),
            ["Windows Tweaks"] = ("Telemetry, Explorer settings, I/O priority, menu delay and CPU tweaks.", "window"),
            ["Cleanup and Debloat"] = ("Clear temp files, remove preinstalled apps and shut down Edge background tasks.", "trash"),
            ["Gaming"] = ("Fortnite settings tweak from Risxm's pack.", "gaming"),
            ["NVIDIA Pack"] = ("NVIDIA service and telemetry tweaks. For NVIDIA graphics cards only.", "gpu"),
            ["AMD Pack"] = ("AMD power, clock gating, latency, media and UMD tweaks. For AMD graphics cards only.", "gpu"),
        };

    private static IReadOnlyList<TweakPack> BuildRixsmPacks(IReadOnlyList<TweakCard> cards) => cards
        .GroupBy(c => c.Group, StringComparer.OrdinalIgnoreCase)
        .Where(g => !string.IsNullOrWhiteSpace(g.Key))
        .OrderBy(g => g.Min(c => c.GroupOrder))
        .Select(g =>
        {
            var info = PackInfo.TryGetValue(g.Key, out var known)
                ? known
                : (Description: "Tweaks from Risxm's pack.", Icon: "folder");
            return new TweakPack(g.Key, info.Description, info.Icon, g.ToList());
        })
        .ToList();

    private static readonly IReadOnlyDictionary<string, (string Description, string Icon)> ZeroDelayPackInfo =
        new Dictionary<string, (string Description, string Icon)>(StringComparer.OrdinalIgnoreCase)
        {
            ["Background"] = ("Stop apps and Windows features from running, loading or interrupting you while you play.", "apps"),
            ["Privacy"] = ("Cut the data collection that runs quietly in the background. More privacy, and fewer things competing with your game.", "privacy"),
            ["Services"] = ("Stop non-essential Windows services from starting with your PC. Core services, security and drivers are never touched.", "services"),
            ["Desktop & Visuals"] = ("Cut the little waits and animations that make Windows feel slow between games.", "window"),
            ["Gaming"] = ("Let Windows give your game priority and stop background work from getting in the way.", "gaming"),
            ["Explorer & Taskbar"] = ("Remove ads and nags from File Explorer, Start and the taskbar, and make them faster to use.", "folder"),
            ["Mouse & Keyboard"] = ("Make every click, flick and key press land exactly the way you made it.", "sliders"),
            ["Network"] = ("Stop Windows from holding back game traffic or using your bandwidth in the background.", "network"),
            ["System & Memory"] = ("Keep Windows core in memory, cut needless disk writes and get out of frozen apps faster.", "cpu"),
            ["Power"] = ("Stop power saving from putting your CPU and USB devices to sleep between frames.", "power"),
            ["Audio"] = ("Stop Windows from turning your game down, interrupting it with pings, or capping your headset volume.", "spark"),
        };

    private static readonly IReadOnlyDictionary<string, (string Description, string Icon)> NearPingPackInfo =
        new Dictionary<string, (string Description, string Icon)>(StringComparer.OrdinalIgnoreCase)
        {
            ["Wi-Fi Tuning"] = ("Set the safe Wi-Fi adapter options, turn on streaming mode and pause background scans.", "network"),
            ["Game Traffic"] = ("Tag game UDP traffic with DSCP 40 priority and limit upload speed for background apps.", "zap"),
            ["Game Regions"] = ("Set Rainbow Six Siege to pick the lowest-ping data center.", "gaming"),
            ["Network Tools"] = ("Reconnect the Wi-Fi adapter or flush the DNS cache.", "refresh"),
        };

    private static IReadOnlyList<TweakPack> BuildPanelPacks(
        IReadOnlyList<(TweakCard Card, string Group, int Order)> entries,
        IReadOnlyDictionary<string, (string Description, string Icon)> infoByGroup) => entries
        .GroupBy(entry => entry.Group, StringComparer.OrdinalIgnoreCase)
        .Where(g => !string.IsNullOrWhiteSpace(g.Key))
        .OrderBy(g => g.Min(entry => entry.Order))
        .Select(g =>
        {
            var info = infoByGroup.TryGetValue(g.Key, out var known)
                ? known
                : (Description: "Tweaks in this folder.", Icon: "folder");
            var cards = g
                .OrderBy(entry => entry.Order)
                .ThenBy(entry => entry.Card.Risk == TweakRisk.Safe ? 0 : entry.Card.Risk == TweakRisk.Caution ? 1 : 2)
                .ThenByDescending(entry => entry.Card.Impact)
                .ThenBy(entry => entry.Card.Title, StringComparer.OrdinalIgnoreCase)
                .Select(entry => entry.Card)
                .ToList();
            return new TweakPack(g.Key, info.Description, info.Icon, cards);
        })
        .ToList();

    private static TweakCard CreateCard(AuroraTweaks.Core.Abstractions.IOptimization tweak, string group, int groupOrder)
    {
        var info = tweak.GetInfo();
        var risk = info.Risk switch
        {
            RiskLevel.Risky => TweakRisk.Risky,
            RiskLevel.Moderate => TweakRisk.Caution,
            _ => TweakRisk.Safe,
        };

        var riskNote = info.RiskNote;
        if (risk == TweakRisk.Caution && string.IsNullOrWhiteSpace(riskNote))
        {
            riskNote = "This changes how Windows behaves. It can be undone from the same switch.";
        }

        var presets = Array.Empty<TweakPreset>();
        if (tweak.Key.Equals("power.aurora-powerplan", StringComparison.OrdinalIgnoreCase))
        {
            presets = new[]
            {
                new TweakPreset { Label = "Aurora Performance Plan", Badge = "Recommended", IsRecommended = true, Hint = "Low-latency plan tuned by Aurora. Replaces the active plan until you switch back." },
                new TweakPreset { Label = "High performance", Badge = "Windows", Hint = "The built-in Windows High performance plan." },
                new TweakPreset { Label = "Balanced", Badge = "Windows", Hint = "The built-in Windows Balanced plan. Lowest power use." },
            };
        }

        return new TweakCard
        {
            Key = tweak.Key,
            Id = tweak.Id,
            Title = tweak.Key.Equals("power.aurora-powerplan", StringComparison.OrdinalIgnoreCase)
                ? "Aurora Performance Plan"
                : info.Name,
            Summary = info.ShortDescription,
            Details = info.ShortDescription,
            RiskNote = riskNote,
            ConditionNote = info.ConditionDescription,
            CategoryName = info.CategoryName,
            Group = group,
            GroupOrder = groupOrder,
            Tags = info.Tags,
            Impact = TweakRating.Impact(info),
            FpsGain = TweakRating.FpsGain(info),
            LatencyGainMs = TweakRating.LatencyGainMs(info),
            PingGainMs = TweakRating.PingGainMs(info),
            PrivacyScore = TweakRating.Privacy(info),
            Risk = risk,
            Icon = TweakRating.IconFor(info),
            RequiresReboot = info.RequiresReboot,
            Presets = presets,
        };
    }
}
