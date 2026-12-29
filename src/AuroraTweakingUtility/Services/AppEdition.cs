using System.Reflection;

namespace AuroraTweakingUtility.Services;

public enum EditionKind
{
    Basic = 0,
    Advanced = 1,
    Premium = 2,
}

/// <summary>The edition this exe was built as. Same code, only access differs.</summary>
public static class AppEdition
{
#if EDITION_BASIC
    public const EditionKind Kind = EditionKind.Basic;
#elif EDITION_ADVANCED
    public const EditionKind Kind = EditionKind.Advanced;
#else
    public const EditionKind Kind = EditionKind.Premium;
#endif

    /// <summary>The app version, read from the assembly so it always matches the build.</summary>
    public static string Version { get; } = ReadVersion();

    /// <summary>The version as shown next to the logo, for example "v1.3.0".</summary>
    public static string VersionText => "v" + Version;

    public static string Name => Kind switch
    {
        EditionKind.Basic => "Basic",
        EditionKind.Advanced => "Advanced",
        _ => "Premium",
    };

    public static string TierKey => Kind switch
    {
        EditionKind.Basic => "basic",
        EditionKind.Advanced => "advanced",
        _ => "premium",
    };

    /// <summary>Theme resource key for the tier text colour.</summary>
    public static string TierBrushKey => Kind switch
    {
        EditionKind.Basic => "TierBasicBrush",
        EditionKind.Advanced => "TierAdvancedBrush",
        _ => "TierPremiumBrush",
    };

    /// <summary>Theme resource key for the soft tier badge surface.</summary>
    public static string TierSurfaceKey => Kind switch
    {
        EditionKind.Basic => "TierBasicSurfaceBrush",
        EditionKind.Advanced => "TierAdvancedSurfaceBrush",
        _ => "TierPremiumSurfaceBrush",
    };

    /// <summary>Theme resource key for the tier badge border.</summary>
    public static string TierBorderKey => Kind switch
    {
        EditionKind.Basic => "TierBasicBorderBrush",
        EditionKind.Advanced => "TierAdvancedBorderBrush",
        _ => "TierPremiumBorderBrush",
    };

    public static bool IsBasic => Kind == EditionKind.Basic;
    public static bool IsAdvanced => Kind == EditionKind.Advanced;
    public static bool IsPremium => Kind == EditionKind.Premium;

    public static bool DebloatAllowed => !IsBasic;
    public static bool QuickSetupAllowed => !IsBasic;

    public static int TweakLimit => IsBasic ? 10 : IsAdvanced ? 50 : int.MaxValue;

    public static bool HasProgressBar => !IsPremium;

    /// <summary>Basic keeps its first 10 chosen tweaks for good, like the old Free edition.</summary>
    public static bool HasPermanentLimit => IsBasic;

    /// <summary>Rank of an edition name, used by the setup to detect an upgrade. -1 when unknown.</summary>
    public static int Rank(string? name) => name?.Trim().ToLowerInvariant() switch
    {
        "free" => 0,      // legacy name of the Basic edition
        "basic" => 0,
        "advanced" => 1,
        "premium" => 2,
        _ => -1,
    };

    private static string ReadVersion()
    {
        var version = typeof(AppEdition).Assembly.GetName().Version;
        if (version is null)
        {
            return "0.0.0";
        }

        return version.Revision > 0
            ? $"{version.Major}.{version.Minor}.{version.Build}.{version.Revision}"
            : $"{version.Major}.{version.Minor}.{version.Build}";
    }
}
