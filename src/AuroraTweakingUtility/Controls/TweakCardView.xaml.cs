using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using AuroraTweakingUtility.Models;

namespace AuroraTweakingUtility.Controls;

public partial class TweakCardView : UserControl
{
    private static readonly Color CardBg = Color.FromRgb(0x1C, 0x1C, 0x20);
    private static readonly Color CardBgHover = Color.FromRgb(0x22, 0x22, 0x27);
    private static readonly Color CardBorder = Color.FromRgb(0x2A, 0x2A, 0x30);
    private static readonly Color CardBorderHover = Color.FromRgb(0x3C, 0x3C, 0x45);
    private static readonly Color CardBorderFocus = Color.FromRgb(0x6C, 0x6C, 0x78);

    private readonly SolidColorBrush _cardBg = new(CardBg);
    private readonly SolidColorBrush _cardBorder = new(CardBorder);
    private readonly DispatcherTimer _tipTimer;
    private FrameworkElement? _tipTarget;
    private string _pendingTipText = string.Empty;
    private bool _isHovered;
    private bool _isFocused;

    public event EventHandler? CardActivated;

    public TweakCardView()
    {
        InitializeComponent();
        Root.Background = _cardBg;
        Root.BorderBrush = _cardBorder;

        _tipTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(220) };
        _tipTimer.Tick += OnTipTimerTick;

        DataContextChanged += (_, _) => RefreshCard();
        Loaded += (_, _) => RefreshCard();
        Unloaded += (_, _) => CancelTip();
    }

    private TweakCard? Model => DataContext as TweakCard;

    private void RefreshCard()
    {
        if (Model is not { } card)
        {
            return;
        }

        RiskIcon.Data = (Geometry)Application.Current.FindResource(card.IsRisky ? "IconWarning" : "IconLock");
        RiskIcon.Stroke = (Brush)Application.Current.FindResource(card.IsRisky ? "RiskBrush" : "SafeBrush");
        AutomationProperties.SetName(Toggle, card.Title);
    }

    private void AnimateSurface(bool animate)
    {
        var background = _isHovered ? CardBgHover : CardBg;
        var border = _isFocused ? CardBorderFocus : (_isHovered ? CardBorderHover : CardBorder);

        if (!animate)
        {
            _cardBg.Color = background;
            _cardBorder.Color = border;
            return;
        }

        var duration = TimeSpan.FromMilliseconds(130);
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        _cardBg.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(background, duration) { EasingFunction = ease });
        _cardBorder.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(border, duration) { EasingFunction = ease });
    }

    private void OnMouseEnter(object sender, MouseEventArgs e)
    {
        _isHovered = true;
        AnimateSurface(true);
    }

    private void OnMouseLeave(object sender, MouseEventArgs e)
    {
        _isHovered = false;
        AnimateSurface(true);
    }

    private void OnGotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        _isFocused = true;
        AnimateSurface(true);
    }

    private void OnLostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        _isFocused = false;
        AnimateSurface(true);
    }

    private void OnMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left && !IsInsideToggle(e.OriginalSource as DependencyObject))
        {
            RaiseActivated();
        }
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Space) || IsInsideToggle(e.OriginalSource as DependencyObject))
        {
            return;
        }

        RaiseActivated();
        e.Handled = true;
    }

    private bool IsInsideToggle(DependencyObject? source)
    {
        while (source is not null)
        {
            if (ReferenceEquals(source, Toggle))
            {
                return true;
            }

            if (ReferenceEquals(source, this))
            {
                return false;
            }

            source = source is Visual ? VisualTreeHelper.GetParent(source) : LogicalTreeHelper.GetParent(source);
        }

        return false;
    }

    private void RaiseActivated() => CardActivated?.Invoke(this, EventArgs.Empty);

    private void OnImpactEnter(object sender, MouseEventArgs e) =>
        ScheduleTip(ImpactBadge, Model?.ImpactTip ?? string.Empty);

    private void OnRiskEnter(object sender, MouseEventArgs e) =>
        ScheduleTip(RiskBadge, Model?.RiskTip ?? string.Empty);

    private void OnBadgeLeave(object sender, MouseEventArgs e) => CancelTip();

    private void ScheduleTip(FrameworkElement target, string text)
    {
        _tipTimer.Stop();
        HideTipNow();
        _tipTarget = target;
        _pendingTipText = text;
        _tipTimer.Start();
    }

    private void CancelTip()
    {
        _tipTimer.Stop();
        HideTipNow();
    }

    private void OnTipTimerTick(object? sender, EventArgs e)
    {
        _tipTimer.Stop();
        if (_tipTarget is null || string.IsNullOrWhiteSpace(_pendingTipText))
        {
            return;
        }

        TipText.Text = _pendingTipText;
        TipPopup.PlacementTarget = _tipTarget;
        TipBorder.Opacity = 0;
        TipPopup.IsOpen = true;

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        TipBorder.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140)) { EasingFunction = ease });
    }

    private void HideTipNow()
    {
        if (!TipPopup.IsOpen)
        {
            _tipTarget = null;
            return;
        }

        TipPopup.IsOpen = false;
        TipBorder.BeginAnimation(OpacityProperty, null);
        TipBorder.Opacity = 0;
        _tipTarget = null;
    }
}
