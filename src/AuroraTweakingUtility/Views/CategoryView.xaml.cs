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
    private static readonly Color TabIdle = Color.FromRgb(0xA3, 0xA3, 0xA3);
    private static readonly Color TabHover = Color.FromRgb(0xDD, 0xDD, 0xDD);
    private static readonly Color TabActive = Color.FromRgb(0xFF, 0xFF, 0xFF);

    private static readonly TimeSpan SwapOut = TimeSpan.FromMilliseconds(120);
    private static readonly TimeSpan SwapIn = TimeSpan.FromMilliseconds(220);
    private static readonly TimeSpan IndicatorSlide = TimeSpan.FromMilliseconds(260);

    private readonly TweakPage _page;
    private readonly List<RadioButton> _tabs = new();
    private int _activeTab = -1;
    private int _transition;

    public event Action<TweakCard>? CardActivated;
    public event Action<TweakCard>? ToggleRequested;
    public event Action? OptimizeAppsRequested;
    public event Action? UninstallerRequested;

    public CategoryView(TweakPage page)
    {
        _page = page;
        InitializeComponent();

        PageTitle.Text = page.Title;
        PageSubtitle.Text = page.Subtitle;

        if (page.Key.Equals("debloat", StringComparison.OrdinalIgnoreCase))
        {
            OptimizeAppsButton.Visibility = Visibility.Visible;
            UninstallerButton.Visibility = Visibility.Visible;
        }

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
            tab.Foreground = new SolidColorBrush(TabIdle);
            System.Windows.Automation.AutomationProperties.SetName(tab, page.Tabs[i].Name);
            tab.MouseEnter += (_, _) => OnTabHover(tab, true);
            tab.MouseLeave += (_, _) => OnTabHover(tab, false);
            tab.Unchecked += (_, _) => AnimateTabColor(tab, tab.IsMouseOver ? TabHover : TabIdle);
            tab.Checked += (_, _) =>
            {
                AnimateTabColor(tab, TabActive);
                SelectTab(index, true);
            };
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

    private void OnTabHover(RadioButton tab, bool entered)
    {
        if (tab.IsChecked == true)
        {
            return;
        }

        AnimateTabColor(tab, entered ? TabHover : TabIdle);
    }

    private static void AnimateTabColor(RadioButton tab, Color color)
    {
        if (tab.Foreground is not SolidColorBrush brush)
        {
            return;
        }

        var current = brush.Color;
        if (current == color)
        {
            return;
        }

        brush.BeginAnimation(SolidColorBrush.ColorProperty, null);
        brush.Color = color;

        if (!tab.IsLoaded)
        {
            return;
        }

        brush.BeginAnimation(
            SolidColorBrush.ColorProperty,
            new ColorAnimation(current, color, Motion.Quick) { EasingFunction = Motion.Ease });
    }

    private void SelectTab(int index, bool animate)
    {
        if (index < 0 || index >= _page.Tabs.Count || _activeTab == index)
        {
            return;
        }

        _activeTab = index;
        var tab = _page.Tabs[index];
        var transition = ++_transition;
        UpdateIndicator(animate);

        if (!animate || !IsLoaded)
        {
            ApplyTab(tab);
            return;
        }

        var ease = Motion.Ease;
        var outOpacity = CardsRoot.Opacity;
        var outY = CardsTranslate.Y;

        // Block clicks on the fading cards so a fast click cannot open a card from the old tab.
        CardsRoot.IsHitTestVisible = false;
        CardsRoot.BeginAnimation(OpacityProperty, null);
        CardsTranslate.BeginAnimation(TranslateTransform.YProperty, null);
        CardsRoot.Opacity = 1;
        CardsTranslate.Y = 0;

        var fadeOut = new DoubleAnimation(outOpacity, 0, SwapOut) { EasingFunction = ease };
        fadeOut.Completed += (_, _) =>
        {
            if (transition != _transition)
            {
                return;
            }

            ApplyTab(tab);

            CardsRoot.BeginAnimation(OpacityProperty, null);
            CardsTranslate.BeginAnimation(TranslateTransform.YProperty, null);
            CardsRoot.Opacity = 1;
            CardsTranslate.Y = 0;

            CardsRoot.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, SwapIn) { EasingFunction = ease });
            CardsTranslate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(10, 0, SwapIn) { EasingFunction = ease });
            AnimateCardsIn();
        };

        CardsRoot.BeginAnimation(OpacityProperty, fadeOut);
        CardsTranslate.BeginAnimation(
            TranslateTransform.YProperty,
            new DoubleAnimation(outY, -6, SwapOut) { EasingFunction = ease });
    }

    private void ApplyTab(TweakTab tab)
    {
        CardsItems.ItemsSource = tab.Cards;
        CountText.Text = tab.Cards.Count == 1 ? "1 tweak" : $"{tab.Cards.Count} tweaks";
        Scroller.ScrollToTop();
        CardsRoot.IsHitTestVisible = true;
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

        if (!animate)
        {
            TabIndicatorTransform.BeginAnimation(TranslateTransform.XProperty, null);
            TabIndicator.BeginAnimation(FrameworkElement.WidthProperty, null);
            TabIndicatorTransform.X = x;
            TabIndicator.Width = width;
            return;
        }

        var fromX = TabIndicatorTransform.X;
        var fromWidth = TabIndicator.Width;
        if (double.IsNaN(fromWidth) || fromWidth <= 0)
        {
            fromWidth = width;
        }

        TabIndicatorTransform.BeginAnimation(TranslateTransform.XProperty, null);
        TabIndicator.BeginAnimation(FrameworkElement.WidthProperty, null);
        TabIndicatorTransform.X = x;
        TabIndicator.Width = width;

        var ease = Motion.Ease;
        TabIndicatorTransform.BeginAnimation(
            TranslateTransform.XProperty,
            new DoubleAnimation(fromX, x, IndicatorSlide) { EasingFunction = ease });
        TabIndicator.BeginAnimation(
            FrameworkElement.WidthProperty,
            new DoubleAnimation(fromWidth, width, IndicatorSlide) { EasingFunction = ease });
    }

    private void OnTabsHostSizeChanged(object sender, SizeChangedEventArgs e) => UpdateIndicator(false);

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

    private void OnUninstallerClick(object sender, RoutedEventArgs e) => UninstallerRequested?.Invoke();
}
