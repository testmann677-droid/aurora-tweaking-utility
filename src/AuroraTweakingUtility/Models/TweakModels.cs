using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;

namespace AuroraTweakingUtility.Models;

public enum TweakRisk
{
    Safe,
    Risky,
}

public sealed class TweakPreset
{
    public required string Label { get; init; }
    public string? Badge { get; init; }
    public bool IsRecommended { get; init; }
    public bool HasBadge => !string.IsNullOrWhiteSpace(Badge);
    public Visibility BadgeVisibility => HasBadge ? Visibility.Visible : Visibility.Collapsed;
}

public sealed class TweakCard : INotifyPropertyChanged
{
    private bool _isOn;

    public required string Title { get; init; }
    public required string Summary { get; init; }
    public required string WhatItDoes { get; init; }
    public required string GoodFor { get; init; }
    public required string KeepOff { get; init; }
    public int Impact { get; init; } = 2;
    public TweakRisk Risk { get; init; } = TweakRisk.Safe;
    public string? RiskNote { get; init; }
    public string Icon { get; init; } = "perf";
    public IReadOnlyList<TweakPreset> Presets { get; init; } = Array.Empty<TweakPreset>();

    public bool IsOn
    {
        get => _isOn;
        set
        {
            if (_isOn == value)
            {
                return;
            }
            _isOn = value;
            OnPropertyChanged();
        }
    }

    public Geometry IconGeometry => IconLibrary.Get(Icon);
    public bool IsRisky => Risk == TweakRisk.Risky;

    public string ImpactLabel => Impact switch
    {
        3 => "High impact",
        2 => "Moderate impact",
        _ => "Light impact",
    };

    public string ImpactTip => Impact switch
    {
        3 => "High impact: a clear gain in frame times or responsiveness, with little background cost.",
        2 => "Moderate impact: a useful gain in speed or responsiveness.",
        _ => "Light impact: a small, safe gain with no noticeable trade-off.",
    };

    public string RiskTip => IsRisky
        ? RiskNote ?? "This tweak changes Windows behavior. Read the details before you apply it."
        : "Safe to apply. Every change can be undone from the same switch.";

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed record TweakTab(string Name, IReadOnlyList<TweakCard> Cards);

public sealed record TweakPage(string Key, string Title, string Subtitle, IReadOnlyList<TweakTab> Tabs);
