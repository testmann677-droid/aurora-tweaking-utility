namespace AuroraTweaks.Core.Insights;

/// <summary>The NearPing panel shown on the Advanced page.</summary>
public static partial class CatalogLayout
{
    /// <summary>Tweaks of the NearPing panel.</summary>
    public static readonly IReadOnlySet<string> NearPingKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "np.wifi-driver-settings",
        "np.wifi-streaming-mode",
        "np.wifi-pause-scans",
        "np.qos-udp-games",
        "np.upload-cap-1",
        "np.upload-cap-2",
        "np.upload-cap-5",
        "np.upload-cap-10",
        "np.siege-region-default",
        "np.wifi-reconnect",
        "np.flush-dns",
    };

    /// <summary>Card groups inside the NearPing tab: name and display order.</summary>
    public static readonly IReadOnlyDictionary<string, (string Group, int Order)> NearPingGroups =
        new Dictionary<string, (string Group, int Order)>(StringComparer.OrdinalIgnoreCase)
        {
            ["np.wifi-driver-settings"] = ("Wi-Fi Tuning", 10),
            ["np.wifi-streaming-mode"] = ("Wi-Fi Tuning", 10),
            ["np.wifi-pause-scans"] = ("Wi-Fi Tuning", 10),
            ["np.qos-udp-games"] = ("Game Traffic", 20),
            ["np.upload-cap-1"] = ("Game Traffic", 20),
            ["np.upload-cap-2"] = ("Game Traffic", 20),
            ["np.upload-cap-5"] = ("Game Traffic", 20),
            ["np.upload-cap-10"] = ("Game Traffic", 20),
            ["np.siege-region-default"] = ("Game Regions", 30),
            ["np.wifi-reconnect"] = ("Network Tools", 40),
            ["np.flush-dns"] = ("Network Tools", 40),
        };
}
