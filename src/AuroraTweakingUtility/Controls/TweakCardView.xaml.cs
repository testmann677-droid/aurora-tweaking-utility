using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using AuroraTweakingUtility.Models;
using AuroraTweakingUtility.Services;

namespace AuroraTweakingUtility.Controls;

public partial class TweakCardView : UserControl
{
    private static readonly Color CardBg = Color.FromRgb(0x15, 0x15, 0x15);
    private static readonly Color CardBgHover = Color.FromRgb(0x1B, 0x1B, 0x1B);
    private static readonly Color CardBgOn = Color.FromRgb(0x19, 0x19, 0x19);
    private static readonly Color CardBgOnHover = Color.FromRgb(0x1F, 0x1F, 0x1F);
    private static readonly Color CardBorder = Color.FromRgb(0x23, 0x23, 0x23);
    private static readonly Color CardBorderOn = Color.FromRgb(0x34, 0x34, 0x34);
    private static readonly Color CardBorderHover = Color.FromRgb(0x35, 0x35, 0x35);
    private static readonly Color CardBorderFocus = Color.FromRgb(0x6E, 0x6E, 0x6E);
    private static readonly Color IconIdle = Color.FromRgb(0x8C, 0x8C, 0x8C);
    private static readonly Color IconActive = Color.FromRgb(0xFF, 0xFF, 0xFF);

    // One frozen blur shared by every locked card, so refreshing a card never allocates an effect.
    private static readonly System.Windows.Media.Effects.BlurEffect LockBlur = CreateLockBlur();

    private readonly SolidColorBrush _cardBg = new(CardBg);
    private readonly SolidColorBrush _cardBorder = new(CardBorder);
    private readonly SolidColorBrush _iconBrush = new(IconIdle);
    private readonly DispatcherTimer _tipTimer;
    private TweakCard? _boundCard;
    private FrameworkElement? _tipTarget;
    private string _pendingTipText = string.Empty;
    private bool _isHovered;
    private bool _isFocused;
    private bool _attached;

    public event EventHandler? CardActivated;
    public event EventHandler? ToggleRequested;

    public TweakCardView()
    {
        InitializeComponent();
        Root.Background = _cardBg;
        Root.BorderBrush = _cardBorder;
        CardIcon.Stroke = _iconBrush;

        _tipTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(90) };
        _tipTimer.Tick += OnTipTimerTick;

        // The switch never changes itself. The main window confirms, applies and then updates IsOn.
        Toggle.PreviewMouseLeftButtonDown += (_, e) =>
        {
            e.Handled = true;
            RaiseToggle();
        };
        Toggle.PreviewKeyDown += (_, e) =>
        {
            if (e.Key is Key.Space or Key.Enter)
            {
                e.Handled = true;
                RaiseToggle();
            }
        };
        Toggle.Click += (_, _) =>
        {
            // Automation invoke path: undo the self-toggle and ask for the real change.
            if (Model is { } card)
            {
                Toggle.IsChecked = card.IsOn;
            }
            RaiseToggle();
        };

        DataContextChanged += OnDataContextChanged;
        Loaded += (_, _) =>
        {
            AttachModel();
            RefreshCard();
        };
        Unloaded += (_, _) =>
        {
            DetachModel();
            CancelTip();
        };
    }

    private TweakCard? Model => DataContext as TweakCard;

    /// <summary>Staggered entrance used when a tab or page appears.</summary>
    public void PlayEntrance(int index)
    {
        Motion.FadeSlideIn(Root, Math.Min(index, 9) * 28, 10, 260);
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        // Tab switches build new card views. Only subscribe while the view is in the tree,
        // so discarded views can be collected instead of piling up behind the catalog.
        DetachModel();
        _boundCard = e.NewValue as TweakCard;
        if (IsLoaded)
        {
            AttachModel();
        }

        RefreshCard();
    }

    private void AttachModel()
    {
        if (_attached)
        {
            return;
        }

        if (_boundCard is null)
        {
            _boundCard = Model;
        }

        if (_boundCard is null)
        {
            return;
        }

        _boundCard.PropertyChanged += OnModelPropertyChanged;
        _attached = true;
    }

    private void DetachModel()
    {
        if (!_attached || _boundCard is null)
        {
            return;
        }

        _boundCard.PropertyChanged -= OnModelPropertyChanged;
        _attached = false;
    }

    private void OnModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // RefreshCard already paints the right state immediately. Starting another colour
        // animation for the same value only added churn while tweaks were toggling.
        if (e.PropertyName is nameof(TweakCard.IsOn) or nameof(TweakCard.IsBusy) or nameof(TweakCard.IsLocked) or nameof(TweakCard.BoostText) or nameof(TweakCard.LockReason))
        {
            RefreshCard();
        }
    }

    private static System.Windows.Media.Effects.BlurEffect CreateLockBlur()
    {
        var blur = new System.Windows.Media.Effects.BlurEffect
        {
            Radius = 6,
            KernelType = System.Windows.Media.Effects.KernelType.Gaussian,
        };
        blur.Freeze();
        return blur;
    }

    private void RefreshCard()
    {
        if (Model is not { } card)
        {
            return;
        }

        Toggle.IsChecked = card.IsOn;
        Toggle.IsEnabled = !card.IsBusy && !card.IsLocked;
        AutomationProperties.SetName(Toggle, card.Title);

        if (card.IsLocked)
        {
            Root.Effect = LockBlur;
            Root.Opacity = 0.6;
            LockBadge.Visibility = Visibility.Visible;
            LockText.Text = card.LockReason;
            Cursor = Cursors.Arrow;
        }
        else
        {
            Root.Effect = null;
            Root.Opacity = 1;
            LockBadge.Visibility = Visibility.Collapsed;
            Cursor = Cursors.Hand;
        }

        BoostLabel.Text = card.BoostText;
        BoostLabel.Visibility = card.BoostVisibility;

        if (card.HasRisk)
        {
            RiskBadge.Visibility = Visibility.Visible;
            RiskIcon.Data = (Geometry)Application.Current.FindResource("IconLock");
            RiskLabel.Text = card.RiskLabel;
            if (card.IsRisky)
            {
                RiskIcon.Stroke = (Brush)Application.Current.FindResource("RiskBrush");
                RiskLabel.Foreground = (Brush)Application.Current.FindResource("RiskSoftBrush");
                RiskBadge.Background = (Brush)Application.Current.FindResource("RiskSurfaceBrush");
            }
            else
            {
                RiskIcon.Stroke = (Brush)Application.Current.FindResource("TextSecondaryBrush");
                RiskLabel.Foreground = (Brush)Application.Current.FindResource("TextSecondaryBrush");
                RiskBadge.Background = (Brush)Application.Current.FindResource("ChipBrush");
            }
        }
        else
        {
            RiskBadge.Visibility = Visibility.Collapsed;
        }

        AnimateSurface(false);
    }

    private void AnimateSurface(bool animate)
    {
        var isOn = Model?.IsOn == true;
        var background = isOn
            ? (_isHovered ? CardBgOnHover : CardBgOn)
            : (_isHovered ? CardBgHover : CardBg);
        var border = _isFocused
            ? CardBorderFocus
            : _isHovered
                ? CardBorderHover
                : isOn ? CardBorderOn : CardBorder;
        var icon = _isHovered || _isFocused || isOn ? IconActive : IconIdle;

        if (!animate)
        {
            // Clear any running hover or toggle animation first. Setting Color while a clock is
            // active does nothing, which could leave a recycled card with a stale colour.
            _cardBg.BeginAnimation(SolidColorBrush.ColorProperty, null);
            _cardBorder.BeginAnimation(SolidColorBrush.ColorProperty, null);
            _iconBrush.BeginAnimation(SolidColorBrush.ColorProperty, null);
            _cardBg.Color = background;
            _cardBorder.Color = border;
            _iconBrush.Color = icon;
            return;
        }

        var duration = TimeSpan.FromMilliseconds(110);
        var ease = Motion.Ease;
        _cardBg.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(background, duration) { EasingFunction = ease });
        _cardBorder.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(border, duration) { EasingFunction = ease });
        _iconBrush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(icon, duration) { EasingFunction = ease });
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
        if (Model?.IsLocked == true)
        {
            return;
        }

        if (e.ChangedButton == MouseButton.Left && !IsInsideToggle(e.OriginalSource as DependencyObject))
        {
            RaiseActivated();
        }
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (Model?.IsLocked == true || e.Key is not (Key.Enter or Key.Space) || IsInsideToggle(e.OriginalSource as DependencyObject))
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

    private void RaiseToggle()
    {
        if (Model is not { } card)
        {
            return;
        }

        Toggle.IsChecked = card.IsOn;
        if (card.IsBusy || card.IsLocked)
        {
            return;
        }

        ToggleRequested?.Invoke(this, EventArgs.Empty);
    }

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

        TipBorder.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, Motion.Quick) { EasingFunction = Motion.Ease });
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
