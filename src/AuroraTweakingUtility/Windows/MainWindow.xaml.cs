using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using AuroraTweakingUtility.Data;
using AuroraTweakingUtility.Interop;
using AuroraTweakingUtility.Models;
using AuroraTweakingUtility.Services;
using AuroraTweakingUtility.Views;

namespace AuroraTweakingUtility.Windows;

public partial class MainWindow : Window
{
    private readonly Dictionary<string, FrameworkElement> _pages = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, RadioButton> _navButtons = new(StringComparer.OrdinalIgnoreCase);
    private readonly DispatcherTimer _toastTimer;
    private readonly SystemMonitor _monitor = new();
    private FrameworkElement? _currentPage;
    private string _currentKey = string.Empty;

    public MainWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => DwmHelper.ApplyWindowAttributes(this);

        // Keep the first window inside the working area on smaller displays.
        var workArea = SystemParameters.WorkArea;
        Width = Math.Min(Width, Math.Max(MinWidth, workArea.Width - 48));
        Height = Math.Min(Height, Math.Max(MinHeight, workArea.Height - 48));

        _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2600) };
        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer.Stop();
            HideToast();
        };

        foreach (var button in new[] { NavHome, NavPerformance, NavGeneral, NavDebloat, NavNetwork, NavAdvanced })
        {
            _navButtons[(string)button.Tag] = button;
            button.Checked += OnNavChecked;
        }

        DetailOverlay.Applied += ShowToast;
        Loaded += OnLoaded;
        Closed += (_, _) => _monitor.Stop();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        NavHome.IsChecked = true;
        Dispatcher.BeginInvoke(new Action(() => UpdateNavHighlight(false)), DispatcherPriority.Loaded);
        _monitor.Start();
        Motion.FadeSlideIn(ShellGrid, 0, 10, 300);
    }

    private void OnNavChecked(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { Tag: string key })
        {
            Navigate(key);
            UpdateNavHighlight(true);
        }
    }

    private void Navigate(string key)
    {
        if (string.Equals(_currentKey, key, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var page = GetOrCreatePage(key);
        _currentKey = key;

        if (_currentPage is not null)
        {
            _currentPage.BeginAnimation(OpacityProperty, null);
            _currentPage.Visibility = Visibility.Collapsed;
        }

        _currentPage = page;
        if (page is HomeView homeView)
        {
            homeView.RefreshStats();
        }

        if (!PageHost.Children.Contains(page))
        {
            PageHost.Children.Add(page);
        }

        page.Visibility = Visibility.Visible;
        page.Opacity = 0;

        var translate = page.RenderTransform as TranslateTransform;
        if (translate is null)
        {
            translate = new TranslateTransform();
            page.RenderTransform = translate;
        }

        translate.BeginAnimation(TranslateTransform.YProperty, null);
        translate.Y = 12;

        var ease = Motion.Ease;
        var duration = TimeSpan.FromMilliseconds(240);
        page.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, duration) { EasingFunction = ease });
        translate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(12, 0, duration) { EasingFunction = ease });
    }

    private FrameworkElement GetOrCreatePage(string key)
    {
        if (_pages.TryGetValue(key, out var existing))
        {
            return existing;
        }

        FrameworkElement page;
        if (key.Equals("home", StringComparison.OrdinalIgnoreCase))
        {
            var home = new HomeView(_monitor);
            home.NavigateRequested += NavigateFromHome;
            home.ToastRequested += ShowToast;
            page = home;
        }
        else if (key.Equals("performance", StringComparison.OrdinalIgnoreCase))
        {
            page = new PerformanceView(_monitor);
        }
        else
        {
            var data = TweakCatalog.Pages.FirstOrDefault(p => p.Key.Equals(key, StringComparison.OrdinalIgnoreCase))
                ?? TweakCatalog.Pages[0];
            var view = new CategoryView(data);
            view.CardActivated += DetailOverlay.Open;
            page = view;
        }

        _pages[key] = page;
        return page;
    }

    private void NavigateFromHome(string key)
    {
        if (_navButtons.TryGetValue(key, out var button))
        {
            if (button.IsChecked == true)
            {
                Navigate(key);
                UpdateNavHighlight(true);
            }
            else
            {
                button.IsChecked = true;
            }
        }
    }

    private void UpdateNavHighlight(bool animate)
    {
        var current = _navButtons.Values.FirstOrDefault(b => b.IsChecked == true);
        if (current is null || NavPanel.Parent is not UIElement host)
        {
            return;
        }

        var y = current.TranslatePoint(new Point(0, 0), host).Y;
        if (double.IsNaN(y) || y < 0)
        {
            return;
        }

        if (!animate)
        {
            NavHighlightTransform.BeginAnimation(TranslateTransform.YProperty, null);
            NavHighlightTransform.Y = y;
            return;
        }

        NavHighlightTransform.BeginAnimation(
            TranslateTransform.YProperty,
            new DoubleAnimation(y, TimeSpan.FromMilliseconds(250)) { EasingFunction = Motion.Ease });
    }

    private void ShowToast(string message)
    {
        _toastTimer.Stop();
        ToastText.Text = message;
        Toast.Visibility = Visibility.Visible;

        Toast.BeginAnimation(OpacityProperty, null);
        Toast.Opacity = 0;
        ToastTranslate.BeginAnimation(TranslateTransform.YProperty, null);
        ToastTranslate.Y = 10;

        var ease = Motion.Ease;
        var duration = Motion.Normal;
        Toast.BeginAnimation(OpacityProperty, new DoubleAnimation(1, duration) { EasingFunction = ease });
        ToastTranslate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, duration) { EasingFunction = ease });
        _toastTimer.Start();
    }

    private void HideToast()
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseIn };
        var duration = TimeSpan.FromMilliseconds(190);
        var fade = new DoubleAnimation(0, duration) { EasingFunction = ease };
        fade.Completed += (_, _) =>
        {
            if (!_toastTimer.IsEnabled)
            {
                Toast.Visibility = Visibility.Collapsed;
            }
        };
        Toast.BeginAnimation(OpacityProperty, fade);
        ToastTranslate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(6, duration) { EasingFunction = ease });
    }

    private void OnMinimizeClick(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnMaximizeClick(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    private void OnWindowStateChanged(object? sender, EventArgs e)
    {
        if (MaximizeGlyph is null)
        {
            return;
        }

        MaximizeGlyph.Data = (Geometry)FindResource(WindowState == WindowState.Maximized ? "IconRestore" : "IconMaximize");
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && DetailOverlay.IsOpen)
        {
            DetailOverlay.Close();
            e.Handled = true;
        }
    }
}
