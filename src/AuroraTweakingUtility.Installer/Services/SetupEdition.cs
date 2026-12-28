namespace AuroraTweakingUtility.Installer.Services;

/// <summary>The edition this setup installs. Same code base, only access differs.</summary>
public static class SetupEdition
{
#if EDITION_FREE
    public const string NameCurrent = "Free";
#elif EDITION_BASIC
    public const string NameCurrent = "Basic";
#else
    public const string NameCurrent = "Premium";
#endif

    public static int RankCurrent => RankOf(NameCurrent);

    public static int RankOf(string? name) => name?.Trim().ToLowerInvariant() switch
    {
        "free" => 0,
        "basic" => 1,
        "premium" => 2,
        _ => -1,
    };
}
