using System.Windows;
using System.Windows.Media.Animation;

namespace AuroraTweakingUtility.Services;

/// <summary>
/// Tweens one number on the shared easing curve so a changing reading glides to
/// its new value instead of jumping. The owner formats the value in its callback.
/// </summary>
public sealed class NumberRoll : Animatable
{
    private static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value),
        typeof(double),
        typeof(NumberRoll),
        new PropertyMetadata(0d, OnValueChanged));

    private readonly Action<double> _apply;

    public NumberRoll(Action<double> apply)
    {
        _apply = apply;
    }

    /// <summary>The value currently on screen, including a tween that is still running.</summary>
    public double Value => (double)GetValue(ValueProperty);

    /// <summary>Glides from the displayed value to <paramref name="to"/>.</summary>
    public void To(double to, TimeSpan? duration = null)
    {
        var current = Value;

        if (duration is not TimeSpan time || time <= TimeSpan.Zero)
        {
            BeginAnimation(ValueProperty, null);
            SetValue(ValueProperty, to);
            return;
        }

        BeginAnimation(
            ValueProperty,
            new DoubleAnimation(current, to, time) { EasingFunction = Motion.Ease });
    }

    protected override Freezable CreateInstanceCore() => new NumberRoll(_ => { });

    private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((NumberRoll)d)._apply((double)e.NewValue);
}
