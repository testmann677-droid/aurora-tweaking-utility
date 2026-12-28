using System.Windows;
using System.Windows.Media;

namespace AuroraTweakingUtility.Models;

public static class IconLibrary
{
    private static readonly Dictionary<string, Geometry> Geometries = new(StringComparer.OrdinalIgnoreCase)
    {
        ["perf"] = Parse("IconZap"),
        ["zap"] = Parse("IconZap"),
        ["privacy"] = Parse("IconShield"),
        ["shield"] = Parse("IconShield"),
        ["qol"] = Parse("IconClock"),
        ["clock"] = Parse("IconClock"),
        ["apps"] = Parse("IconWindow"),
        ["window"] = Parse("IconWindow"),
        ["power"] = Parse("IconPower"),
        ["debloat"] = Parse("IconTrash"),
        ["trash"] = Parse("IconTrash"),
        ["network"] = Parse("IconGlobe"),
        ["globe"] = Parse("IconGlobe"),
        ["system"] = Parse("IconCpu"),
        ["cpu"] = Parse("IconCpu"),
        ["gpu"] = Parse("IconGpu"),
        ["ram"] = Parse("IconMemory"),
        ["memory"] = Parse("IconMemory"),
        ["disk"] = Parse("IconDisk"),
        ["spark"] = Parse("IconSpark"),
        ["refresh"] = Parse("IconRefresh"),
        ["search"] = Parse("IconSearch"),
        ["trash"] = Parse("IconTrash"),
        ["services"] = Parse("IconSliders"),
        ["sliders"] = Parse("IconSliders"),
        ["gaming"] = Parse("IconZap"),
        ["folder"] = Parse("IconFolder"),
        ["backup"] = Parse("IconBackup"),
        ["info"] = Parse("IconInfo"),
    };

    private static Geometry Parse(string resourceKey)
    {
        var geometry = (Geometry)Application.Current.FindResource(resourceKey);
        if (geometry.CanFreeze)
        {
            geometry.Freeze();
        }
        return geometry;
    }

    public static Geometry Get(string key) => Geometries.TryGetValue(key, out var geometry) ? geometry : Geometries["perf"];
}
