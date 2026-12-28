using System.Globalization;
using System.Text.RegularExpressions;

namespace AuroraTweaks.Core.Insights;

public sealed record CpuFacts(string Name, int Cores, int Threads, double MaxClockGhz);
public sealed record GpuFacts(string Name, double VramGb, bool IsMobile);
public sealed record RamFacts(double TotalGb, int Modules, int SpeedMhz, string MemoryType);
public sealed record StorageFacts(string Model, string MediaType, string BusType, double SizeGb, double FreePercent);
public sealed record NetworkFacts(string Name, string Kind, double LinkMbps);

public sealed record ScoreResult(double Score, string Verdict, string Why);

/// <summary>
/// Brutally honest 0-10 component scores. The rules are deliberately conservative:
/// a mainstream part lands near 7, only current high-end parts reach 9, and old or
/// low-end parts score low. Every score comes with a plain-English verdict and reason.
/// </summary>
public static class ComponentScorer
{
    public static ScoreResult ScoreCpu(CpuFacts facts)
    {
        var name = (facts.Name ?? string.Empty).Trim();
        var upper = name.ToUpperInvariant();
        var cores = Math.Max(0, facts.Cores);
        var threads = Math.Max(0, facts.Threads);
        double score;
        string family;

        if (upper.Contains("RYZEN") || upper.Contains("THREADRIPPER"))
        {
            var threadripper = upper.Contains("THREADRIPPER");
            double baseScore;
            if (upper.Contains("RYZEN AI 9") || upper.Contains("RYZEN AI MAX")) baseScore = 8.8;
            else if (upper.Contains("RYZEN AI 7")) baseScore = 7.6;
            else if (upper.Contains("RYZEN AI 5")) baseScore = 6.6;
            else if (upper.Contains("RYZEN 9") || threadripper) baseScore = threadripper ? 9.0 : 8.6;
            else if (upper.Contains("RYZEN 7")) baseScore = 7.4;
            else if (upper.Contains("RYZEN 5")) baseScore = 6.3;
            else if (upper.Contains("RYZEN 3")) baseScore = 5.0;
            else baseScore = 6.0;

            var gen = 5000;
            var m = Regex.Match(upper, @"RYZEN\s+(?:AI\s+)?(?:\d\s+)?(\d{4})");
            if (m.Success && int.TryParse(m.Groups[1].Value, out var model))
            {
                gen = model / 1000 * 1000;
            }
            else if (Regex.IsMatch(upper, @"\b(?:AI\s+)?(?:MAX\+?\s+)?(?:395|390|392|385|370|365|360|350|340|330)\b"))
            {
                baseScore = upper.Contains("MAX") ? 8.8 : 7.0;
            }

            var genAdj = gen switch
            {
                <= 2000 => -1.3,
                3000 => -0.7,
                4000 => -0.5,
                5000 => 0.0,
                7000 => 0.3,
                8000 => -0.1,
                9000 => 0.4,
                _ => 0.0
            };
            var x3d = upper.Contains("X3D") ? 0.6 : 0.0;
            var coreAdj = CoreAdjustment(cores);
            score = baseScore + genAdj + x3d + coreAdj;
            family = threadripper ? "AMD Ryzen Threadripper"
                : $"AMD Ryzen {GenLabel(gen)}";
        }
        else if (upper.Contains("INTEL") || upper.Contains("CORE") || upper.Contains("PENTIUM") || upper.Contains("CELERON") || upper.Contains("ATOM"))
        {
            double baseScore;
            var generation = 0;
            if (upper.Contains("CORE ULTRA 9")) { baseScore = 8.9; generation = UltraSeries(upper); }
            else if (upper.Contains("CORE ULTRA 7")) { baseScore = 7.9; generation = UltraSeries(upper); }
            else if (upper.Contains("CORE ULTRA 5")) { baseScore = 6.8; generation = UltraSeries(upper); }
            else if (Regex.IsMatch(upper, @"\bCORE\s*I9\b") || Regex.IsMatch(upper, @"\bI9[-\s]")) { baseScore = 8.3; generation = IntelGeneration(upper); }
            else if (Regex.IsMatch(upper, @"\bCORE\s*I7\b") || Regex.IsMatch(upper, @"\bI7[-\s]")) { baseScore = 7.1; generation = IntelGeneration(upper); }
            else if (Regex.IsMatch(upper, @"\bCORE\s*I5\b") || Regex.IsMatch(upper, @"\bI5[-\s]")) { baseScore = 6.1; generation = IntelGeneration(upper); }
            else if (Regex.IsMatch(upper, @"\bCORE\s*I3\b") || Regex.IsMatch(upper, @"\bI3[-\s]")) { baseScore = 4.8; generation = IntelGeneration(upper); }
            else if (Regex.IsMatch(upper, @"\bCORE\s*9\b")) { baseScore = 8.6; generation = IntelGeneration(upper); }
            else if (Regex.IsMatch(upper, @"\bCORE\s*7\b")) { baseScore = 7.6; generation = IntelGeneration(upper); }
            else if (Regex.IsMatch(upper, @"\bCORE\s*5\b")) { baseScore = 6.5; generation = IntelGeneration(upper); }
            else if (Regex.IsMatch(upper, @"\bCORE\s*3\b")) { baseScore = 5.0; generation = IntelGeneration(upper); }
            else if (upper.Contains("PENTIUM") || upper.Contains("CELERON") || upper.Contains("ATOM")) { baseScore = 3.2; generation = 0; }
            else { baseScore = 6.0; generation = 0; }

            var genAdj = generation switch
            {
                <= 0 => 0.0,
                <= 7 => -1.6,
                8 or 9 => -0.9,
                10 => -0.3,
                11 => -0.2,
                12 or 13 or 14 => 0.2,
                _ => 0.0
            };
            if (upper.Contains("CORE ULTRA") && generation >= 200) genAdj = 0.2;
            var suffixAdj = Regex.IsMatch(upper, @"\b\d{3,5}(K|KF|KS|KX)\b") ? 0.1
                : Regex.IsMatch(upper, @"\b\d{3,5}T\b") ? -0.3 : 0.0;
            score = baseScore + genAdj + suffixAdj + CoreAdjustment(cores);
            var brand = upper.Contains("CORE ULTRA") ? "Intel Core Ultra" : "Intel Core";
            family = generation > 0 ? $"{brand} ({generation}{(upper.Contains("CORE ULTRA") ? " series" : "th gen")})" : brand;
        }
        else if (cores <= 0)
        {
            return new ScoreResult(4.5, "Unknown chip", "The processor model could not be read, so this is a cautious mid-range guess. Apply Safe tweaks only.");
        }
        else
        {
            score = 3.5 + cores * 0.35 + threads * 0.08;
            family = "processor";
        }

        score = Math.Clamp(Math.Round(score, 1), 0.5, 9.8);
        var verdict = CpuVerdict(score);
        var spec = cores > 0 ? $"{cores} cores / {Math.Max(threads, cores)} threads" : "core count unknown";
        var why = $"{spec} · {family}. {CpuSentence(score)}";
        return new ScoreResult(score, verdict, why);
    }

    public static ScoreResult ScoreGpu(GpuFacts facts)
    {
        var name = (facts.Name ?? string.Empty).Trim();
        var upper = name.ToUpperInvariant();
        double? explicitScore = null;
        var integrated = false;

        if (upper.Length == 0 || upper.Contains("MICROSOFT BASIC") || upper.Contains("REMOTE DISPLAY") || upper.Contains("VMWARE") || upper.Contains("VIRTUAL"))
        {
            explicitScore = 0.3;
        }
        else if (Regex.IsMatch(upper, @"\bRTX\s*\d{4}") || Regex.IsMatch(upper, @"\bGTX\s*\d{3,4}") || Regex.IsMatch(upper, @"\bGT\s*\d{3}\b") || upper.Contains("MX"))
        {
            explicitScore = NvidiaScore(upper);
        }
        else if (Regex.IsMatch(upper, @"\bRX\s*\d{4}") || upper.Contains("RADEON"))
        {
            if (Regex.IsMatch(upper, @"\bRX\s*\d{4}"))
            {
                explicitScore = AmdScore(upper);
            }
            else if (upper.Contains("780M")) { explicitScore = 3.0; integrated = true; }
            else if (upper.Contains("680M")) { explicitScore = 2.8; integrated = true; }
            else if (upper.Contains("VEGA 11") || upper.Contains("VEGA 10")) { explicitScore = 2.0; integrated = true; }
            else if (upper.Contains("VEGA 8") || upper.Contains("VEGA 7")) { explicitScore = 1.6; integrated = true; }
            else { explicitScore = 1.6; integrated = true; }
        }
        else if (upper.Contains("ARC"))
        {
            explicitScore = ArcScore(upper);
        }
        else if (upper.Contains("IRIS XE")) { explicitScore = 1.8; integrated = true; }
        else if (upper.Contains("UHD")) { explicitScore = 1.2; integrated = true; }
        else if (upper.Contains("HD GRAPHICS") || upper.Contains("INTEL")) { explicitScore = 1.0; integrated = true; }

        if (explicitScore is null)
        {
            return new ScoreResult(3.0, "Unknown graphics", "The graphics adapter name could not be scored. Treat this as a basic display adapter until you check it in Task Manager.");
        }

        var score = explicitScore.Value;
        var mobile = facts.IsMobile || upper.Contains("LAPTOP") || upper.Contains("MAX-Q") || upper.Contains("MOBILE");
        if (!integrated && explicitScore > 1.5)
        {
            if (mobile) score -= upper.Contains("MAX-Q") ? 1.0 : 0.8;
            if (facts.VramGb >= 16) score += 0.2;
            else if (facts.VramGb >= 12) score += 0.15;
            else if (facts.VramGb > 0 && facts.VramGb <= 4) score -= 0.3;
        }

        score = Math.Clamp(Math.Round(score, 1), 0.2, 10.0);
        var verdict = GpuVerdict(score, integrated);
        var vram = facts.VramGb >= 1 && !integrated ? $"{facts.VramGb.ToString("0.#", CultureInfo.InvariantCulture)} GB VRAM · " : integrated ? "Integrated graphics · " : string.Empty;
        var why = $"{vram}{ShortGpuName(name)}{(mobile && !integrated ? " · laptop version" : string.Empty)}. {GpuSentence(score, integrated)}";
        return new ScoreResult(score, verdict, why);
    }

    public static ScoreResult ScoreRam(RamFacts facts)
    {
        var total = Math.Max(0, facts.TotalGb);
        var score = total switch
        {
            >= 128 => 9.6,
            >= 64 => 9.2,
            >= 48 => 8.8,
            >= 32 => 8.3,
            >= 24 => 7.5,
            >= 16 => 6.5,
            >= 12 => 5.6,
            >= 8 => 4.2,
            >= 4 => 2.2,
            > 0 => 1.0,
            _ => 4.0
        };

        var speed = facts.SpeedMhz;
        score += speed switch
        {
            >= 6000 => 0.3,
            >= 5200 => 0.2,
            >= 4800 => 0.1,
            >= 3600 => 0.0,
            >= 3200 => -0.05,
            >= 2666 => -0.15,
            > 0 => -0.35,
            _ => 0.0
        };
        var type = (facts.MemoryType ?? string.Empty).ToUpperInvariant();
        score += type.Contains("DDR5") ? 0.2 : type.Contains("DDR3") ? -0.5 : type.Contains("DDR2") ? -1.0 : 0.0;
        if (facts.Modules == 1 && total >= 8) score -= 0.6;
        else if (facts.Modules == 2) score += 0.1;
        else if (facts.Modules >= 4) score += 0.15;

        score = Math.Clamp(Math.Round(score, 1), 0.5, 9.8);
        var verdict = total switch
        {
            >= 64 => "Plenty",
            >= 32 => "Comfortable",
            >= 23 => "Good",
            >= 15 => "Enough for gaming",
            >= 11 => "Tight",
            >= 8 => "Too low for modern gaming",
            _ => "Barely enough for Windows"
        };

        var typeText = type.Length > 0 && type != "UNKNOWN" ? type + " " : string.Empty;
        var speedText = speed > 0 ? $"{speed} MT/s" : "speed unknown";
        var modules = facts.Modules > 0 ? $"{facts.Modules} module{(facts.Modules == 1 ? string.Empty : "s")}" : "module count unknown";
        var channel = facts.Modules == 1 && total >= 8 ? " Single-channel memory costs real frame rate; add a matching stick." : string.Empty;
        var why = $"{total.ToString("0.#", CultureInfo.InvariantCulture)} GB {typeText}at {speedText} · {modules}.{channel} {RamSentence(total)}";
        return new ScoreResult(score, verdict, why.Trim());
    }

    public static ScoreResult ScoreStorage(StorageFacts facts)
    {
        var media = (facts.MediaType ?? string.Empty).ToUpperInvariant();
        var bus = (facts.BusType ?? string.Empty).ToUpperInvariant();
        var size = Math.Max(0, facts.SizeGb);
        var free = Math.Clamp(facts.FreePercent, 0, 100);
        var ssd = media.Contains("SSD") || bus.Contains("NVME");
        var nvme = bus.Contains("NVME");
        var hdd = media.Contains("HDD");
        var emmc = media.Contains("EMMC");
        var usb = bus.Contains("USB");
        var known = ssd || hdd || emmc || usb;

        double score = nvme ? 8.6
            : hdd ? 2.8
            : emmc ? 2.0
            : usb ? 2.4
            : ssd ? (bus.Contains("SATA") ? 6.8 : 6.5)
            : 5.0;

        if (!known)
        {
            score = 5.0;
        }
        else if (ssd)
        {
            if (size >= 2000) score += 0.5;
            else if (size >= 1000) score += 0.3;
            else if (size > 0 && size < 512) score -= 0.4;
            else if (size > 0 && size < 256) score -= 0.8;
        }
        else
        {
            if (size >= 2000) score += 0.2;
            else if (size > 0 && size < 256) score -= 0.6;
        }

        if (free > 0)
        {
            if (free < 8) score -= 0.9;
            else if (free < 15) score -= 0.5;
            else if (free < 25) score -= 0.2;
            else if (free >= 50) score += 0.1;
        }

        score = Math.Clamp(Math.Round(score, 1), 0.5, 9.8);
        var kind = !known ? "drive" : nvme ? "NVMe SSD" : ssd ? (bus.Contains("SATA") ? "SATA SSD" : "SSD") : hdd ? "hard drive" : emmc ? "eMMC storage" : "USB drive";
        var verdict = score switch
        {
            >= 8.5 => "Fast NVMe SSD",
            >= 7.0 => "Good SSD",
            >= 5.5 => "SSD-level",
            >= 3.5 => "Slow by modern standards",
            >= 2.2 => "Very slow",
            _ => "Painfully slow"
        };
        var space = free > 0 ? $"{free.ToString("0", CultureInfo.InvariantCulture)}% free" : "free space unknown";
        var sizeText = size > 0 ? $"{size.ToString("0", CultureInfo.InvariantCulture)} GB " : string.Empty;
        var why = $"{sizeText}{kind} · {space}. {StorageSentence(score, hdd, free)}";
        return new ScoreResult(score, verdict, why.Trim());
    }

    public static ScoreResult ScoreNetwork(NetworkFacts facts)
    {
        var kind = (facts.Kind ?? "None").Trim();
        var name = (facts.Name ?? string.Empty).ToUpperInvariant();
        var link = Math.Max(0, facts.LinkMbps);
        double score;
        string kindText;

        if (kind.Equals("None", StringComparison.OrdinalIgnoreCase))
        {
            return new ScoreResult(1.0, "Offline", "No active Ethernet or Wi-Fi adapter was found. Connect a cable or join a network, then rescan.");
        }

        if (kind.Equals("Ethernet", StringComparison.OrdinalIgnoreCase))
        {
            score = link switch
            {
                >= 10000 => 9.6,
                >= 2500 => 9.0,
                >= 1000 => 8.0,
                >= 100 => 4.5,
                > 0 => 3.0,
                _ => 7.0
            };
            kindText = link >= 1 ? $"{link.ToString("0.#", CultureInfo.InvariantCulture)} Mbps Ethernet" : "Ethernet";
        }
        else if (kind.StartsWith("Wi", StringComparison.OrdinalIgnoreCase))
        {
            var wifi7 = name.Contains("WI-FI 7") || Regex.IsMatch(name, @"\bBE\d{3,4}\b");
            var wifi6e = name.Contains("WI-FI 6E") || name.Contains("6E");
            var wifi6 = name.Contains("WI-FI 6") || Regex.IsMatch(name, @"\bAX\d{2,4}\b");
            var wifi5 = name.Contains("WI-FI 5") || Regex.IsMatch(name, @"\bAC\d{3,4}\b") || name.Contains("AC ");
            if (wifi7 || link >= 4000) { score = 8.3; kindText = "Wi-Fi 7"; }
            else if (wifi6e) { score = 7.6; kindText = "Wi-Fi 6E"; }
            else if (wifi6 || link >= 1000) { score = 7.2; kindText = "Wi-Fi 6"; }
            else if (wifi5 || link >= 300) { score = 5.8; kindText = "Wi-Fi 5"; }
            else { score = 4.2; kindText = "older Wi-Fi"; }
        }
        else
        {
            score = 5.0;
            kindText = kind;
        }

        if (link > 0 && kind.StartsWith("Wi", StringComparison.OrdinalIgnoreCase))
        {
            kindText += $" (link {link.ToString("0", CultureInfo.InvariantCulture)} Mbps)";
        }

        score = Math.Clamp(Math.Round(score, 1), 0.5, 9.8);
        var verdict = score switch
        {
            >= 9.0 => "Excellent",
            >= 7.8 => "Great for gaming",
            >= 6.8 => "Good connection",
            >= 5.0 => "Decent",
            >= 4.0 => "Weak link",
            _ => "Very slow link"
        };
        var adapter = name.Length > 0 ? " " + ShortNetworkName(name) : string.Empty;
        var why = $"{kindText}{adapter}. {NetworkSentence(score, kind)}".Trim();
        return new ScoreResult(score, verdict, why);
    }

    // ------------------------------------------------------------------ helpers

    private static double CoreAdjustment(int cores)
    {
        if (cores <= 0) return 0;
        return Math.Clamp((cores - 6) * 0.08, -0.35, 0.5);
    }

    private static int UltraSeries(string upper)
    {
        // Core Ultra Series 2 uses three-digit model numbers like 285K or 258V; Series 1 uses 185H, 155H.
        var m = Regex.Match(upper, @"ULTRA\s+[579]\s*(\d{3})");
        if (!m.Success) return 100;
        var digits = m.Groups[1].Value;
        return digits[0] == '2' ? 200 : digits[0] == '1' ? 100 : 300;
    }

    private static int IntelGeneration(string upper)
    {
        var m = Regex.Match(upper, @"(?:I[3579]|CORE\s*[3579])[-\s](\d{3,5})");
        if (!m.Success) return 0;
        var digits = m.Groups[1].Value;
        if (digits.Length >= 5) return int.Parse(digits[..2], CultureInfo.InvariantCulture);
        if (digits.Length == 4) return digits[0] - '0';
        return 0;
    }

    private static string GenLabel(int generation) => generation switch
    {
        0 => "processor",
        _ => generation <= 2000 ? "1000 series" : $"{generation / 1000}000 series"
    };

    private static double NvidiaScore(string upper)
    {
        var m = Regex.Match(upper, @"\b(?:RTX|GTX)\s*(\d{4}|\d{3,4})");
        var modelText = m.Success ? m.Groups[1].Value : "0";
        if (!int.TryParse(modelText, out var model)) model = 0;
        var ti = Regex.IsMatch(upper, @"\b" + model + @"\s*TI\b") || upper.Contains($"{model} TI") || upper.Contains($"TI SUPER");
        var super = Regex.IsMatch(upper, @"\b" + model + @"\s*SUPER\b") || upper.Contains($"{model} SUPER");

        double Score(int baseModel, double plain, double tiValue = double.NaN, double superValue = double.NaN) =>
            model == baseModel ? (ti && !double.IsNaN(tiValue) ? tiValue : super && !double.IsNaN(superValue) ? superValue : plain) : double.NaN;

        var known = new (int Model, double Plain, double Ti, double Super)[]
        {
            (5090, 10.0, double.NaN, double.NaN),
            (5080, 9.4, double.NaN, double.NaN),
            (5070, 8.4, 8.9, 8.5),
            (5060, 7.2, 7.8, double.NaN),
            (4090, 9.8, double.NaN, double.NaN),
            (4080, 9.3, double.NaN, 9.1),
            (4070, 8.1, 8.6, 8.3),
            (4060, 7.0, 7.6, double.NaN),
            (3090, 8.8, 9.0, double.NaN),
            (3080, 8.3, 8.7, double.NaN),
            (3070, 7.5, 7.9, double.NaN),
            (3060, 6.1, 7.0, double.NaN),
            (3050, 5.0, double.NaN, double.NaN),
            (2080, 7.0, 7.6, 7.2),
            (2070, 6.3, double.NaN, 6.6),
            (2060, 5.8, double.NaN, 6.2),
            (1660, 5.0, 5.3, 5.1),
            (1650, 4.0, double.NaN, 4.4),
            (1630, 3.0, double.NaN, double.NaN),
            (1080, 4.8, double.NaN, double.NaN),
            (1070, 4.0, double.NaN, double.NaN),
            (1060, 3.2, double.NaN, double.NaN),
            (1050, 2.4, 2.8, double.NaN),
            (1030, 1.5, double.NaN, double.NaN),
            (980, 4.2, 4.6, double.NaN),
            (970, 3.6, double.NaN, double.NaN),
        };

        foreach (var entry in known)
        {
            var s = Score(entry.Model, entry.Plain, entry.Ti, entry.Super);
            if (!double.IsNaN(s)) return s;
        }

        if (upper.Contains("MX")) return 2.2;
        if (model >= 5000) return 8.0;
        if (model >= 4000) return 8.5;
        if (model >= 3000) return 7.2;
        if (model >= 2000) return 6.0;
        if (model >= 1000) return 4.5;
        return 3.0;
    }

    private static double AmdScore(string upper)
    {
        var m = Regex.Match(upper, @"\bRX\s*(\d{4})");
        var model = m.Success ? int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : 0;
        var xtx = upper.Contains("XTX");
        var xt = !xtx && Regex.IsMatch(upper, @"\bXT\b");
        var gre = upper.Contains("GRE");

        double Pick(double plain, double xtValue = double.NaN, double xtxValue = double.NaN, double greValue = double.NaN)
        {
            if (xtx && !double.IsNaN(xtxValue)) return xtxValue;
            if (xt && !double.IsNaN(xtValue)) return xtValue;
            if (gre && !double.IsNaN(greValue)) return greValue;
            return plain;
        }

        return model switch
        {
            9070 => Pick(8.2, 8.6, double.NaN, 8.0),
            9060 => Pick(6.4, 7.0),
            7900 => Pick(8.0, 8.8, 9.2, 8.3),
            7800 => Pick(7.3, 7.9),
            7700 => Pick(6.8, 7.4),
            7600 => Pick(6.6, double.NaN, double.NaN, 6.2),
            6950 => Pick(8.2, 8.6),
            6900 => Pick(8.0, 8.4),
            6800 => Pick(7.8, 8.2),
            6750 => Pick(7.0, 7.2),
            6700 => Pick(6.8, 7.0),
            6650 => Pick(6.2, 6.4),
            6600 => Pick(5.9, 6.3),
            6500 => Pick(4.4, 4.7),
            5700 => Pick(5.8, 6.1),
            5600 => Pick(5.1, 5.4),
            5500 => Pick(4.3, 4.7),
            580 => 3.2,
            570 => 2.9,
            480 => 2.5,
            470 => 2.2,
            >= 9000 => 7.5,
            >= 7000 => 7.2,
            >= 6000 => 6.0,
            >= 5000 => 5.0,
            _ => 4.0
        };
    }

    private static double ArcScore(string upper)
    {
        if (upper.Contains("B580")) return 6.6;
        if (upper.Contains("B570")) return 6.2;
        if (upper.Contains("A770")) return 6.0;
        if (upper.Contains("A750")) return 5.6;
        if (upper.Contains("A580")) return 5.0;
        if (upper.Contains("A380")) return 3.6;
        if (Regex.IsMatch(upper, @"\bB\d{3}\b")) return 6.0;
        if (Regex.IsMatch(upper, @"\bA\d{3}\b")) return 4.5;
        return 2.0;
    }

    private static string CpuVerdict(double score) => score switch
    {
        >= 9.0 => "Elite",
        >= 8.0 => "High-end",
        >= 7.0 => "Good, not elite",
        >= 6.0 => "Solid mid-range",
        >= 5.0 => "Average",
        >= 4.0 => "Weak by modern standards",
        _ => "Budget-tier"
    };

    private static string CpuSentence(double score) => score switch
    {
        >= 9.0 => "Top-tier for gaming and heavy work. Nothing mainstream holds it back.",
        >= 8.0 => "Fast for any current game and most heavy workloads. Only the newest flagships beat it.",
        >= 7.0 => "Fast enough for most games; newer chips are clearly faster in CPU-heavy titles.",
        >= 6.0 => "Keeps up in most games, but heavy titles and multitasking will show its age.",
        >= 5.0 => "Fine for older games and daily use. Newer AAA titles will be CPU-limited.",
        >= 4.0 => "Noticeably slow in modern games. Expect stutter in busy scenes.",
        _ => "Not a gaming CPU. Use it for light desktop work only."
    };

    private static string GpuVerdict(double score, bool integrated) => score switch
    {
        >= 9.0 => "Flagship",
        >= 8.0 => "High-end",
        >= 7.0 => integrated ? "Strong integrated" : "Strong for 1440p",
        >= 6.0 => integrated ? "Usable integrated" : "Solid for 1080p",
        >= 5.0 => "Entry-level gaming",
        >= 3.5 => "Casual and esports",
        >= 2.0 => "Display adapter",
        _ => "Not for gaming"
    };

    private static string GpuSentence(double score, bool integrated) => score switch
    {
        >= 9.0 => "Runs any current game at high settings and high frame rates.",
        >= 8.0 => "Great for 1440p and high refresh rates. 4K needs upscaling in heavy titles.",
        >= 7.0 => "Comfortable 1080p and good 1440p gaming with sensible settings.",
        >= 6.0 => "Fine for 1080p games at medium to high settings.",
        >= 5.0 => "Plays older and lighter titles well. Newer games need low settings.",
        >= 3.5 => "Good for esports, indie games and older titles. Modern AAA games will struggle.",
        >= 2.0 => "Runs the desktop and video, but not modern 3D games.",
        _ => "It cannot run 3D games. Add a dedicated graphics card."
    };

    private static string RamSentence(double totalGb) => totalGb switch
    {
        >= 64 => "You will never run out for games or creation work.",
        >= 32 => "Plenty for games, browsers and recording at the same time.",
        >= 23 => "Good headroom for modern games and multitasking.",
        >= 15 => "16 GB is the realistic minimum for modern gaming. Browsers and games together will push it.",
        >= 11 => "12 GB is tight. Close browsers before heavy games.",
        >= 8 => "8 GB is too low for modern games. Stutter and long loads are likely.",
        _ => "Windows itself will feel cramped. Add memory before anything else."
    };

    private static string StorageSentence(double score, bool hdd, double freePercent)
    {
        var text = score switch
        {
            >= 8.5 => "Fast boots and quick game loads.",
            >= 7.0 => "Good load times; a newer NVMe drive would be faster but you will not notice much in games.",
            >= 5.5 => "Fine for daily use. Large game loads and copies are slower than NVMe.",
            >= 3.5 => "Load screens and file copies drag. An SSD is the single best upgrade for this PC.",
            _ => "Windows updates and game loads take far too long. Replace it with an SSD."
        };
        if (freePercent > 0 && freePercent < 10)
            text += " The drive is almost full, which slows writes and updates.";
        else if (hdd)
            text += " A hard drive is the biggest bottleneck in this PC.";
        return text;
    }

    private static string NetworkSentence(double score, string kind)
    {
        var wifi = kind.StartsWith("Wi", StringComparison.OrdinalIgnoreCase);
        var text = score switch
        {
            >= 9.0 => "Nothing here is holding your ping back.",
            >= 7.8 => "Fast and stable for online play.",
            >= 6.8 => "Good for gaming. Latency matters more than raw speed now.",
            >= 5.0 => wifi ? "Workable Wi-Fi. Cable or a newer router will cut jitter." : "Slow link. Expect long downloads and possible lag spikes.",
            >= 4.0 => wifi ? "Weak Wi-Fi. Expect lag spikes and lower download speed." : "Old 100 Mbps link. Fine for browsing, poor for big downloads.",
            _ => "Very slow link. Games and downloads will suffer."
        };
        return text;
    }

    private static string ShortGpuName(string name)
    {
        var text = Regex.Replace(name, @"\((R|TM)\)", string.Empty, RegexOptions.IgnoreCase);
        text = Regex.Replace(text, @"\s+", " ").Trim();
        return text.Length > 46 ? text[..46] + "…" : text;
    }

    private static string ShortNetworkName(string name)
    {
        var text = Regex.Replace(name, @"\((R|TM)\)", string.Empty, RegexOptions.IgnoreCase);
        text = Regex.Replace(text, @"\s+", " ").Trim();
        return text.Length > 34 ? text[..34] + "…" : text;
    }
}
