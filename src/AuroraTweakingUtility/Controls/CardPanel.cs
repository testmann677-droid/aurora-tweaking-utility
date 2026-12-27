using System.Windows;
using System.Windows.Controls;

namespace AuroraTweakingUtility.Controls;

/// <summary>
/// Arranges cards into equal columns that reflow with the available width.
/// </summary>
public sealed class CardPanel : Panel
{
    public static readonly DependencyProperty GapProperty = DependencyProperty.Register(
        nameof(Gap),
        typeof(double),
        typeof(CardPanel),
        new FrameworkPropertyMetadata(16d, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty MinCardWidthProperty = DependencyProperty.Register(
        nameof(MinCardWidth),
        typeof(double),
        typeof(CardPanel),
        new FrameworkPropertyMetadata(292d, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty MaxColumnsProperty = DependencyProperty.Register(
        nameof(MaxColumns),
        typeof(int),
        typeof(CardPanel),
        new FrameworkPropertyMetadata(4, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public double Gap
    {
        get => (double)GetValue(GapProperty);
        set => SetValue(GapProperty, value);
    }

    public double MinCardWidth
    {
        get => (double)GetValue(MinCardWidthProperty);
        set => SetValue(MinCardWidthProperty, value);
    }

    public int MaxColumns
    {
        get => (int)GetValue(MaxColumnsProperty);
        set => SetValue(MaxColumnsProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var count = InternalChildren.Count;
        if (count == 0)
        {
            return new Size(0, 0);
        }

        var width = double.IsInfinity(availableSize.Width) ? 960 : availableSize.Width;
        var columns = ColumnCount(width);
        var cardWidth = Math.Max(0, (width - Gap * (columns - 1)) / columns);

        double total = 0;
        double rowHeight = 0;
        for (var i = 0; i < count; i++)
        {
            var child = InternalChildren[i];
            child.Measure(new Size(cardWidth, double.PositiveInfinity));

            if (i % columns == 0)
            {
                if (i > 0)
                {
                    total += rowHeight + Gap;
                }
                rowHeight = 0;
            }

            rowHeight = Math.Max(rowHeight, child.DesiredSize.Height);
        }

        total += rowHeight;
        return new Size(width, total);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var count = InternalChildren.Count;
        if (count == 0)
        {
            return finalSize;
        }

        var columns = ColumnCount(finalSize.Width);
        var cardWidth = Math.Max(0, (finalSize.Width - Gap * (columns - 1)) / columns);

        double y = 0;
        var index = 0;
        while (index < count)
        {
            var end = Math.Min(index + columns, count);
            double rowHeight = 0;
            for (var i = index; i < end; i++)
            {
                rowHeight = Math.Max(rowHeight, InternalChildren[i].DesiredSize.Height);
            }

            for (var i = index; i < end; i++)
            {
                var x = (i - index) * (cardWidth + Gap);
                InternalChildren[i].Arrange(new Rect(x, y, cardWidth, rowHeight));
            }

            y += rowHeight + Gap;
            index = end;
        }

        return finalSize;
    }

    private int ColumnCount(double width)
    {
        var columns = (int)Math.Floor((width + Gap) / (Math.Max(120, MinCardWidth) + Gap));
        return Math.Clamp(columns, 1, Math.Max(1, MaxColumns));
    }
}
