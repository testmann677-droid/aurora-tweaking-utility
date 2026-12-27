using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace AuroraTweakingUtility.Services;

/// <summary>
/// One motion language for the whole app: a single easing curve (cubic ease-out)
/// and a small set of durations. Every fade and slide goes through here.
/// </summary>
public static class Motion
{
    public static readonly TimeSpan Quick = TimeSpan.FromMilliseconds(150);
    public static readonly TimeSpan Normal = TimeSpan.FromMilliseconds(220);
    public static readonly TimeSpan Slow = TimeSpan.FromMilliseconds(300);

    public static IEasingFunction Ease => new CubicEase { EasingMode = EasingMode.EaseOut };

    /// <summary>Fades an element in while it slides up by a few pixels.</summary>
    public static void FadeSlideIn(FrameworkElement element, int delayMs = 0, double fromY = 12, double durationMs = 280)
    {
        var translate = element.RenderTransform as TranslateTransform;
        if (translate is null || translate.IsFrozen)
        {
            translate = new TranslateTransform();
            element.RenderTransform = translate;
        }

        element.BeginAnimation(UIElement.OpacityProperty, null);
        translate.BeginAnimation(TranslateTransform.YProperty, null);
        element.Opacity = 0;
        translate.Y = fromY;

        var delay = TimeSpan.FromMilliseconds(delayMs);
        var duration = TimeSpan.FromMilliseconds(durationMs);
        var ease = Ease;

        element.BeginAnimation(
            UIElement.OpacityProperty,
            new DoubleAnimation(0, 1, duration) { BeginTime = delay, EasingFunction = ease });
        translate.BeginAnimation(
            TranslateTransform.YProperty,
            new DoubleAnimation(fromY, 0, duration) { BeginTime = delay, EasingFunction = ease });
    }

    /// <summary>Slides any element from an offset to its rest position.</summary>
    public static void SlideY(UIElement element, double fromY, double toY, double durationMs = 280, int delayMs = 0)
    {
        var duration = TimeSpan.FromMilliseconds(durationMs);
        var animation = new DoubleAnimation(fromY, toY, duration)
        {
            BeginTime = TimeSpan.FromMilliseconds(delayMs),
            EasingFunction = Ease,
        };
        element.BeginAnimation(TranslateTransform.YProperty, null);
        if (element.RenderTransform is TranslateTransform translate)
        {
            translate.BeginAnimation(TranslateTransform.YProperty, animation);
        }
    }

    public static DoubleAnimation Fade(double to, TimeSpan duration, int delayMs = 0) =>
        new(to, duration)
        {
            BeginTime = TimeSpan.FromMilliseconds(delayMs),
            EasingFunction = Ease,
        };
}
