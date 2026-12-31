using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using AuroraTweakingUtility.Controls;
using AuroraTweakingUtility.Models;
using AuroraTweakingUtility.Services;

namespace AuroraTweakingUtility.Views;

/// <summary>
/// Advanced page: a list of creator tabs (Rixsm Tweaks, NoDelayPlus, NearPing), then the pack
/// folders, then the real tweak cards inside the chosen folder.
/// </summary>
public partial class AdvancedView : UserControl
{
    private sealed record Creator(string Name, string Description, string Icon, IReadOnlyList<TweakPack> Packs);

    private readonly TweakService _tweaks;
    private readonly IReadOnlyList<Creator> _creators;
    private TweakPack? _openPack;
    private Creator? _activeCreator;
    private bool _inCreator;
    private string _supportSignature = string.Empty;

    public event Action<TweakCard>? CardActivated;
    public event Action<TweakCard>? ToggleRequested;

    public AdvancedView(
        TweakService tweaks,
        IReadOnlyList<TweakPack> rixsmPacks,
        IReadOnlyList<TweakPack> noDelayPacks,
        IReadOnlyList<TweakPack> nearPingPacks)
    {
        _tweaks = tweaks;
        InitializeComponent();
        _creators = new[]
        {
            new Creator(
                "Rixsm Tweaks",
                "Original tweak scripts by Risxm, repackaged for Aurora. Pick a folder to open its tweaks.",
                "folder",
                rixsmPacks),
            new Creator(
                "NoDelayPlus",
                "Performance, privacy and quality-of-life tweaks from Zero Delay Plus. Shared tweaks stay in sync with Aurora.",
                "sliders",
                noDelayPacks),
            new Creator(
                "NearPing",
                "Wi-Fi tuning, game traffic QoS, region and network tools from Near Ping.",
                "network",
                nearPingPacks),
        };
        _activeCreator = _creators[0];

        _tweaks.StateChanged += OnStateChanged;
        Unloaded += (_, _) => _tweaks.StateChanged -= OnStateChanged;
        ShowCreators();
        _supportSignature = BuildSupportSignature();
    }

    private string BuildSupportSignature()
    {
        var parts = new List<string>();
        foreach (var creator in _creators)
        {
            foreach (var pack in creator.Packs)
            {
                parts.Add($"{pack.Name}:{Supported(pack).Count}");
            }
        }
        return string.Join("|", parts);
    }

    private void OnStateChanged()
    {
        // Only rebuild when the supported set changes (for example when GPU vendor checks finish).
        // Toggling a card must not reset the pack view or scroll position.
        var signature = BuildSupportSignature();
        if (signature == _supportSignature)
        {
            return;
        }
        _supportSignature = signature;

        if (_openPack is not null)
        {
            var pack = FindSupportedPack(_openPack.Name);
            if (pack is null)
            {
                ShowPacks(_activeCreator ?? _creators[0]);
            }
            else
            {
                ShowPack(pack);
            }
        }
        else if (_inCreator)
        {
            ShowPacks(_activeCreator ?? _creators[0]);
        }
        else
        {
            ShowCreatorsHost();
        }
    }

    private static IReadOnlyList<TweakCard> Supported(TweakPack pack) =>
        pack.Cards.Where(c => c.IsSupported).ToList();

    private TweakPack? FindSupportedPack(string name)
    {
        var creator = _activeCreator ?? _creators[0];
        var pack = creator.Packs.FirstOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (pack is null)
        {
            return null;
        }
        var cards = Supported(pack);
        return cards.Count > 0 ? pack with { Cards = cards } : null;
    }

    // ------------------------------------------------------------------ level 1: creators

    private void ShowCreators()
    {
        _openPack = null;
        _inCreator = false;
        PageTitle.Text = "Advanced";
        PageSubtitle.Visibility = Visibility.Collapsed;
        BackButton.Visibility = Visibility.Collapsed;
        Scroller.ScrollToTop();

        ShowCreatorsHost();
        PacksList.Visibility = Visibility.Collapsed;
        TweaksList.Visibility = Visibility.Collapsed;
        PackCountText.Visibility = Visibility.Collapsed;
        TweakCountText.Visibility = Visibility.Collapsed;
    }

    private void ShowCreatorsHost()
    {
        CreatorsHost.Children.Clear();
        CreatorsHost.Visibility = Visibility.Visible;
        foreach (var creator in _creators)
        {
            var button = new Button
            {
                Style = (Style)FindResource("OptionButtonStyle"),
                Margin = new Thickness(0, 0, 10, 10),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Content = BuildCreatorContent(creator),
            };
            AutomationProperties.SetName(button, creator.Name);
            var captured = creator;
            button.Click += (_, _) => ShowPacks(captured);
            CreatorsHost.Children.Add(button);
        }
    }

    private FrameworkElement BuildCreatorContent(Creator creator)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        grid.Children.Add(BuildIconChip(creator.Icon));

        var texts = new StackPanel { Margin = new Thickness(14, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center };
        texts.Children.Add(new TextBlock
        {
            Text = creator.Name,
            FontSize = 15.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = (Brush)FindResource("TextBrush"),
        });
        texts.Children.Add(new TextBlock
        {
            Text = creator.Description,
            FontSize = 12.5,
            Foreground = (Brush)FindResource("TextSecondaryBrush"),
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 18,
            Margin = new Thickness(0, 4, 0, 0),
        });
        var visibleFolders = creator.Packs.Count(pack => pack.Cards.Any(card => card.IsSupported));
        texts.Children.Add(new TextBlock
        {
            Text = visibleFolders == 1 ? "1 folder" : $"{visibleFolders} folders",
            FontSize = 12,
            Foreground = (Brush)FindResource("TextMutedBrush"),
            Margin = new Thickness(0, 5, 0, 0),
        });
        Grid.SetColumn(texts, 1);
        grid.Children.Add(texts);

        var chevron = new Path
        {
            Data = (Geometry)FindResource("IconChevronRight"),
            Width = 14,
            Height = 14,
            Stretch = Stretch.Uniform,
            Stroke = (Brush)FindResource("TextSecondaryBrush"),
            StrokeThickness = 1.8,
            StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(chevron, 2);
        grid.Children.Add(chevron);
        return grid;
    }

    // ------------------------------------------------------------------ level 2: pack folders

    private void ShowPacks(Creator creator)
    {
        _openPack = null;
        _activeCreator = creator;
        _inCreator = true;
        PageTitle.Text = creator.Name;
        PageSubtitle.Text = creator.Name == "Rixsm Tweaks"
            ? "Pick a folder. Credits to Risxm for the original scripts."
            : $"Pick a folder to open its {creator.Name} tweaks.";
        PageSubtitle.Visibility = Visibility.Visible;
        BackButton.Visibility = Visibility.Visible;
        BackLabel.Text = "Advanced";
        AutomationProperties.SetName(BackButton, "Back to Advanced");
        Scroller.ScrollToTop();

        var packs = creator.Packs
            .Select(pack => pack with { Cards = Supported(pack) })
            .Where(pack => pack.Cards.Count > 0)
            .ToList();

        CreatorsHost.Visibility = Visibility.Collapsed;
        PacksList.ItemsSource = packs;
        PacksList.Visibility = Visibility.Visible;
        PackCountText.Text = packs.Count == 1 ? "1 folder" : $"{packs.Count} folders";
        PackCountText.Visibility = Visibility.Visible;
        TweaksList.Visibility = Visibility.Collapsed;
        TweakCountText.Visibility = Visibility.Collapsed;
    }

    private void OnPackClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element && element.DataContext is TweakPack pack)
        {
            var cards = pack.Cards.Where(c => c.IsSupported).ToList();
            if (cards.Count > 0)
            {
                ShowPack(pack with { Cards = cards });
            }
        }
    }

    // ------------------------------------------------------------------ level 3: pack tweaks

    private void ShowPack(TweakPack pack)
    {
        _openPack = pack;
        _inCreator = true;
        var cards = pack.Cards.Where(c => c.IsSupported).ToList();
        PageTitle.Text = pack.Name;
        PageSubtitle.Text = pack.Description;
        PageSubtitle.Visibility = Visibility.Visible;
        BackButton.Visibility = Visibility.Visible;
        var creator = _activeCreator ?? _creators[0];
        BackLabel.Text = creator.Name;
        AutomationProperties.SetName(BackButton, $"Back to {creator.Name}");
        Scroller.ScrollToTop();

        CreatorsHost.Visibility = Visibility.Collapsed;
        PacksList.Visibility = Visibility.Collapsed;
        PackCountText.Visibility = Visibility.Collapsed;
        TweakCountText.Text = cards.Count == 1 ? "1 tweak" : $"{cards.Count} tweaks";
        TweakCountText.Visibility = Visibility.Visible;
        TweaksList.ItemsSource = cards;
        TweaksList.Visibility = Visibility.Visible;
    }

    private void OnCardActivated(object? sender, EventArgs e)
    {
        if (sender is TweakCardView view && view.DataContext is TweakCard card)
        {
            CardActivated?.Invoke(card);
        }
    }

    private void OnToggleRequested(object? sender, EventArgs e)
    {
        if (sender is TweakCardView view && view.DataContext is TweakCard card)
        {
            ToggleRequested?.Invoke(card);
        }
    }

    private void OnBackClick(object sender, RoutedEventArgs e)
    {
        if (_openPack is not null)
        {
            ShowPacks(_activeCreator ?? _creators[0]);
        }
        else
        {
            ShowCreators();
        }
    }

    private UIElement BuildIconChip(string iconKey)
    {
        return new Border
        {
            Width = 40,
            Height = 40,
            CornerRadius = new CornerRadius(10),
            Background = (Brush)FindResource("ChipBrush"),
            BorderBrush = (Brush)FindResource("CardBorderBrush"),
            BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new Path
            {
                Data = IconLibrary.Get(iconKey),
                Width = 18,
                Height = 18,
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
    }
}
