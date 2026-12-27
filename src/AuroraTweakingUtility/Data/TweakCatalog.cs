using AuroraTweakingUtility.Models;

namespace AuroraTweakingUtility.Data;

public static class TweakCatalog
{
    public static IReadOnlyList<TweakPage> Pages { get; } = new[]
    {
        GeneralPage.Create(),
        DebloatPage.Create(),
        NetworkPage.Create(),
        AdvancedPage.Create(),
    };

    internal static TweakCard C(
        string title,
        string summary,
        string does,
        string good,
        string keep,
        int impact,
        string icon,
        bool risky = false,
        string? note = null,
        TweakPreset[]? presets = null) => new()
    {
        Title = title,
        Summary = summary,
        WhatItDoes = does,
        GoodFor = good,
        KeepOff = keep,
        Impact = impact,
        Icon = icon,
        Risk = risky ? TweakRisk.Risky : TweakRisk.Safe,
        RiskNote = note,
        Presets = presets ?? Array.Empty<TweakPreset>(),
    };

    internal static TweakPreset P(string label, string? badge = null, bool recommended = false) =>
        new() { Label = label, Badge = badge, IsRecommended = recommended };
}
