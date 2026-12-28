namespace AuroraTweakingUtility.Services;

public enum EditionKind
{
    Free = 0,
    Basic = 1,
    Premium = 2,
}

/// <summary>The edition this exe was built as. Same code, only access differs.</summary>
public static class AppEdition
{
#if EDITION_FREE
    public const EditionKind Kind = EditionKind.Free;
#elif EDITION_BASIC
    public const EditionKind Kind = EditionKind.Basic;
#else
    public const EditionKind Kind = EditionKind.Premium;
#endif

    public static string Name => Kind.ToString();

    public static bool IsFree => Kind == EditionKind.Free;
    public static bool IsBasic => Kind == EditionKind.Basic;
    public static bool IsPremium => Kind == EditionKind.Premium;

    public static bool DebloatAllowed => !IsFree;
    public static bool QuickSetupAllowed => !IsFree;

    public static int TweakLimit => IsFree ? 10 : IsBasic ? 50 : int.MaxValue;

    public static bool HasProgressBar => !IsPremium;

    /// <summary>Rank of an edition name, used by the setup to detect an upgrade. -1 when unknown.</summary>
    public static int Rank(string? name) => name?.Trim().ToLowerInvariant() switch
    {
        "free" => 0,
        "basic" => 1,
        "premium" => 2,
        _ => -1,
    };
}
