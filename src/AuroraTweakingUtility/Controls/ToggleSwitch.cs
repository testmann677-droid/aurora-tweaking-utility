using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using AuroraTweakingUtility.Services;

namespace AuroraTweakingUtility.Controls;

public sealed class ToggleSwitch : ToggleButton
{
    private static readonly Color OffColor = Color.FromRgb(0x2E, 0x2E, 0x2E);
    private static readonly Color OffHoverColor = Color.FromRgb(0x3A, 0x3A, 0x3A);
    private static readonly Color OnColor = Color.FromRgb(0xF2, 0xF2, 0xF2);
    private static readonly Color OnHoverColor = Color.FromRgb(0xFF, 0xFF, 0xFF);
    private static readonly Color KnobOffColor = Color.FromRgb(0xF5, 0xF5, 0xF5);
    private static readonly Color KnobOnColor = Color.FromRgb(0x0E, 0x0E, 0x0E);

    private Border? _track;
    private Border? _knob;
    private TranslateTransform? _knobTransform;
    private SolidColorBrush? _trackBrush;
    private SolidColorBrush? _knobBrush;

    public ToggleSwitch()
    {
        Checked += (_, _) => ApplyState(true);
        Unchecked += (_, _) => ApplyState(true);
    }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();

        _track = GetTemplateChild("Track") as Border;
        _knob = GetTemplateChild("Knob") as Border;
        _knobTransform = _knob?.RenderTransform as TranslateTransform;

        if (_track is not null)
        {
            _trackBrush = new SolidColorBrush(OffColor);
            _track.Background = _trackBrush;
        }

        if (_knob is not null)
        {
            _knobBrush = new SolidColorBrush(KnobOffColor);
            _knob.Background = _knobBrush;
        }

        ApplyState(false);
    }

    protected override void OnMouseEnter(MouseEventArgs e)
    {
        base.OnMouseEnter(e);
        ApplyState(true);
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        ApplyState(true);
    }

    private void ApplyState(bool animate)
    {
        if (_trackBrush is null || _knobBrush is null || _knobTransform is null)
        {
            return;
        }

        var isOn = IsChecked == true;
        var isHover = IsMouseOver;

        var trackColor = isOn
            ? (isHover ? OnHoverColor : OnColor)
            : (isHover ? OffHoverColor : OffColor);
        var knobColor = isOn ? KnobOnColor : KnobOffColor;
        var offset = isOn ? 18d : 0d;

        if (!animate)
        {
            _trackBrush.Color = trackColor;
            _knobBrush.Color = knobColor;
            _knobTransform.X = offset;
            return;
        }

        var ease = Motion.Ease;

        // The knob glides across on a clean ease-out; the colours follow just behind it.
        _knobTransform.BeginAnimation(
            TranslateTransform.XProperty,
            new DoubleAnimation(offset, Motion.Normal) { EasingFunction = ease });
        _trackBrush.BeginAnimation(
            SolidColorBrush.ColorProperty,
            new ColorAnimation(trackColor, Motion.Quick) { EasingFunction = ease });
        _knobBrush.BeginAnimation(
            SolidColorBrush.ColorProperty,
            new ColorAnimation(knobColor, Motion.Quick) { EasingFunction = ease });
    }
}
