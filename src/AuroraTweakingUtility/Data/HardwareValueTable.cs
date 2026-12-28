using System.Globalization;
using System.Text;
using AuroraTweakingUtility.Services;

namespace AuroraTweakingUtility.Data;

public sealed record HardwareValueEntry(string Kind, string Name, double Score, int PriceEuro, params string[] Aliases);

public sealed record ValueEstimate(
    string PartId,
    int BeforeEuro,
    int AfterEuro,
    int SavedEuro,
    string? BehavesLike,
    bool BehavesExact);

/// <summary>
/// Offline estimate tables: stock benchmark score (0-10 scale, from Cinebench and 3DMark results)
/// and typical used-market prices. Prices are estimates as of December 2026.
/// </summary>
public static class HardwareValueTable
{
    public const string AsOf = "December 2026";

    private static readonly HardwareValueEntry[] Cpu =
    {
        new("cpu", "Ryzen 5 5600X", 6.2, 105, "ryzen 5 5600x", "ryzen55600x"),
        new("cpu", "Ryzen 5 5600", 6.0, 95, "ryzen 5 5600", "ryzen55600"),
        new("cpu", "Ryzen 5 5500", 5.4, 75, "ryzen 5 5500", "ryzen55500"),
        new("cpu", "Ryzen 5 5600G", 5.8, 85, "ryzen 5 5600g", "ryzen55600g"),
        new("cpu", "Ryzen 5 3600", 5.0, 65, "ryzen 5 3600", "ryzen53600"),
        new("cpu", "Ryzen 5 2600", 4.2, 50, "ryzen 5 2600", "ryzen52600"),
        new("cpu", "Ryzen 3 3200G", 3.6, 45, "ryzen 3 3200g", "ryzen33200g"),
        new("cpu", "Ryzen 7 5700X", 6.6, 130, "ryzen 7 5700x", "ryzen75700x"),
        new("cpu", "Ryzen 7 5800X3D", 7.6, 230, "ryzen 7 5800x3d", "ryzen75800x3d"),
        new("cpu", "Ryzen 7 3700X", 5.6, 85, "ryzen 7 3700x", "ryzen73700x"),
        new("cpu", "Ryzen 9 5900X", 7.4, 180, "ryzen 9 5900x", "ryzen95900x"),
        new("cpu", "Ryzen 9 5950X", 7.9, 240, "ryzen 9 5950x", "ryzen95950x"),
        new("cpu", "Ryzen 5 7500F", 6.8, 130, "ryzen 5 7500f", "ryzen57500f"),
        new("cpu", "Ryzen 5 7600", 7.0, 160, "ryzen 5 7600", "ryzen57600"),
        new("cpu", "Ryzen 7 7700X", 7.7, 220, "ryzen 7 7700x", "ryzen77700x"),
        new("cpu", "Ryzen 7 7800X3D", 8.8, 330, "ryzen 7 7800x3d", "ryzen77800x3d"),
        new("cpu", "Ryzen 9 7900X", 8.5, 300, "ryzen 9 7900x", "ryzen97900x"),
        new("cpu", "Ryzen 9 7950X", 9.1, 400, "ryzen 9 7950x", "ryzen97950x"),
        new("cpu", "Core i3-12100F", 5.8, 70, "i3-12100f", "i312100f"),
        new("cpu", "Core i5-9400F", 4.6, 55, "i5-9400f", "i59400f"),
        new("cpu", "Core i5-10400F", 5.0, 65, "i5-10400f", "i510400f"),
        new("cpu", "Core i5-11400F", 5.5, 80, "i5-11400f", "i511400f"),
        new("cpu", "Core i5-12400F", 6.4, 110, "i5-12400f", "i512400f"),
        new("cpu", "Core i5-13400F", 6.8, 140, "i5-13400f", "i513400f"),
        new("cpu", "Core i5-13600K", 7.6, 200, "i5-13600k", "i513600k"),
        new("cpu", "Core i7-9700K", 5.8, 85, "i7-9700k", "i79700k"),
        new("cpu", "Core i7-10700K", 6.2, 100, "i7-10700k", "i710700k"),
        new("cpu", "Core i7-11700K", 6.6, 120, "i7-11700k", "i711700k"),
        new("cpu", "Core i7-12700K", 7.4, 180, "i7-12700k", "i712700k"),
        new("cpu", "Core i7-13700K", 8.2, 260, "i7-13700k", "i713700k"),
        new("cpu", "Core i9-12900K", 8.0, 230, "i9-12900k", "i912900k"),
        new("cpu", "Core i9-13900K", 9.0, 380, "i9-13900k", "i913900k"),
        new("cpu", "Core i9-14900K", 9.3, 450, "i9-14900k", "i914900k"),
    };

    private static readonly HardwareValueEntry[] Gpu =
    {
        new("gpu", "GeForce GTX 1650", 4.5, 90, "gtx 1650", "gtx1650"),
        new("gpu", "GeForce GTX 1660 Super", 5.2, 120, "gtx 1660 super", "gtx1660super"),
        new("gpu", "GeForce RTX 2060", 5.8, 150, "rtx 2060", "rtx2060"),
        new("gpu", "Radeon RX 5600 XT", 6.0, 140, "rx 5600 xt", "rx5600xt"),
        new("gpu", "Radeon RX 6600 XT", 6.6, 170, "rx 6600 xt", "rx6600xt"),
        new("gpu", "GeForce RTX 3060", 7.0, 190, "rtx 3060", "rtx3060"),
        new("gpu", "Radeon RX 7600", 7.1, 210, "rx 7600", "rx7600"),
        new("gpu", "GeForce RTX 4060", 7.3, 230, "rtx 4060", "rtx4060"),
        new("gpu", "Radeon RX 6700 XT", 7.4, 220, "rx 6700 xt", "rx6700xt"),
        new("gpu", "GeForce RTX 3060 Ti", 7.5, 220, "rtx 3060 ti", "rtx3060ti"),
        new("gpu", "Radeon RX 6750 XT", 7.6, 250, "rx 6750 xt", "rx6750xt"),
        new("gpu", "GeForce RTX 3070", 7.7, 250, "rtx 3070", "rtx3070"),
        new("gpu", "GeForce RTX 4060 Ti", 7.9, 290, "rtx 4060 ti", "rtx4060ti"),
        new("gpu", "Radeon RX 7700 XT", 8.0, 330, "rx 7700 xt", "rx7700xt"),
        new("gpu", "Radeon RX 7800 XT", 8.2, 380, "rx 7800 xt", "rx7800xt"),
        new("gpu", "Radeon RX 6800 XT", 8.2, 360, "rx 6800 xt", "rx6800xt"),
        new("gpu", "GeForce RTX 4070", 8.3, 380, "rtx 4070", "rtx4070"),
        new("gpu", "GeForce RTX 4070 Super", 8.6, 470, "rtx 4070 super", "rtx4070super"),
        new("gpu", "GeForce RTX 4080", 9.0, 650, "rtx 4080", "rtx4080"),
        new("gpu", "Radeon RX 7900 XTX", 9.3, 750, "rx 7900 xtx", "rx7900xtx"),
        new("gpu", "GeForce RTX 4090", 9.6, 1100, "rtx 4090", "rtx4090"),
    };

    private static readonly HardwareValueEntry[] Ram =
    {
        new("ram", "8 GB DDR4", 3.5, 12),
        new("ram", "16 GB DDR4", 5.0, 25),
        new("ram", "32 GB DDR4", 6.2, 45),
        new("ram", "16 GB DDR5", 6.0, 40),
        new("ram", "32 GB DDR5", 7.2, 68),
        new("ram", "64 GB DDR5", 8.0, 130),
    };

    private static readonly HardwareValueEntry[] Storage =
    {
        new("storage", "1 TB Hard Drive", 3.0, 15),
        new("storage", "2 TB Hard Drive", 3.5, 25),
        new("storage", "512 GB SATA SSD", 6.0, 20),
        new("storage", "1 TB SATA SSD", 6.5, 35),
        new("storage", "1 TB NVMe SSD", 7.5, 50),
        new("storage", "2 TB NVMe SSD", 8.2, 90),
        new("storage", "4 TB NVMe SSD", 8.8, 180),
    };

    private static string KindOf(DetectedComponent component) => component.Id.Trim().ToLowerInvariant() switch
    {
        "cpu" => "cpu",
        "gpu" or "graphics" => "gpu",
        "ram" or "memory" => "ram",
        "storage" or "disk" or "drive" => "storage",
        _ => string.Empty,
    };

    public static bool IsPriced(DetectedComponent component) => KindOf(component).Length > 0;

    private static HardwareValueEntry[] TableFor(string kind) => kind switch
    {
        "cpu" => Cpu,
        "gpu" => Gpu,
        "ram" => Ram,
        "storage" => Storage,
        _ => Array.Empty<HardwareValueEntry>(),
    };

    private static string Normalize(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var ch in text.ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(ch))
            {
                builder.Append(ch);
            }
        }
        return builder.ToString();
    }

    private static HardwareValueEntry? MatchByModel(DetectedComponent component, string kind)
    {
        var model = Normalize(component.Model + " " + component.Title);
        foreach (var entry in TableFor(kind).OrderByDescending(e => e.Aliases.Length == 0 ? 0 : e.Aliases.Max(a => a.Length)))
        {
            foreach (var alias in entry.Aliases)
            {
                var needle = Normalize(alias);
                if (needle.Length > 0 && model.Contains(needle, StringComparison.Ordinal))
                {
                    return entry;
                }
            }
        }
        return null;
    }

    private static HardwareValueEntry Nearest(string kind, double score)
    {
        return TableFor(kind).OrderBy(e => Math.Abs(e.Score - score)).First();
    }

    private static int PriceFor(DetectedComponent component, string kind)
    {
        if (kind == "ram")
        {
            var text = (component.Detail + " " + component.Model).ToLowerInvariant();
            var gb = ExtractFirstNumber(text, "gb");
            if (gb > 0)
            {
                var gen = text.Contains("ddr5") ? "DDR5" : "DDR4";
                var entry = Ram.FirstOrDefault(e => e.Name == $"{gb:0} GB {gen}");
                if (entry is not null)
                {
                    return entry.PriceEuro;
                }
            }
            return Nearest(kind, component.Score).PriceEuro;
        }

        if (kind == "storage")
        {
            var text = (component.Detail + " " + component.Model).ToLowerInvariant();
            var gb = ExtractFirstNumber(text, "gb");
            var tb = ExtractFirstNumber(text, "tb");
            var sizeGb = tb > 0 ? tb * 1024 : gb;
            var hdd = text.Contains("hard drive") || text.Contains("hdd");
            var nvme = text.Contains("nvme");
            HardwareValueEntry? entry = null;
            if (sizeGb > 0)
            {
                if (hdd)
                {
                    entry = sizeGb >= 1500 ? Storage.First(e => e.Name == "2 TB Hard Drive") : Storage.First(e => e.Name == "1 TB Hard Drive");
                }
                else if (nvme)
                {
                    entry = sizeGb switch
                    {
                        >= 3500 => Storage.First(e => e.Name == "4 TB NVMe SSD"),
                        >= 1500 => Storage.First(e => e.Name == "2 TB NVMe SSD"),
                        >= 700 => Storage.First(e => e.Name == "1 TB NVMe SSD"),
                        _ => Storage.First(e => e.Name == "1 TB NVMe SSD"),
                    };
                }
                else
                {
                    entry = sizeGb >= 700 ? Storage.First(e => e.Name == "1 TB SATA SSD") : Storage.First(e => e.Name == "512 GB SATA SSD");
                }
            }
            return (entry ?? Nearest(kind, component.Score)).PriceEuro;
        }

        var matched = MatchByModel(component, kind);
        return (matched ?? Nearest(kind, component.Score)).PriceEuro;
    }

    private static double ExtractFirstNumber(string text, string unit)
    {
        var index = text.IndexOf(unit, StringComparison.Ordinal);
        if (index <= 0)
        {
            return 0;
        }

        var start = index - 1;
        while (start >= 0 && (char.IsDigit(text[start]) || text[start] == '.' || text[start] == ',' || text[start] == ' '))
        {
            start--;
        }

        var slice = text.Substring(start + 1, index - start - 1).Replace(",", ".").Trim();
        return double.TryParse(slice, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0;
    }

    /// <summary>Before price and saved value for one part after tweaks. Network is not in the price table.</summary>
    public static ValueEstimate Evaluate(DetectedComponent component, double afterScore)
    {
        var kind = KindOf(component);
        if (kind.Length == 0)
        {
            return new ValueEstimate(component.Id, 0, 0, 0, null, false);
        }

        var before = PriceFor(component, kind);
        if (afterScore <= component.Score + 0.049)
        {
            return new ValueEstimate(component.Id, before, before, 0, null, false);
        }

        var nearest = Nearest(kind, afterScore);
        var saved = Math.Max(0, nearest.PriceEuro - before);
        var exact = Math.Abs(nearest.Score - afterScore) <= 0.3;
        return new ValueEstimate(component.Id, before, before + saved, saved, nearest.Name, exact);
    }

    public static int PcValue(IEnumerable<DetectedComponent> components) =>
        components.Where(IsPriced).Sum(c => PriceFor(c, KindOf(c)));
}
