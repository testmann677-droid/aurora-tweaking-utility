using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using AuroraTweakingUtility.Models;

namespace AuroraTweakingUtility.Views;

public partial class TweakDetailOverlay : UserControl
{
    private bool _closing;
    private IInputElement? _previousFocus;

    public event Action<string>? Applied;

    public TweakDetailOverlay()
    {
        InitializeComponent();
        SizeChanged += (_, _) => FitDialog();
    }

    public bool IsOpen => Visibility == Visibility.Visible && !_closing;

    public void Open(TweakCard card)
    {
        _closing = false;

        DetailIcon.Data = card.IconGeometry;
        TitleText.Text = card.Title;
        MetaText.Text = $"{card.ImpactLabel} · {(card.IsRisky ? "Risky" : "Safe and reversible")}";
        SummaryText.Text = card.Summary;
        DoesText.Text = card.WhatItDoes;
        GoodForText.Text = card.GoodFor;
        KeepOffText.Text = card.KeepOff;

        if (card.IsRisky)
        {
            RiskBanner.Visibility = Visibility.Visible;
            RiskBannerText.Text = card.RiskNote ?? "This tweak changes Windows behavior. Read the details before you apply it.";
        }
        else
        {
            RiskBanner.Visibility = Visibility.Collapsed;
        }

        PresetsSection.Visibility = card.Presets.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        PresetsList.ItemsSource = card.Presets;

        _previousFocus = Keyboard.FocusedElement;
        FitDialog();
        ResetBaseValues();
        Visibility = Visibility.Visible;
        ApplyButton.Focus();

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        Scrim.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(160)) { EasingFunction = ease });
        Dialog.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease });
        DialogScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease });
        DialogScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease });
        DialogTranslate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease });
    }

    public void Close()
    {
        if (_closing || Visibility != Visibility.Visible)
        {
            return;
        }

        _closing = true;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var duration = TimeSpan.FromMilliseconds(140);

        var fade = new DoubleAnimation(0, duration) { EasingFunction = ease };
        fade.Completed += (_, _) =>
        {
            if (!_closing)
            {
                return;
            }
            Visibility = Visibility.Collapsed;
            _closing = false;
            if (_previousFocus is UIElement previous)
            {
                previous.Focus();
            }
            _previousFocus = null;
        };

        Dialog.BeginAnimation(OpacityProperty, fade);
        Scrim.BeginAnimation(OpacityProperty, new DoubleAnimation(0, duration) { EasingFunction = ease });
        DialogTranslate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(8, duration) { EasingFunction = ease });
        DialogScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.98, duration) { EasingFunction = ease });
        DialogScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.98, duration) { EasingFunction = ease });
    }

    private void ResetBaseValues()
    {
        Scrim.BeginAnimation(OpacityProperty, null);
        Scrim.Opacity = 0;

        Dialog.BeginAnimation(OpacityProperty, null);
        Dialog.Opacity = 0;

        DialogScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        DialogScale.ScaleX = 0.97;
        DialogScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        DialogScale.ScaleY = 0.97;

        DialogTranslate.BeginAnimation(TranslateTransform.YProperty, null);
        DialogTranslate.Y = 14;
    }

    private void FitDialog()
    {
        if (ActualHeight <= 0)
        {
            return;
        }

        Dialog.MaxHeight = Math.Max(360, Math.Min(670, ActualHeight - 72));
    }

    private void OnScrimMouseDown(object sender, MouseButtonEventArgs e) => Close();

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    private void OnApplyClick(object sender, RoutedEventArgs e)
    {
        Close();
        Applied?.Invoke("Preview build — no system changes were made.");
    }
}
