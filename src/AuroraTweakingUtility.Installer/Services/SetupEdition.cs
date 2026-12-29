namespace AuroraTweakingUtility.Installer.Services;

/// <summary>The edition this setup installs. Same code base, only access differs.</summary>
public static class SetupEdition
{
#if EDITION_BASIC
    public const string NameCurrent = "Basic";
    public const int RankCurrent = 0;
#elif EDITION_ADVANCED
    public const string NameCurrent = "Advanced";
    public const int RankCurrent = 1;
#else
    public const string NameCurrent = "Premium";
    public const int RankCurrent = 2;
#endif

    /// <summary>
    /// Rank of an installed edition.txt value, used to detect an upgrade.
    /// "basic" and "advanced" both rank 1 because an old Basic install is the same level
    /// as the new Advanced edition; "free" is the legacy name of the new Basic edition.
    /// </summary>
    public static int RankOf(string? name) => name?.Trim().ToLowerInvariant() switch
    {
        "free" => 0,
        "basic" => 0,
        "advanced" => 1,
        "premium" => 2,
        _ => -1,
    };
}
