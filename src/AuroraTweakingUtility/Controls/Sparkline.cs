using System.Windows;
using System.Windows.Media;

namespace AuroraTweakingUtility.Controls;

/// <summary>
/// Slim scrolling line graph used on the metric tiles and the performance chart.
/// Monochrome: one line colour, one optional solid low-alpha fill and quiet grid lines.
/// </summary>
public sealed class Sparkline : FrameworkElement
{
    public static readonly DependencyProperty ValuesProperty = DependencyProperty.Register(
        nameof(Values), typeof(IEnumerable<double>), typeof(Sparkline),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        nameof(Stroke), typeof(Brush), typeof(Sparkline),
        new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(
        nameof(Fill), typeof(Brush), typeof(Sparkline),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Fixed y-axis maximum. Zero means auto-scale to the largest value.</summary>
    public static readonly DependencyProperty MaximumProperty = DependencyProperty.Register(
        nameof(Maximum), typeof(double), typeof(Sparkline),
        new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CapacityProperty = DependencyProperty.Register(
        nameof(Capacity), typeof(int), typeof(Sparkline),
        new FrameworkPropertyMetadata(60, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ShowGridProperty = DependencyProperty.Register(
        nameof(ShowGrid), typeof(bool), typeof(Sparkline),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ShowDotProperty = DependencyProperty.Register(
        nameof(ShowDot), typeof(bool), typeof(Sparkline),
        new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty StrokeThicknessProperty = DependencyProperty.Register(
        nameof(StrokeThickness), typeof(double), typeof(Sparkline),
        new FrameworkPropertyMetadata(1.7, FrameworkPropertyMetadataOptions.AffectsRender));

    private static readonly Brush GridBrush = CreateFrozen(Color.FromRgb(0x23, 0x23, 0x23));

    public IEnumerable<double>? Values
    {
        get => (IEnumerable<double>?)GetValue(ValuesProperty);
        set => SetValue(ValuesProperty, value);
    }

    public Brush Stroke
    {
        get => (Brush)GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    public Brush? Fill
    {
        get => (Brush?)GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    public double Maximum
    {
        get => (double)GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    public int Capacity
    {
        get => (int)GetValue(CapacityProperty);
        set => SetValue(CapacityProperty, value);
    }

    public bool ShowGrid
    {
        get => (bool)GetValue(ShowGridProperty);
        set => SetValue(ShowGridProperty, value);
    }

    public bool ShowDot
    {
        get => (bool)GetValue(ShowDotProperty);
        set => SetValue(ShowDotProperty, value);
    }

    public double StrokeThickness
    {
        get => (double)GetValue(StrokeThicknessProperty);
        set => SetValue(StrokeThicknessProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsInfinity(availableSize.Width) ? 160 : availableSize.Width;
        var height = double.IsInfinity(availableSize.Height) ? 40 : availableSize.Height;
        return new Size(Math.Max(0, width), Math.Max(0, height));
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        var width = ActualWidth;
        var height = ActualHeight;
        if (width <= 2 || height <= 2)
        {
            return;
        }

        if (ShowGrid)
        {
            var gridPen = new Pen(GridBrush, 1);
            gridPen.Freeze();
            dc.DrawLine(gridPen, new Point(0, 0.5), new Point(width, 0.5));
            dc.DrawLine(gridPen, new Point(0, height / 2), new Point(width, height / 2));
            dc.DrawLine(gridPen, new Point(0, height - 0.5), new Point(width, height - 0.5));
        }

        var values = Values?.ToList();
        if (values is null || values.Count < 2)
        {
            return;
        }

        var capacity = Math.Max(2, Capacity);
        var max = Maximum;
        if (max <= 0)
        {
            max = Math.Max(1, values.Max());
            max *= 1.15;
        }

        var stroke = Stroke ?? Brushes.White;
        var pen = new Pen(stroke, StrokeThickness)
        {
            LineJoin = PenLineJoin.Round,
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
        };
        pen.Freeze();

        var start = Math.Max(0, capacity - values.Count);
        var stepX = width / (capacity - 1);
        var bottom = height - 1.0;
        var usable = height - 3.0;

        Point? lastPoint = null;
        var line = new StreamGeometry();
        using (var ctx = line.Open())
        {
            for (var i = 0; i < values.Count; i++)
            {
                var value = Math.Clamp(values[i], 0, max);
                var x = (start + i) * stepX;
                var y = bottom - value / max * usable;
                var point = new Point(x, y);
                if (i == 0)
                {
                    ctx.BeginFigure(point, isFilled: false, isClosed: false);
                }
                else
                {
                    ctx.LineTo(point, isStroked: true, isSmoothJoin: false);
                }

                lastPoint = point;
            }
        }
        line.Freeze();

        if (Fill is not null)
        {
            var area = new StreamGeometry();
            using (var ctx = area.Open())
            {
                ctx.BeginFigure(new Point(start * stepX, bottom), isFilled: true, isClosed: true);
                for (var i = 0; i < values.Count; i++)
                {
                    var value = Math.Clamp(values[i], 0, max);
                    var x = (start + i) * stepX;
                    var y = bottom - value / max * usable;
                    ctx.LineTo(new Point(x, y), isStroked: false, isSmoothJoin: false);
                }

                ctx.LineTo(new Point(width, bottom), isStroked: false, isSmoothJoin: false);
            }
            area.Freeze();
            dc.DrawGeometry(Fill, null, area);
        }

        dc.DrawGeometry(null, pen, line);

        if (ShowDot && lastPoint is Point dot)
        {
            dc.DrawEllipse(stroke, null, new Point(Math.Min(dot.X, width - 2.5), dot.Y), 2.5, 2.5);
        }
    }

    private static Brush CreateFrozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
