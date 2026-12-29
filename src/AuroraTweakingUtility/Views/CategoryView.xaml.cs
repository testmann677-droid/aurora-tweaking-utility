using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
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

        Board.CardActivated += card => CardActivated?.Invoke(card);
        Board.ToggleRequested += card => ToggleRequested?.Invoke(card);

        BuildSortRow();
        BuildTabs();

        if (!AppEdition.DebloatAllowed && page.Key.Equals("debloat", StringComparison.OrdinalIgnoreCase))
        {
            ContentRoot.Effect = new System.Windows.Media.Effects.BlurEffect { Radius = 10, KernelType = System.Windows.Media.Effects.KernelType.Gaussian };
            ContentRoot.Opacity = 0.65;
            ContentRoot.IsHitTestVisible = false;
            LockOverlay.Visibility = Visibility.Visible;
            LockTitle.Text = AuroraShared.Loc.T("lock.debloat", "Debloat is locked");
            LockBody.Text = AuroraShared.Loc.T("lock.debloatBody", "Debloat comes with Advanced and Premium.");
        }
    }

    private void BuildSortRow()
    {
        // Network keeps Name, Best privacy and Best latency. Best performance is removed there.
        var options = new List<(string Label, int Kind)>
        {
            (AuroraShared.Loc.T("sort.name", "Name"), 0),
        };
        if (!_page.Key.Equals("network", StringComparison.OrdinalIgnoreCase))
        {
            options.Add((AuroraShared.Loc.T("sort.performance", "Best performance"), 1));
        }
        options.Add((AuroraShared.Loc.T("sort.privacy", "Best privacy"), 2));
        options.Add((AuroraShared.Loc.T("sort.latency", "Best latency"), 3));

        foreach (var (label, kind) in options)
        {
            var button = new RadioButton
            {
                Content = label,
                Style = (Style)FindResource("TabButtonStyle"),
                GroupName = _page.Key + "-sort",
                Margin = new Thickness(4, 0, 0, 0),
                FontSize = 12.5,
                IsChecked = kind == 0,
                Focusable = true,
            };
            AutomationProperties.SetName(button, "Sort " + label);
            button.Checked += (_, _) =>
            {
                if (_sort == kind)
                {
                    return;
                }
                _sort = kind;
                ApplyTab();
            };
            SortPanel.Children.Add(button);
        }
    }

    private void BuildTabs()
    {
        if (_page.Tabs.Count <= 1)
        {
            // A page with one list needs no tab row.
            TabsHost.Visibility = Visibility.Collapsed;
            _activeTab = 0;
            ApplyTab();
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

    private void ApplyTab()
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
        Board.SetCards(list);

        CountText.Text = list.Count == 1 ? "1 tweak" : $"{list.Count} tweaks";
        EmptyText.Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyText.Text = query.Length > 0 ? $"No tweaks match \"{query}\"." : "No tweaks on this tab yet.";
        Board.ScrollToTop();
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

    private void OnOptimizeAppsClick(object sender, RoutedEventArgs e) => OptimizeAppsRequested?.Invoke();
}
