using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using AuroraTweakingUtility.Models;
using AuroraTweakingUtility.Services;

namespace AuroraTweakingUtility.Views;

public partial class TweakDetailOverlay : UserControl
{
    private readonly List<RadioButton> _presetRadios = new();
    private bool _closing;
    private IInputElement? _previousFocus;
    private TweakCard? _card;

    public event Action<TweakCard, int?>? ApplyRequested;

    public TweakDetailOverlay()
    {
        InitializeComponent();
        SizeChanged += (_, _) => FitDialog();
    }

    public bool IsOpen => Visibility == Visibility.Visible && !_closing;

    public void Open(TweakCard card)
    {
        _closing = false;
        _card = card;

        DetailIcon.Data = card.IconGeometry;
        TitleText.Text = card.Title;
        MetaText.Text = card.MetaText;
        SummaryText.Text = card.Summary;
        DoesText.Text = card.Details;

        ConditionSection.Visibility = string.IsNullOrWhiteSpace(card.ConditionNote) ? Visibility.Collapsed : Visibility.Visible;
        ConditionText.Text = card.ConditionNote ?? string.Empty;

        if (card.HasRisk)
        {
            RiskBanner.Visibility = Visibility.Visible;
            RiskBannerTitle.Text = card.IsRisky ? "What it breaks" : "Keep in mind";
            RiskBannerText.Text = card.RiskNote ?? "This changes Windows behavior. You can undo it from the same switch.";
            if (card.IsRisky)
            {
                RiskBanner.Background = (Brush)FindResource("RiskSurfaceBrush");
                RiskBanner.BorderBrush = (Brush)FindResource("RiskBorderBrush");
                RiskBannerIcon.Stroke = (Brush)FindResource("RiskBrush");
                RiskBannerText.Foreground = (Brush)FindResource("RiskSoftBrush");
                RiskBannerTitle.Foreground = (Brush)FindResource("RiskSoftBrush");
            }
            else
            {
                RiskBanner.Background = new SolidColorBrush(Color.FromRgb(0x1B, 0x1B, 0x1B));
                RiskBanner.BorderBrush = (Brush)FindResource("CardBorderBrush");
                RiskBannerIcon.Stroke = (Brush)FindResource("TextSecondaryBrush");
                RiskBannerText.Foreground = (Brush)FindResource("TextSecondaryBrush");
                RiskBannerTitle.Foreground = (Brush)FindResource("TextBrush");
            }
        }
        else
        {
            RiskBanner.Visibility = Visibility.Collapsed;
        }

        BuildPresets(card);
        ApplyButtonText.Text = card.ApplyLabel;
        AutomationProperties.SetName(ApplyButton, card.ApplyLabel);

        _previousFocus = Keyboard.FocusedElement;
        FitDialog();
        ResetBaseValues();
        Visibility = Visibility.Visible;
        ApplyButton.Focus();

        var ease = Motion.Ease;
        Scrim.BeginAnimation(OpacityProperty, new DoubleAnimation(1, Motion.Quick) { EasingFunction = ease });
        Dialog.BeginAnimation(OpacityProperty, new DoubleAnimation(1, Motion.Quick) { EasingFunction = ease });
        DialogScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1, Motion.Normal) { EasingFunction = ease });
        DialogScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1, Motion.Normal) { EasingFunction = ease });
        DialogTranslate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, Motion.Normal) { EasingFunction = ease });
    }

    public void Close()
    {
        if (_closing || Visibility != Visibility.Visible)
        {
            return;
        }

        _closing = true;
        var ease = Motion.Ease;
        var duration = Motion.Quick;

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

    private void BuildPresets(TweakCard card)
    {
        _presetRadios.Clear();
        PresetsList.Children.Clear();
        PresetsSection.Visibility = card.Presets.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (card.Presets.Count == 0)
        {
            return;
        }

        var selected = card.IsOn ? Math.Clamp(card.SelectedPresetIndex, 0, card.Presets.Count - 1) : 0;
        if (!card.IsOn)
        {
            for (var i = 0; i < card.Presets.Count; i++)
            {
                if (card.Presets[i].IsRecommended)
                {
                    selected = i;
                    break;
                }
            }
        }

        for (var i = 0; i < card.Presets.Count; i++)
        {
            var index = i;
            var preset = card.Presets[i];
            var stack = new StackPanel();
            var line = new StackPanel { Orientation = Orientation.Horizontal };
            line.Children.Add(new TextBlock
            {
                Text = preset.Label,
                FontSize = 13.5,
                Foreground = (Brush)FindResource("TextBrush"),
                VerticalAlignment = VerticalAlignment.Center,
            });
            if (preset.HasBadge)
            {
                line.Children.Add(new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(0x25, 0x25, 0x25)),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(7, 3, 7, 3),
                    Margin = new Thickness(10, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock
                    {
                        Text = preset.Badge,
                        FontSize = 12,
                        FontWeight = FontWeights.Medium,
                        Foreground = new SolidColorBrush(Color.FromRgb(0xD6, 0xD6, 0xD6)),
                    },
                });
            }
            stack.Children.Add(line);
            if (!string.IsNullOrWhiteSpace(preset.Hint))
            {
                stack.Children.Add(new TextBlock
                {
                    Text = preset.Hint,
                    FontSize = 12,
                    Foreground = (Brush)FindResource("TextSecondaryBrush"),
                    TextWrapping = TextWrapping.Wrap,
                    LineHeight = 16,
                    Margin = new Thickness(0, 3, 0, 0),
                });
            }

            var radio = new RadioButton
            {
                Style = (Style)FindResource("PresetRadioStyle"),
                GroupName = "DetailPresets",
                Margin = new Thickness(0, 0, 0, 2),
                Content = stack,
                IsChecked = index == selected,
            };
            AutomationProperties.SetName(radio, preset.Label);
            _presetRadios.Add(radio);
            PresetsList.Children.Add(radio);
        }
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

        Dialog.MaxHeight = Math.Max(360, Math.Min(680, ActualHeight - 72));
    }

    private void OnScrimMouseDown(object sender, MouseButtonEventArgs e) => Close();

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    private void OnApplyClick(object sender, RoutedEventArgs e)
    {
        if (_card is not { } card)
        {
            return;
        }

        int? presetIndex = null;
        if (card.Presets.Count > 0)
        {
            var checkedIndex = _presetRadios.FindIndex(r => r.IsChecked == true);
            presetIndex = checkedIndex >= 0 ? checkedIndex : 0;
        }

        Close();
        ApplyRequested?.Invoke(card, presetIndex);
    }
}
