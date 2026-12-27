using System.Windows;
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
    private int _activeTab = -1;

    public event Action<TweakCard>? CardActivated;

    public CategoryView(TweakPage page)
    {
        _page = page;
        InitializeComponent();

        PageTitle.Text = page.Title;
        PageSubtitle.Text = page.Subtitle;

        for (var i = 0; i < page.Tabs.Count; i++)
        {
            var index = i;
            var tab = new RadioButton
            {
                Content = page.Tabs[i].Name,
                Style = (Style)FindResource("TabButtonStyle"),
                GroupName = page.Key + "-tabs",
                Margin = new Thickness(0, 0, 2, 0),
                Focusable = true,
            };
            System.Windows.Automation.AutomationProperties.SetName(tab, page.Tabs[i].Name);
            tab.Checked += (_, _) => SelectTab(index, true);
            _tabs.Add(tab);
            TabsPanel.Children.Add(tab);
        }

        Loaded += OnLoaded;
        if (_tabs.Count > 0)
        {
            _tabs[0].IsChecked = true;
        }
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            UpdateIndicator(false);
            AnimateCardsIn();
        }), DispatcherPriority.Loaded);
    }

    private void SelectTab(int index, bool animate)
    {
        if (index < 0 || index >= _page.Tabs.Count || _activeTab == index)
        {
            return;
        }

        _activeTab = index;
        var tab = _page.Tabs[index];
        CardsItems.ItemsSource = tab.Cards;
        CountText.Text = tab.Cards.Count == 1 ? "1 tweak" : $"{tab.Cards.Count} tweaks";
        Scroller.ScrollToTop();

        if (animate && IsLoaded)
        {
            CardsRoot.BeginAnimation(OpacityProperty, null);
            CardsRoot.Opacity = 1;
            CardsTranslate.BeginAnimation(TranslateTransform.YProperty, null);
            CardsTranslate.Y = 10;
            CardsTranslate.BeginAnimation(
                TranslateTransform.YProperty,
                new DoubleAnimation(10, 0, Motion.Normal) { EasingFunction = Motion.Ease });
            AnimateCardsIn();
        }

        UpdateIndicator(animate);
    }

    private void AnimateCardsIn()
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            var index = 0;
            foreach (var card in FindCards(CardsItems))
            {
                card.PlayEntrance(index++);
            }
        }), DispatcherPriority.Loaded);
    }

    private static IEnumerable<TweakCardView> FindCards(DependencyObject root)
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is TweakCardView view)
            {
                yield return view;
            }
            else
            {
                foreach (var nested in FindCards(child))
                {
                    yield return nested;
                }
            }
        }
    }

    private void UpdateIndicator(bool animate)
    {
        if (_activeTab < 0 || _activeTab >= _tabs.Count)
        {
            return;
        }

        var tab = _tabs[_activeTab];
        var width = tab.ActualWidth;
        if (width <= 0)
        {
            return;
        }

        var x = tab.TranslatePoint(new Point(0, 0), TabsHost).X;
        TabIndicator.Width = width;

        if (!animate)
        {
            TabIndicatorTransform.BeginAnimation(TranslateTransform.XProperty, null);
            TabIndicatorTransform.X = x;
            return;
        }

        TabIndicatorTransform.BeginAnimation(
            TranslateTransform.XProperty,
            new DoubleAnimation(x, TimeSpan.FromMilliseconds(230)) { EasingFunction = Motion.Ease });
    }

    private void OnTabsHostSizeChanged(object sender, SizeChangedEventArgs e) => UpdateIndicator(false);

    private void OnCardActivated(object? sender, EventArgs e)
    {
        if (sender is TweakCardView view && view.DataContext is TweakCard card)
        {
            CardActivated?.Invoke(card);
        }
    }
}
