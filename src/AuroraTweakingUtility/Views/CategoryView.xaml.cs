using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using AuroraTweakingUtility.Controls;
using AuroraTweakingUtility.Models;
using AuroraTweakingUtility.Services;

namespace AuroraTweakingUtility.Views;

public partial class CategoryView : UserControl
{
    private readonly TweakPage _page;
    private readonly List<RadioButton> _tabs = new();
    private readonly DispatcherTimer _searchDebounce;
    private int _activeTab = -1;
    private int _sort;
    private int _applyVersion;

    public event Action<TweakCard>? CardActivated;
    public event Action<TweakCard>? ToggleRequested;
    public event Action? OptimizeAppsRequested;

    public CategoryView(TweakPage page)
    {
        _page = page;
        InitializeComponent();

        PageTitle.Text = AuroraShared.Loc.T("nav." + page.Key, page.Title);
        PageSubtitle.Text = page.Subtitle;

        if (page.Key.Equals("debloat", StringComparison.OrdinalIgnoreCase))
        {
            OptimizeAppsButton.Visibility = Visibility.Visible;
        }

        _searchDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(110) };
        _searchDebounce.Tick += (_, _) =>
        {
            _searchDebounce.Stop();
            ApplyTab();
        };

        BuildSortRow();
        BuildTabs();

        if (!AppEdition.DebloatAllowed && page.Key.Equals("debloat", StringComparison.OrdinalIgnoreCase))
        {
            ContentRoot.Effect = new System.Windows.Media.Effects.BlurEffect { Radius = 10, KernelType = System.Windows.Media.Effects.KernelType.Gaussian };
            ContentRoot.Opacity = 0.65;
            ContentRoot.IsHitTestVisible = false;
            LockOverlay.Visibility = Visibility.Visible;
            LockTitle.Text = AuroraShared.Loc.T("lock.debloat", "Debloat is locked");
            LockBody.Text = AuroraShared.Loc.T("lock.debloatBody", "Debloat comes with Basic and Premium.");
        }
    }

    private void BuildSortRow()
    {
        var labels = new[]
        {
            AuroraShared.Loc.T("sort.name", "Name"),
            AuroraShared.Loc.T("sort.performance", "Best performance"),
            AuroraShared.Loc.T("sort.privacy", "Best privacy"),
            AuroraShared.Loc.T("sort.latency", "Best latency"),
        };

        for (var i = 0; i < labels.Length; i++)
        {
            var index = i;
            var button = new RadioButton
            {
                Content = labels[i],
                Style = (Style)FindResource("TabButtonStyle"),
                GroupName = _page.Key + "-sort",
                Margin = new Thickness(4, 0, 0, 0),
                FontSize = 12.5,
                IsChecked = i == 0,
                Focusable = true,
            };
            AutomationProperties.SetName(button, "Sort " + labels[i]);
            button.Checked += (_, _) =>
            {
                if (_sort == index)
                {
                    return;
                }
                _sort = index;
                ApplyTab();
            };
            SortPanel.Children.Add(button);
        }
    }

    private void BuildTabs()
    {
        if (_page.Tabs.Count <= 1)
        {
            _activeTab = 0;
            if (_page.Key.Equals("advanced", StringComparison.OrdinalIgnoreCase) && _page.Tabs.Count == 1)
            {
                // Advanced shows the single Rixsm Tweaks pack as a visible tab.
                TabsHost.Visibility = Visibility.Visible;
                var onlyTab = new RadioButton
                {
                    Content = _page.Tabs[0].Name,
                    Style = (Style)FindResource("TabButtonStyle"),
                    GroupName = _page.Key + "-tabs",
                    Margin = new Thickness(0, 0, 4, 0),
                    IsChecked = true,
                    Focusable = true,
                };
                AutomationProperties.SetName(onlyTab, _page.Tabs[0].Name);
                _tabs.Add(onlyTab);
                TabsPanel.Children.Add(onlyTab);
                ApplyTab(false);
                return;
            }

            // A page with one list needs no tab row.
            TabsHost.Visibility = Visibility.Collapsed;
            ApplyTab(false);
            return;
        }

        for (var i = 0; i < _page.Tabs.Count; i++)
        {
            var index = i;
            var tab = new RadioButton
            {
                Content = _page.Tabs[i].Name,
                Style = (Style)FindResource("TabButtonStyle"),
                GroupName = _page.Key + "-tabs",
                Margin = new Thickness(0, 0, 4, 0),
                Focusable = true,
            };
            AutomationProperties.SetName(tab, _page.Tabs[i].Name);
            tab.Checked += (_, _) => SelectTab(index);
            _tabs.Add(tab);
            TabsPanel.Children.Add(tab);
        }

        _tabs[0].IsChecked = true;
    }

    private void SelectTab(int index)
    {
        if (index < 0 || index >= _page.Tabs.Count || _activeTab == index)
        {
            return;
        }

        _activeTab = index;
        ApplyTab();
    }

    private void OnSearchFocusChanged(object sender, System.Windows.Input.KeyboardFocusChangedEventArgs e) => UpdateSearchHint();

    private void UpdateSearchHint() =>
        SearchHint.Visibility = string.IsNullOrEmpty(SearchBox.Text) && !SearchBox.IsKeyboardFocused
            ? Visibility.Visible
            : Visibility.Collapsed;

    private void OnSearchChanged(object sender, TextChangedEventArgs e)
    {
        UpdateSearchHint();
        _searchDebounce.Stop();
        _searchDebounce.Start();
    }

    private IReadOnlyList<TweakCard> SourceCards()
    {
        if (_activeTab < 0 || _activeTab >= _page.Tabs.Count)
        {
            return Array.Empty<TweakCard>();
        }
        return _page.Tabs[_activeTab].Cards;
    }

    private static bool Matches(TweakCard card, string word) =>
        card.Title.Contains(word, StringComparison.OrdinalIgnoreCase)
        || card.Summary.Contains(word, StringComparison.OrdinalIgnoreCase)
        || card.CategoryName.Contains(word, StringComparison.OrdinalIgnoreCase)
        || card.Tags.Any(tag => tag.Contains(word, StringComparison.OrdinalIgnoreCase));

    private IEnumerable<TweakCard> SortCards(IEnumerable<TweakCard> cards) => _sort switch
    {
        1 => cards
            .OrderByDescending(c => c.PerformanceScore)
            .ThenByDescending(c => c.Impact)
            .ThenBy(c => c.Title, StringComparer.OrdinalIgnoreCase),
        2 => cards
            .OrderByDescending(c => c.PrivacyScore)
            .ThenByDescending(c => c.Impact)
            .ThenBy(c => c.Title, StringComparer.OrdinalIgnoreCase),
        3 => cards
            .OrderByDescending(c => c.LatencyGainMs)
            .ThenByDescending(c => c.PingGainMs)
            .ThenByDescending(c => c.Impact)
            .ThenBy(c => c.Title, StringComparer.OrdinalIgnoreCase),
        _ => cards.OrderBy(c => c.Title, StringComparer.OrdinalIgnoreCase),
    };

    private void ApplyTab() => ApplyTab(true);

    private void ApplyTab(bool animate)
    {
        var query = SearchBox.Text.Trim();
        IEnumerable<TweakCard> cards = SourceCards().Where(c => c.IsSupported);
        if (query.Length > 0)
        {
            var words = query.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            cards = cards.Where(c => words.All(word => Matches(c, word)));
        }

        var list = SortCards(cards).ToList();
        UpdateBoostLabels(list);

        var grouped = list.Any(c => !string.IsNullOrWhiteSpace(c.Group));
        if (grouped)
        {
            CardsItems.ItemsSource = null;
            CardsItems.Visibility = Visibility.Collapsed;
            GroupsHost.Visibility = Visibility.Visible;
            GroupsHost.Children.Clear();
            foreach (var group in list.GroupBy(c => c.Group).OrderBy(g => g.Min(c => c.GroupOrder)).ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase))
            {
                GroupsHost.Children.Add(new TextBlock
                {
                    Text = string.IsNullOrWhiteSpace(group.Key) ? "More Tweaks" : group.Key,
                    FontSize = 13,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = (Brush)FindResource("TextSecondaryBrush"),
                    Margin = new Thickness(2, 4, 0, 10),
                });
                var control = new ItemsControl
                {
                    Focusable = false,
                    ItemsSource = group.ToList(),
                    ItemsPanel = (ItemsPanelTemplate)FindResource("TweakCardsPanel"),
                    ItemTemplate = (DataTemplate)FindResource("TweakCardTemplate"),
                    Margin = new Thickness(0, 0, 0, 12),
                };
                GroupsHost.Children.Add(control);
            }
        }
        else
        {
            GroupsHost.Visibility = Visibility.Collapsed;
            GroupsHost.Children.Clear();
            CardsItems.Visibility = Visibility.Visible;
            CardsItems.ItemsSource = list;
        }
        CountText.Text = list.Count == 1 ? "1 tweak" : $"{list.Count} tweaks";
        EmptyText.Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyText.Text = query.Length > 0 ? $"No tweaks match \"{query}\"." : "No tweaks on this tab yet.";
        Scroller.ScrollToTop();

        var version = ++_applyVersion;
        CardsRoot.BeginAnimation(OpacityProperty, null);
        if (!animate || !IsLoaded)
        {
            CardsRoot.Opacity = 1;
            return;
        }

        CardsRoot.Opacity = 0;
        var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(130))
        {
            EasingFunction = Motion.Ease,
        };
        fade.Completed += (_, _) =>
        {
            if (version == _applyVersion)
            {
                CardsRoot.Opacity = 1;
            }
        };
        CardsRoot.BeginAnimation(OpacityProperty, fade);
    }

    private void UpdateBoostLabels(IReadOnlyList<TweakCard> visible)
    {
        foreach (var card in _page.Tabs.SelectMany(t => t.Cards))
        {
            card.BoostText = string.Empty;
        }

        foreach (var card in visible)
        {
            card.BoostText = _sort switch
            {
                1 when card.FpsGain > 0 => AuroraShared.Loc.F("boost.fps", "Est. +{0}% FPS", card.FpsGain),
                1 when card.LatencyGainMs > 0 => AuroraShared.Loc.F("boost.latency", "Est. −{0} ms latency", card.LatencyGainMs),
                1 when card.PingGainMs > 0 => AuroraShared.Loc.F("boost.ping", "Est. −{0} ms ping", card.PingGainMs),
                2 when card.PrivacyScore >= 3 => AuroraShared.Loc.T("boost.privacyHigh", "High privacy"),
                2 when card.PrivacyScore == 2 => AuroraShared.Loc.T("boost.privacyGood", "Good privacy"),
                3 when card.LatencyGainMs > 0 => AuroraShared.Loc.F("boost.latency", "Est. −{0} ms latency", card.LatencyGainMs),
                3 when card.PingGainMs > 0 => AuroraShared.Loc.F("boost.ping", "Est. −{0} ms ping", card.PingGainMs),
                _ => string.Empty,
            };
        }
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

    private void OnOptimizeAppsClick(object sender, RoutedEventArgs e) => OptimizeAppsRequested?.Invoke();
}
