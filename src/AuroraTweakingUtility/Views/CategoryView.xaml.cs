using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using AuroraTweakingUtility.Controls;
using AuroraTweakingUtility.Models;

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
        Dispatcher.BeginInvoke(new Action(() => UpdateIndicator(false)), System.Windows.Threading.DispatcherPriority.Loaded);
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
        GroupHeading.Text = tab.Name;
        Scroller.ScrollToTop();

        if (animate)
        {
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            var duration = TimeSpan.FromMilliseconds(170);
            CardsRoot.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, duration) { EasingFunction = ease });
            CardsTranslate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(8, 0, duration) { EasingFunction = ease });
        }

        UpdateIndicator(animate);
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

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        TabIndicatorTransform.BeginAnimation(
            TranslateTransform.XProperty,
            new DoubleAnimation(x, TimeSpan.FromMilliseconds(230)) { EasingFunction = ease });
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
