using System.Windows;
using System.Windows.Media;

namespace AuroraTweakingUtility.Controls;

public sealed class ImpactBars : FrameworkElement
{
    private static readonly double[] BarHeights = { 6, 10, 14 };

    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value),
        typeof(int),
        typeof(ImpactBars),
        new FrameworkPropertyMetadata(2, FrameworkPropertyMetadataOptions.AffectsRender));

    public int Value
    {
        get => (int)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize) => new(18, 16);

    protected override void OnRender(DrawingContext drawingContext)
    {
        var fill = TryFindResource("ImpactBrush") as Brush ?? Brushes.Goldenrod;
        var track = TryFindResource("ImpactTrackBrush") as Brush ?? Brushes.DimGray;
        var level = Math.Clamp(Value, 1, 3);

        for (var i = 0; i < BarHeights.Length; i++)
        {
            var height = BarHeights[i];
            var rect = new Rect(i * 6, 16 - height, 4, height);
            drawingContext.DrawRoundedRectangle(i < level ? fill : track, null, rect, 2, 2);
        }
    }
}
