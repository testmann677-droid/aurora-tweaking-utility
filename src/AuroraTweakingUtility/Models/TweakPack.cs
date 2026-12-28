using System.Windows.Media;

namespace AuroraTweakingUtility.Models;

/// <summary>One folder of tweaks inside a creator pack on the Advanced page.</summary>
public sealed record TweakPack(string Name, string Description, string Icon, IReadOnlyList<TweakCard> Cards)
{
    public int Count => Cards.Count;
    public string CountText => Count == 1 ? "1 tweak" : $"{Count} tweaks";
    public Geometry IconGeometry => IconLibrary.Get(Icon);
}
