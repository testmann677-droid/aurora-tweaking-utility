using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;

namespace AuroraTweakingUtility.Models;

public enum TweakRisk
{
    Safe,
    Caution,
    Risky,
}

public sealed class TweakPreset
{
    public required string Label { get; init; }
    public string? Badge { get; init; }
    public string? Hint { get; init; }
    public bool IsRecommended { get; init; }
    public bool HasBadge => !string.IsNullOrWhiteSpace(Badge);
    public Visibility BadgeVisibility => HasBadge ? Visibility.Visible : Visibility.Collapsed;
}

public sealed class TweakCard : INotifyPropertyChanged
{
    private bool _isOn;
    private bool _isBusy;
    private bool _isSupported = true;
    private bool _isLocked;
    private int _selectedPresetIndex;
    private string _statusText = "Not applied";
    private string _boostText = string.Empty;
    private string _lockReason = "Locked";

    public required string Key { get; init; }
    public required string Id { get; init; }
    public required string Title { get; init; }
    public required string Summary { get; init; }
    public required string Details { get; init; }
    public string? RiskNote { get; init; }

    private string? _conditionNote;
    public string? ConditionNote
    {
        get => _conditionNote;
        set
        {
            if (_conditionNote == value)
            {
                return;
            }
            _conditionNote = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(MetaText));
        }
    }
    public string CategoryName { get; init; } = string.Empty;
    /// <summary>Optional heading shown above this card when its tab uses groups.</summary>
    public string Group { get; init; } = string.Empty;
    public int GroupOrder { get; init; }
    public IReadOnlyList<string> Tags { get; init; } = Array.Empty<string>();
    /// <summary>Estimated gains used by the boost filter in every edition.</summary>
    public int FpsGain { get; init; }
    public int LatencyGainMs { get; init; }
    public int PingGainMs { get; init; }
    /// <summary>Privacy score used by the best privacy sort: 3 high, 2 good, 1 some, 0 none.</summary>
    public int PrivacyScore { get; init; }
    /// <summary>Overall performance score used by the best performance sort.</summary>
    public int PerformanceScore => FpsGain * 10 + LatencyGainMs * 3 + PingGainMs * 2 + Impact * 2;
    public int Impact { get; init; } = 2;
    public TweakRisk Risk { get; init; } = TweakRisk.Safe;
    public string Icon { get; init; } = "perf";
    public bool RequiresReboot { get; init; }
    public IReadOnlyList<TweakPreset> Presets { get; init; } = Array.Empty<TweakPreset>();

    public bool IsPowerPlanGroup => Key.Equals("power.aurora-powerplan", StringComparison.OrdinalIgnoreCase);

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
            OnPropertyChanged(nameof(ApplyLabel));
            OnPropertyChanged(nameof(StateLabel));
        }
    }

    public bool IsBusy
    {
        get => _isBusy;
        set
        {
            if (_isBusy == value)
            {
                return;
            }
            _isBusy = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(StateLabel));
        }
    }

    public bool IsSupported
    {
        get => _isSupported;
        set
        {
            if (_isSupported == value)
            {
                return;
            }
            _isSupported = value;
            OnPropertyChanged();
        }
    }

    public string StatusText
    {
        get => _statusText;
        set
        {
            if (_statusText == value)
            {
                return;
            }
            _statusText = value;
            OnPropertyChanged();
        }
    }

    public int SelectedPresetIndex
    {
        get => _selectedPresetIndex;
        set
        {
            if (_selectedPresetIndex == value)
            {
                return;
            }
            _selectedPresetIndex = value;
            OnPropertyChanged();
        }
    }

    public bool IsLocked
    {
        get => _isLocked;
        set
        {
            if (_isLocked == value)
            {
                return;
            }
            _isLocked = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(LockBadgeVisibility));
        }
    }

    public string LockReason
    {
        get => _lockReason;
        set
        {
            if (_lockReason == value)
            {
                return;
            }
            _lockReason = value;
            OnPropertyChanged();
        }
    }

    public Visibility LockBadgeVisibility => IsLocked ? Visibility.Visible : Visibility.Collapsed;

    public string BoostText
    {
        get => _boostText;
        set
        {
            if (_boostText == value)
            {
                return;
            }
            _boostText = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(BoostVisibility));
        }
    }

    public Visibility BoostVisibility => string.IsNullOrEmpty(BoostText) ? Visibility.Collapsed : Visibility.Visible;

    public Geometry IconGeometry => IconLibrary.Get(Icon);

    public bool IsRisky => Risk == TweakRisk.Risky;
    public bool IsCaution => Risk == TweakRisk.Caution;
    public bool HasRisk => Risk != TweakRisk.Safe;
    public Visibility RiskLabelVisibility => HasRisk ? Visibility.Visible : Visibility.Collapsed;
    public string RiskLabel => IsRisky ? "RISKY" : IsCaution ? "CAUTION" : string.Empty;

    public string ImpactLabel => Impact switch
    {
        3 => "High impact",
        2 => "Moderate impact",
        _ => "Light impact",
    };

    public string ImpactTip => Impact switch
    {
        3 => "High impact: a clear gain in frame times or responsiveness.",
        2 => "Moderate impact: a useful gain in speed or responsiveness.",
        _ => "Light impact: a small gain, or a privacy or cleanup tweak.",
    };

    public string RiskTip => !HasRisk
        ? "Safe to apply. Undo it any time from the same switch."
        : $"What it breaks: {RiskNote ?? "This changes Windows behavior. You can undo it from the same switch."}";

    public string RiskWarningTitle => IsRisky ? "This tweak can break things" : "This tweak changes Windows behavior";

    public string MetaText
    {
        get
        {
            var parts = new List<string> { ImpactLabel, CategoryName };
            if (RequiresReboot)
            {
                parts.Add("Restart needed");
            }
            if (!IsSupported && !string.IsNullOrWhiteSpace(ConditionNote))
            {
                parts.Add("Not for this PC");
            }
            return string.Join(" · ", parts.Where(p => !string.IsNullOrWhiteSpace(p)));
        }
    }

    public string StateLabel => IsBusy ? "Working…" : IsOn ? "On" : "Off";
    public string ApplyLabel => IsPowerPlanGroup ? (IsOn ? "Switch plan" : "Apply plan") : IsOn ? "Revert" : "Apply";

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed record TweakTab(string Name, IReadOnlyList<TweakCard> Cards);

public sealed record TweakPage(string Key, string Title, string Subtitle, IReadOnlyList<TweakTab> Tabs);
