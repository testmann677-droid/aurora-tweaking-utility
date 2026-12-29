using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using AuroraTweaks.Core.Insights;
using AuroraTweakingUtility.Data;
using AuroraTweakingUtility.Models;
using AuroraTweakingUtility.Services;

namespace AuroraTweakingUtility.Views;

/// <summary>
/// Quick Setup: detects the real hardware, scores each part honestly, and applies
/// Safe / Moderate / Maximum bundles. Applied tweaks stay listed with switches.
/// </summary>
public partial class QuickSetupView : UserControl
{
    private readonly TweakService _tweaks;
    private readonly HardwareProbe _probe = new();
    private readonly Dictionary<string, OptimizeTier> _tiers = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, List<string>> _selection = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _expanded = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, LiveBundle> _live = new(StringComparer.OrdinalIgnoreCase);

    private HardwareReport? _report;
    private bool _scanning;

    public event Action<TweakCard>? ToggleRequested;
    public event Action<TweakCard>? CardActivated;
    public event Action<OptimizationPlan, DetectedComponent?>? OptimizeRequested;
    public event Action<OptimizationPlan, DetectedComponent?, OptimizeTier, IReadOnlyList<string>>? EditRequested;
    public event Action? RescanRequested;

    public static readonly OptimizationPlan MiscPlan = BuildMiscPlan();
    public static readonly OptimizationPlan QolPlan = BuildQolPlan();

    public QuickSetupView(TweakService tweaks)
    {
        _tweaks = tweaks;
        InitializeComponent();
        _report = HardwareProbe.Cached;
        TitleText.Text = AuroraShared.Loc.T("nav.quick", "Quick Setup");
        RescanLabel.Text = AuroraShared.Loc.T("common.rescan", "Rescan");

        if (!AppEdition.QuickSetupAllowed)
        {
            ContentRoot.Effect = new System.Windows.Media.Effects.BlurEffect { Radius = 10, KernelType = System.Windows.Media.Effects.KernelType.Gaussian };
            ContentRoot.Opacity = 0.65;
            ContentRoot.IsHitTestVisible = false;
            LockOverlay.Visibility = Visibility.Visible;
            LockTitle.Text = AuroraShared.Loc.T("lock.quick", "Quick Setup is locked");
            LockBody.Text = AuroraShared.Loc.T("lock.quickBody", "Quick Setup comes with Advanced and Premium.");
            ScanText.Text = string.Empty;
            return;
        }

        Render();
    }

    public async Task RescanAsync()
    {
        if (_scanning || !AppEdition.QuickSetupAllowed)
        {
            return;
        }

        _scanning = true;
        RescanButton.IsEnabled = false;
        ScanText.Text = AuroraShared.Loc.T("quick.scanning", "Scanning your PC…");
        if (_report is null)
        {
            Render();
        }

        try
        {
            var report = await _probe.ProbeAsync();
            _report = report;
            HardwareProbe.SaveCache(report);
        }
        catch
        {
            // Keep the cached report if there is one.
        }
        finally
        {
            _scanning = false;
            RescanButton.IsEnabled = true;
        }

        Render();
    }

    public void SetAppliedTier(string planId, OptimizeTier tier)
    {
        _tiers[planId] = tier;
        _selection.Remove(planId);
        _expanded.Add(planId);
        Render();
    }

    public void SetAppliedSelection(string planId, OptimizeTier tier, IReadOnlyList<string> keys)
    {
        _tiers[planId] = tier;
        _selection[planId] = keys.ToList();
        _expanded.Add(planId);
        Render();
    }

    public void RefreshFromCards() => Render();

    /// <summary>
    /// Updates the header score, set counts and bundle scores in place after a tweak changes.
    /// It does not tear down the cards or move the scroll position.
    /// </summary>
    public void RefreshLive()
    {
        if (!AppEdition.QuickSetupAllowed || ComponentsPanel is null || _live.Count == 0)
        {
            return;
        }

        foreach (var live in _live.Values)
        {
            var tier = _tiers.TryGetValue(live.Bundle.Id, out var currentTier) ? currentTier : (OptimizeTier?)null;
            if (tier != live.Tier)
            {
                // The applied tier changed through another path. Do one full refresh to stay correct.
                RefreshFromCards();
                return;
            }

            var onCount = 0;
            for (var i = 0; i < live.Cards.Count; i++)
            {
                if (live.Cards[i].IsOn)
                {
                    onCount++;
                }
            }

            if (live.SetLine is not null && tier is { } tierValue)
            {
                live.SetLine.Text = AuroraShared.Loc.F(
                    "quick.set",
                    "{0} set · {1} of {2} tweaks on",
                    TierName(live.Bundle.Plan, tierValue),
                    onCount,
                    live.Cards.Count);
            }

            PopulateScore(live.ScoreHost, live.Bundle, tier, live.Cards);
        }

        UpdateHeaderScore();
    }

    public void ResetScroll() => Scroller.ScrollToTop();

    // ------------------------------------------------------------------ rendering

    private sealed class Bundle
    {
        public required string Id { get; init; }
        public required string Title { get; init; }
        public required string Icon { get; init; }
        public required string Model { get; init; }
        public required string Detail { get; init; }
        public required string Why { get; init; }
        public required OptimizationPlan Plan { get; init; }
        public DetectedComponent? Component { get; init; }
    }

    private sealed class LiveBundle
    {
        public required Bundle Bundle { get; init; }
        public required StackPanel ScoreHost { get; init; }
        public required IReadOnlyList<TweakCard> Cards { get; init; }
        public OptimizeTier? Tier { get; init; }
        public TextBlock? SetLine { get; init; }
    }

    private void Render()
    {
        if (ComponentsPanel is null || ExtrasPanel is null)
        {
            return;
        }

        var restoreOffset = Scroller?.VerticalOffset ?? 0;
        _live.Clear();
        ComponentsPanel.Children.Clear();
        ExtrasPanel.Children.Clear();

        if (_report is null)
        {
            ComponentsPanel.Children.Add(BuildMessageCard(
                _scanning ? "Reading your parts…" : "Could not read your hardware",
                _scanning
                    ? "This takes a few seconds. CPU, graphics card, memory, system drive and network are being checked."
                    : "Windows did not answer the hardware query. Choose Rescan to try again."));
        }
        else
        {
            foreach (var component in _report.Components)
            {
                var plan = OptimizationBundles.Find(component.Id);
                if (plan is null)
                {
                    continue;
                }

                ComponentsPanel.Children.Add(BuildCard(new Bundle
                {
                    Id = plan.Id,
                    Title = component.Title,
                    Icon = component.Icon,
                    Model = component.Model,
                    Detail = component.Detail,
                    Why = component.Why,
                    Plan = plan,
                    Component = component,
                }));
            }
        }

        ExtrasPanel.Children.Add(BuildCard(new Bundle
        {
            Id = MiscPlan.Id,
            Title = "Misc",
            Icon = "spark",
            Model = "Cortana, background apps, telemetry and privacy",
            Detail = $"{TweakCatalog.QuickMisc.Count} tweaks in 3 tiers",
            Why = "Quieter and more private: no Copilot or Cortana pop-ups, fewer apps waking up, less telemetry, no ad tracking and fewer maintenance tasks running behind your back.",
            Plan = MiscPlan,
        }));

        ExtrasPanel.Children.Add(BuildCard(new Bundle
        {
            Id = QolPlan.Id,
            Title = "Quality of life",
            Icon = "qol",
            Model = "Explorer, taskbar and desktop conveniences",
            Detail = $"{TweakCatalog.QuickQol.Count} tweaks in 3 tiers",
            Why = "The small Windows things: tips, suggestions, search highlights, lock screen extras and taskbar clutter. Pick only what you want back.",
            Plan = QolPlan,
        }));

        UpdateHeaderScore();

        // Keep the reader's place when a card expands or a refresh lands while they are
        // looking further down the page (for example at Misc and Quality of life).
        if (restoreOffset > 0.5 && Scroller is not null)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
            {
                if (Scroller is not null)
                {
                    Scroller.ScrollToVerticalOffset(restoreOffset);
                }
            }));
        }
    }

    private Border BuildMessageCard(string title, string body)
    {
        var stack = new StackPanel();
        stack.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 15,
            FontWeight = FontWeights.SemiBold,
            Foreground = (Brush)FindResource("TextBrush"),
        });
        stack.Children.Add(new TextBlock
        {
            Text = body,
            FontSize = 12.5,
            Foreground = (Brush)FindResource("TextSecondaryBrush"),
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 18,
            Margin = new Thickness(0, 5, 0, 0),
        });

        return new Border
        {
            Style = (Style)FindResource("CardSurfaceStyle"),
            Padding = new Thickness(18, 16, 18, 16),
            Margin = new Thickness(0, 0, 0, 10),
            Child = stack,
        };
    }

    private Border BuildCard(Bundle bundle)
    {
        var tier = _tiers.TryGetValue(bundle.Id, out var applied) ? applied : (OptimizeTier?)null;
        var vendor = bundle.Component?.Vendor;
        IReadOnlyList<string> keys = tier is { } t
            ? (_selection.TryGetValue(bundle.Id, out var picked) ? picked : OptimizationBundles.KeysFor(bundle.Plan, t, vendor))
            : Array.Empty<string>();
        IReadOnlyList<TweakCard> cards = keys.Count > 0 ? _tweaks.CardsForKeys(keys).Where(c => c.IsSupported).ToList() : [];
        var onCount = cards.Count(c => c.IsOn);
        var expanded = _expanded.Contains(bundle.Id);

        var root = new Border
        {
            Style = (Style)FindResource("CardSurfaceStyle"),
            Padding = new Thickness(16, 14, 16, 14),
            Margin = new Thickness(0, 0, 0, 10),
        };

        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var header = new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var chip = new Border
        {
            Width = 36,
            Height = 36,
            CornerRadius = new CornerRadius(9),
            Background = (Brush)FindResource("ChipBrush"),
            BorderBrush = (Brush)FindResource("CardBorderBrush"),
            BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Top,
            Child = new Path
            {
                Data = IconLibrary.Get(bundle.Icon),
                Width = 17,
                Height = 17,
                Stretch = Stretch.Uniform,
                Stroke = (Brush)FindResource("TextBrush"),
                StrokeThickness = 1.7,
                StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
        header.Children.Add(chip);

        var texts = new StackPanel { Margin = new Thickness(12, 0, 12, 0) };
        texts.Children.Add(new TextBlock
        {
            Text = bundle.Title,
            FontSize = 12,
            Foreground = (Brush)FindResource("TextSecondaryBrush"),
        });
        texts.Children.Add(new TextBlock
        {
            Text = bundle.Model,
            FontSize = 16,
            FontWeight = FontWeights.SemiBold,
            Foreground = (Brush)FindResource("TextBrush"),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 1, 0, 0),
        });
        texts.Children.Add(new TextBlock
        {
            Text = bundle.Detail,
            FontSize = 12,
            Foreground = (Brush)FindResource("TextSecondaryBrush"),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 3, 0, 0),
        });
        texts.Children.Add(new TextBlock
        {
            Text = bundle.Why,
            FontSize = 12.5,
            Foreground = (Brush)FindResource("TextSecondaryBrush"),
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 18,
            Margin = new Thickness(0, 7, 0, 0),
        });
        TextBlock? setLine = null;
        if (tier is { } tierValue)
        {
            setLine = new TextBlock
            {
                Text = AuroraShared.Loc.F("quick.set", "{0} set · {1} of {2} tweaks on", TierName(bundle.Plan, tierValue), onCount, cards.Count),
                FontSize = 12,
                Foreground = (Brush)FindResource("TextBrush"),
                Margin = new Thickness(0, 7, 0, 0),
            };
            texts.Children.Add(setLine);
        }
        Grid.SetColumn(texts, 1);
        header.Children.Add(texts);

        var scoreHost = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
            MinWidth = 164,
        };
        PopulateScore(scoreHost, bundle, tier, cards);
        Grid.SetColumn(scoreHost, 2);
        header.Children.Add(scoreHost);

        _live[bundle.Id] = new LiveBundle
        {
            Bundle = bundle,
            ScoreHost = scoreHost,
            Cards = cards,
            Tier = tier,
            SetLine = setLine,
        };

        var buttons = new StackPanel
        {
            Margin = new Thickness(16, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            MinWidth = 122,
        };
        var optimize = new Button
        {
            Style = (Style)FindResource("SubtleButton"),
            Height = 34,
            Padding = new Thickness(12, 0, 12, 0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Content = MakeButtonContent("spark", AuroraShared.Loc.T("common.optimize", "Optimize")),
        };
        AutomationProperties.SetName(optimize, $"Optimize {bundle.Title}");
        optimize.Click += (_, _) => OptimizeRequested?.Invoke(bundle.Plan, bundle.Component);
        buttons.Children.Add(optimize);

        var showLabel = expanded
            ? AuroraShared.Loc.T("common.hideTweaks", "Hide tweaks")
            : tier is null
                ? AuroraShared.Loc.T("common.showTweaks", "Show tweaks")
                : $"{AuroraShared.Loc.T("common.showTweaks", "Show tweaks")} ({cards.Count})";
        var toggle = new Button
        {
            Style = (Style)FindResource("LinkButton"),
            Height = 30,
            Margin = new Thickness(0, 4, 0, 0),
            Content = showLabel,
        };
        AutomationProperties.SetName(toggle, $"Show {bundle.Title} tweaks");
        toggle.Click += (_, _) =>
        {
            if (!_expanded.Remove(bundle.Id))
            {
                _expanded.Add(bundle.Id);
            }
            Render();
        };
        buttons.Children.Add(toggle);
        Grid.SetColumn(buttons, 3);
        header.Children.Add(buttons);
        grid.Children.Add(header);

        if (expanded)
        {
            var panel = new Border
            {
                BorderBrush = (Brush)FindResource("HairlineBrush"),
                BorderThickness = new Thickness(0, 1, 0, 0),
                Margin = new Thickness(0, 14, 0, 0),
                Padding = new Thickness(0, 12, 0, 0),
            };
            var stack = new StackPanel();
            if (tier is null)
            {
                var safeCount = _tweaks.CardsForKeys(OptimizationBundles.KeysFor(bundle.Plan, OptimizeTier.Safe, vendor)).Count(c => c.IsSupported);
                var moderateCount = _tweaks.CardsForKeys(OptimizationBundles.KeysFor(bundle.Plan, OptimizeTier.Moderate, vendor)).Count(c => c.IsSupported);
                var maximumCount = _tweaks.CardsForKeys(OptimizationBundles.KeysFor(bundle.Plan, OptimizeTier.Maximum, vendor)).Count(c => c.IsSupported);
                stack.Children.Add(new TextBlock
                {
                    Text = $"Pick Optimize to choose a tier. The tweaks it applies appear here with switches, so you can turn any one off. " +
                           $"{bundle.Plan.SafeName} adds {safeCount} tweaks, {bundle.Plan.ModerateName} {moderateCount}, {bundle.Plan.MaximumName} {maximumCount}.",
                    FontSize = 12.5,
                    Foreground = (Brush)FindResource("TextSecondaryBrush"),
                    TextWrapping = TextWrapping.Wrap,
                    LineHeight = 18,
                });
            }
            else if (cards.Count == 0)
            {
                stack.Children.Add(new TextBlock
                {
                    Text = "No tweaks in this tier apply to this PC.",
                    FontSize = 12.5,
                    Foreground = (Brush)FindResource("TextSecondaryBrush"),
                    TextWrapping = TextWrapping.Wrap,
                });
            }
            else if (tier is { } chosenTier)
            {
                var edit = new Button
                {
                    Style = (Style)FindResource("SubtleButton"),
                    Height = 30,
                    Padding = new Thickness(12, 0, 12, 0),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(0, 0, 0, 9),
                    Content = MakeButtonContent("spark", AuroraShared.Loc.T("quick.editSet", "Add or remove tweaks")),
                };
                AutomationProperties.SetName(edit, $"Edit {bundle.Title} tweaks");
                var currentKeys = cards.Select(c => c.Key).ToList();
                edit.Click += (_, _) => EditRequested?.Invoke(bundle.Plan, bundle.Component, chosenTier, currentKeys);
                stack.Children.Add(edit);
                stack.Children.Add(MakeCardsControl(cards));
            }

            panel.Child = stack;
            Grid.SetRow(panel, 1);
            grid.Children.Add(panel);
        }

        root.Child = grid;
        return root;
    }

    private void PopulateScore(StackPanel panel, Bundle bundle, OptimizeTier? tier, IReadOnlyList<TweakCard> cards)
    {
        panel.Children.Clear();
        var onCount = 0;
        for (var i = 0; i < cards.Count; i++)
        {
            if (cards[i].IsOn)
            {
                onCount++;
            }
        }
        var totalCount = cards.Count;

        if (bundle.Component is { } component)
        {
            var after = ComputeAfterScore(component, bundle.Plan);
            var improved = after > component.Score + 0.049;
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };

            if (improved)
            {
                row.Children.Add(new TextBlock
                {
                    Text = $"{component.Score:0.0}",
                    FontSize = 18,
                    Foreground = (Brush)FindResource("TextMutedBrush"),
                    TextDecorations = TextDecorations.Strikethrough,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 12, 0, 0),
                });
                row.Children.Add(new TextBlock
                {
                    Text = "→",
                    FontSize = 17,
                    Foreground = (Brush)FindResource("TextMutedBrush"),
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(7, 12, 7, 0),
                });
                row.Children.Add(new TextBlock
                {
                    Text = $"{after:0.0}",
                    FontSize = 42,
                    FontWeight = FontWeights.SemiBold,
                    FontFamily = (FontFamily)FindResource("DisplayFont"),
                    Foreground = (Brush)FindResource("TextBrush"),
                    VerticalAlignment = VerticalAlignment.Center,
                });
                row.Children.Add(new TextBlock
                {
                    Text = "/10",
                    FontSize = 13,
                    Foreground = (Brush)FindResource("TextMutedBrush"),
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(3, 0, 0, 8),
                });
                panel.Children.Add(row);
                panel.Children.Add(new TextBlock
                {
                    Text = AuroraShared.Loc.F("quick.fromTweaks", "+{0} from tweaks", $"{after - component.Score:0.0}"),
                    FontSize = 12,
                    Foreground = (Brush)FindResource("TextSecondaryBrush"),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Margin = new Thickness(0, 0, 0, 0),
                });
            }
            else
            {
                row.Children.Add(new TextBlock
                {
                    Text = $"{component.Score:0.0}",
                    FontSize = 42,
                    FontWeight = FontWeights.SemiBold,
                    FontFamily = (FontFamily)FindResource("DisplayFont"),
                    Foreground = (Brush)FindResource("TextBrush"),
                    VerticalAlignment = VerticalAlignment.Center,
                });
                row.Children.Add(new TextBlock
                {
                    Text = "/10",
                    FontSize = 13,
                    Foreground = (Brush)FindResource("TextMutedBrush"),
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(3, 0, 0, 8),
                });
                panel.Children.Add(row);
                panel.Children.Add(new TextBlock
                {
                    Text = component.Verdict,
                    FontSize = 12,
                    Foreground = (Brush)FindResource("TextSecondaryBrush"),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    TextAlignment = TextAlignment.Right,
                    TextWrapping = TextWrapping.Wrap,
                    MaxWidth = 156,
                    Margin = new Thickness(0, 2, 0, 0),
                });
            }
        }
        else
        {
            panel.Children.Add(new TextBlock
            {
                Text = $"{onCount}",
                FontSize = 24,
                FontWeight = FontWeights.SemiBold,
                FontFamily = (FontFamily)FindResource("DisplayFont"),
                Foreground = (Brush)FindResource("TextBrush"),
                HorizontalAlignment = HorizontalAlignment.Right,
            });
            panel.Children.Add(new TextBlock
            {
                Text = tier is null
                    ? AuroraShared.Loc.T("quick.tweaksOn", "{0} tweaks on").Replace("{0}", onCount.ToString())
                    : AuroraShared.Loc.F("quick.ofOn", "of {0} on", totalCount),
                FontSize = 12,
                Foreground = (Brush)FindResource("TextSecondaryBrush"),
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 1, 0, 0),
            });
        }
    }

    private ItemsControl MakeCardsControl(IReadOnlyList<TweakCard> cards) => new()
    {
        ItemsSource = cards,
        Focusable = false,
        ItemsPanel = (ItemsPanelTemplate)FindResource("QuickCardsPanel"),
        ItemTemplate = (DataTemplate)FindResource("QuickCardTemplate"),
        Margin = new Thickness(0, 8, 0, 0),
    };

    private StackPanel MakeButtonContent(string iconKey, string label)
    {
        var stack = new StackPanel { Orientation = Orientation.Horizontal };
        stack.Children.Add(new Path
        {
            Data = IconLibrary.Get(iconKey),
            Width = 13,
            Height = 13,
            Stretch = Stretch.Uniform,
            Stroke = (Brush)FindResource("TextBrush"),
            StrokeThickness = 1.7,
            StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            VerticalAlignment = VerticalAlignment.Center,
        });
        stack.Children.Add(new TextBlock
        {
            Text = label,
            FontSize = 12.5,
            FontWeight = FontWeights.Medium,
            Margin = new Thickness(7, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
        });
        return stack;
    }

    private void UpdateHeaderScore()
    {
        if (ScanText is null)
        {
            return;
        }

        if (_scanning)
        {
            ScanText.Text = AuroraShared.Loc.T("quick.scanning", "Scanning your PC…");
            return;
        }

        if (_report is null)
        {
            ScanText.Text = AuroraShared.Loc.T("quick.scanFailed", "Scan failed. Try Rescan.");
            return;
        }

        double before = 0, after = 0;
        var count = 0;
        foreach (var component in _report.Components)
        {
            var plan = OptimizationBundles.Find(component.Id);
            if (plan is null)
            {
                continue;
            }
            var afterScore = ComputeAfterScore(component, plan);
            before += component.Score;
            after += afterScore;
            count++;
        }

        if (count == 0)
        {
            ScanText.Text = string.Empty;
            return;
        }

        before /= count;
        after /= count;
        var beforeRounded = Math.Round(before, 1);
        var afterRounded = Math.Round(after, 1);
        ScanText.Text = afterRounded > beforeRounded + 0.049
            ? AuroraShared.Loc.F("quick.score", "PC score {0} → {1} / 10", $"{beforeRounded:0.0}", $"{afterRounded:0.0}")
            : AuroraShared.Loc.F("quick.scoreOnly", "PC score {0} / 10", $"{beforeRounded:0.0}");
    }

    // ------------------------------------------------------------------ scoring

    /// <summary>
    /// Real measured score plus the tested gain of the applied tier: Safe 5%, Moderate 10%, Maximum 16%, capped at 10.
    /// No tier applied means no gain, so the score stays tied to the real measurement.
    /// </summary>
    private double ComputeAfterScore(DetectedComponent component, OptimizationPlan plan)
    {
        if (!_tiers.TryGetValue(plan.Id, out var tier))
        {
            return component.Score;
        }

        var percent = tier switch
        {
            OptimizeTier.Safe => 0.05,
            OptimizeTier.Moderate => 0.10,
            _ => 0.16,
        };

        var keys = OptimizationBundles.KeysFor(plan, tier, component.Vendor);
        var anyOn = keys.Any(key => _tweaks.FindCard(key)?.IsOn == true);
        if (!anyOn)
        {
            return component.Score;
        }

        return Math.Min(10.0, Math.Round(component.Score * (1 + percent), 1));
    }

    private static string TierName(OptimizationPlan plan, OptimizeTier tier) => tier switch
    {
        OptimizeTier.Safe => AuroraShared.Loc.T("quick.safe", plan.SafeName),
        OptimizeTier.Moderate => AuroraShared.Loc.T("quick.moderate", plan.ModerateName),
        _ => AuroraShared.Loc.T("quick.maximum", plan.MaximumName),
    };

    // ------------------------------------------------------------------ plans for Misc and QoL

    private static OptimizationPlan BuildMiscPlan()
    {
        var quick = CatalogLayout.QuickMisc;
        var safe = new List<string>
        {
            "perf.disable-background-apps",
            "perf.disable-store-auto-updates",
            "perf.disable-edge-background-mode",
            "perf.disable-edge-startup-boost",
            "task.startupapptask.disabled",
            "privacy.disable-advertising-id",
            "privacy.disable-tailored-experiences",
            "privacy.disable-feedback-requests",
            "privacy.disable-cloud-content",
            "privacy.disable-app-launch-tracking",
            "privacy.disable-activity-history",
            "privacy.disable-handwriting-sharing",
        }.Where(quick.Contains).ToList();
        var moderate = new List<string>
        {
            "privacy.disable-telemetry",
            "privacy.disable-consumer-features",
            "svc.diagtrack.disabled",
            "svc.sysmain.disabled",
            "svc.wersvc.disabled",
            "task.appraiser.disabled",
            "task.programdataupdater.disabled",
            "task.ceipconsolidator.disabled",
            "task.usbceip.disabled",
            "debloat.cortana",
            "debloat.widgets",
        }.Where(quick.Contains).ToList();
        var maximum = new List<string>
        {
            "debloat.copilot",
            "debloat.recall-feature",
        }.Where(quick.Contains).ToList();
        moderate.AddRange(quick.Except(safe.Concat(moderate).Concat(maximum), StringComparer.OrdinalIgnoreCase));

        return new OptimizationPlan(
            "misc", "Misc",
            safe, moderate, maximum,
            "Safe", "Moderate", "Maximum",
            "Only safe background and privacy tweaks: fewer startup apps, less Edge background work, no Store auto-updates, and ad tracking and feedback requests off.",
            "Adds Cortana, Widgets, telemetry services and background maintenance tasks. Removed apps can be put back from the Microsoft Store.",
            "Everything, including Copilot and Recall. Read the warning before you apply.",
            "Moderate removes Cortana, Widgets and some Microsoft apps, disables telemetry services and turns off background maintenance tasks. Windows Update and Store updates still work when you start them yourself.",
            "Maximum also removes Copilot and Recall and disables Microsoft's compatibility and telemetry tasks. Removed apps can be put back from the Microsoft Store, but some Windows features will break until you revert them, background maintenance stops, and undo history for Recall is lost. More background tasks stop, not more heat. Every item can be turned back on below.");
    }

    private static OptimizationPlan BuildQolPlan()
    {
        var cards = TweakCatalog.QuickQol;
        var safe = cards.Where(c => c.Risk == TweakRisk.Safe).Select(c => c.Key).ToList();
        var moderate = cards.Where(c => c.Risk == TweakRisk.Caution).Select(c => c.Key).ToList();
        var risky = cards.Where(c => c.Risk == TweakRisk.Risky).Select(c => c.Key).ToList();

        var maxSummary = risky.Count > 0
            ? "Everything, including the risky convenience tweaks. Read the warning."
            : "Every quality-of-life tweak is in the lower tiers. Maximum adds only the shell tweaks above.";
        var maxWarning = risky.Count > 0
            ? "Maximum also applies quality-of-life tweaks that change Windows behavior and can break features. Read what each breaks on the cards below. Every item can be turned back on."
            : "Maximum applies every quality-of-life tweak, the same set as Moderate here. Expect a plainer Windows: some tips, suggestions and shell extras stay off until you revert them.";

        return new OptimizationPlan(
            "qol", "Quality of life",
            safe, moderate, risky,
            "Safe", "Moderate", "Maximum",
            "Only safe conveniences: fewer tips, banners and suggestions.",
            "Adds tweaks that change how Explorer and the taskbar behave. Some conveniences stop working until you revert them.",
            maxSummary,
            "Moderate turns off some Windows tips and suggestions. Windows feels plainer and some first-run help stops appearing. Every item can be turned back on below.",
            maxWarning);
    }

    // ------------------------------------------------------------------ events

    private void OnRescanClick(object sender, RoutedEventArgs e) => RescanRequested?.Invoke();

    private void OnCardActivated(object? sender, EventArgs e)
    {
        if (sender is Controls.TweakCardView view && view.DataContext is TweakCard card)
        {
            CardActivated?.Invoke(card);
        }
    }

    private void OnCardToggleRequested(object? sender, EventArgs e)
    {
        if (sender is Controls.TweakCardView view && view.DataContext is TweakCard card)
        {
            ToggleRequested?.Invoke(card);
        }
    }
}
