using AuroraTweakingUtility.Models;

namespace AuroraTweakingUtility.Data;

internal static class GeneralPage
{
    public static TweakPage Create() => new(
        "general",
        "General",
        "Everyday tweaks for a faster, quieter Windows.",
        new[]
        {
            new TweakTab("Core", GeneralCoreTweaks.CreateCore()),
            new TweakTab("Privacy", GeneralCoreTweaks.CreatePrivacy()),
            new TweakTab("QOL", GeneralExtraTweaks.CreateQualityOfLife()),
            new TweakTab("Apps", GeneralExtraTweaks.CreateApps()),
            new TweakTab("Power plan", GeneralExtraTweaks.CreatePowerPlan()),
        });
}
