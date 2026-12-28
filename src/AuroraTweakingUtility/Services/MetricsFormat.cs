namespace AuroraTweakingUtility.Services;

public static class MetricsFormat
{
    /// <summary>Formats a rate in kilobits per second as a short number and its unit.</summary>
    public static (string Value, string Unit) Rate(double kbps)
    {
        return kbps >= 1000
            ? ((kbps / 1000).ToString("0.00"), "Mbps")
            : (kbps.ToString("0"), "Kbps");
    }

    public static string RateLong(double kbps)
    {
        var (value, unit) = Rate(kbps);
        return $"{value} {unit}";
    }

    /// <summary>Compact rate for tight rows, for example "1.1 Mbps" or "643 Kbps".</summary>
    public static string RateShort(double kbps) =>
        kbps >= 1000 ? $"{(kbps / 1000).ToString("0.#")} Mbps" : $"{kbps:0} Kbps";

    public static string Gb(double value) => value >= 100 ? value.ToString("0") : value.ToString("0.0");

    public static string Uptime(TimeSpan time)
    {
        if (time.TotalDays >= 1)
        {
            return $"{(int)time.TotalDays}d {time.Hours}h {time.Minutes}m";
        }

        return $"{time.Hours}:{time.Minutes:00}:{time.Seconds:00}";
    }
}
