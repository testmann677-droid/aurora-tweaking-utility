using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace AuroraBranding;

public enum AuroraMarkMode
{
    /// <summary>Rounded tile with the bold "A" only.</summary>
    Icon,

    /// <summary>Tile on the left, AURORA over TWEAKS on the right (used in the app sidebar).</summary>
    Horizontal,

    /// <summary>Tile on top, AURORA over TWEAKS below (used on the setup welcome page).</summary>
    Stacked,
}

/// <summary>
/// Vector brand mark. It draws the exact artwork of the design files:
/// a rounded graphite tile with two diagonal bands, a thin inner rim and a bold
/// slanted "A", plus the wordmark lockups. Everything is vector, so the mark stays
/// sharp at any size and never depends on the window background colour.
/// </summary>
public sealed class AuroraMark : FrameworkElement
{
    // Artwork colours: neutral greys only.
    private static readonly Brush BadgeBrush = Frozen(0x17);
    private static readonly Brush BandTopBrush = Frozen(0x1D);
    private static readonly Brush BandBottomBrush = Frozen(0x14);
    private static readonly Brush WordmarkTopBrush = Frozen(0xF4);
    private static readonly Brush WordmarkBottomBrush = Frozen(0x92);

    private static readonly Pen BandLinePen = FrozenPen(0x29, 2);
    private static readonly Pen InnerRimPen = FrozenPen(0x38, 2);
    private static readonly Pen WordmarkTopPen = FrozenPen(0xF4, 2);
    private static readonly Pen WordmarkBottomPen = FrozenPen(0x92, 2);

    private static readonly FontFamily WordmarkFont = new("Arial Black, Arial");

    private static readonly Geometry BandTopGeometry = Polygon(
        0, 0, 256, 0, 256, 82, 0, 174);
    private static readonly Geometry BandBottomGeometry = Polygon(
        256, 128, 256, 256, 0, 256);
    private static readonly Geometry LetterGeometry = Polygon(
        112, 43, 144, 43, 207, 202, 160, 202, 145, 166, 111, 166, 96, 202, 49, 202);
    private static readonly Geometry CounterGeometry = Polygon(
        128, 99, 143, 143, 113, 143);
    private static readonly Geometry NotchGeometry = Polygon(
        108, 153, 148, 153, 148, 166, 108, 166);

    // Horizontal lockup: viewBox 820 x 256.
    private static readonly Lazy<Geometry> HorizontalTop = new(() => BuildWordGeometry("AURORA", 108, -5));
    private static readonly Lazy<Geometry> HorizontalBottom = new(() => BuildWordGeometry("TWEAKS", 91, 0));

    // Stacked lockup: viewBox 256 x 430. Text is stretched to 250 units wide.
    private const double StackedTextWidth = 250;
    private static readonly Lazy<(Geometry Geometry, double Width)> StackedTop = new(() => BuildWordGeometryMeasured("AURORA", 55, 0));
    private static readonly Lazy<(Geometry Geometry, double Width)> StackedBottom = new(() => BuildWordGeometryMeasured("TWEAKS", 52, 0));

    public static readonly DependencyProperty ModeProperty = DependencyProperty.Register(
        nameof(Mode),
        typeof(AuroraMarkMode),
        typeof(AuroraMark),
        new FrameworkPropertyMetadata(
            AuroraMarkMode.Icon,
            FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public AuroraMarkMode Mode
    {
        get => (AuroraMarkMode)GetValue(ModeProperty);
        set => SetValue(ModeProperty, value);
    }

    private static (double Width, double Height) ViewBox(AuroraMarkMode mode) => mode switch
    {
        AuroraMarkMode.Horizontal => (820, 256),
        AuroraMarkMode.Stacked => (256, 430),
        _ => (256, 256),
    };

    protected override Size MeasureOverride(Size availableSize)
    {
        var (viewWidth, viewHeight) = ViewBox(Mode);
        double width;

        if (!double.IsNaN(Width) && Width > 0)
        {
            width = Width;
        }
        else if (!double.IsNaN(Height) && Height > 0)
        {
            width = Height * viewWidth / viewHeight;
        }
        else if (!double.IsInfinity(availableSize.Width) && availableSize.Width > 0)
        {
            width = availableSize.Width;
        }
        else if (!double.IsInfinity(availableSize.Height) && availableSize.Height > 0)
        {
            width = availableSize.Height * viewWidth / viewHeight;
        }
        else
        {
            width = Mode == AuroraMarkMode.Icon ? 32 : Mode == AuroraMarkMode.Horizontal ? 180 : 120;
        }

        var height = width * viewHeight / viewWidth;
        if (!double.IsInfinity(availableSize.Height) && availableSize.Height > 0 && height > availableSize.Height)
        {
            height = availableSize.Height;
            width = height * viewWidth / viewHeight;
        }

        return new Size(width, height);
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (ActualWidth <= 0 || ActualHeight <= 0)
        {
            return;
        }

        var (viewWidth, viewHeight) = ViewBox(Mode);
        var scale = Math.Min(ActualWidth / viewWidth, ActualHeight / viewHeight);
        if (scale <= 0)
        {
            return;
        }

        dc.PushTransform(new ScaleTransform(scale, scale));

        switch (Mode)
        {
            case AuroraMarkMode.Horizontal:
                DrawIcon(dc);
                DrawHorizontalWordmark(dc);
                break;
            case AuroraMarkMode.Stacked:
                DrawIcon(dc);
                DrawStackedWordmark(dc);
                break;
            default:
                DrawIcon(dc);
                break;
        }

        dc.Pop();
    }

    private static void DrawIcon(DrawingContext dc)
    {
        dc.PushClip(new RectangleGeometry(new Rect(0, 0, 256, 256), 56, 56));
        dc.DrawRectangle(BadgeBrush, null, new Rect(0, 0, 256, 256));
        dc.DrawGeometry(BandTopBrush, null, BandTopGeometry);
        dc.DrawGeometry(BandBottomBrush, null, BandBottomGeometry);
        dc.DrawLine(BandLinePen, new Point(0, 174), new Point(256, 82));
        dc.DrawRoundedRectangle(null, InnerRimPen, new Rect(7, 7, 242, 242), 51, 51);
        dc.DrawGeometry(WordmarkTopBrush, null, LetterGeometry);
        dc.DrawGeometry(BadgeBrush, null, CounterGeometry);
        dc.DrawGeometry(WordmarkTopBrush, null, NotchGeometry);
        dc.Pop();
    }

    private static void DrawHorizontalWordmark(DrawingContext dc)
    {
        dc.PushTransform(new TranslateTransform(274, 112));
        dc.DrawGeometry(WordmarkTopBrush, WordmarkTopPen, HorizontalTop.Value);
        dc.Pop();

        dc.PushTransform(new TranslateTransform(276, 225));
        dc.DrawGeometry(WordmarkBottomBrush, WordmarkBottomPen, HorizontalBottom.Value);
        dc.Pop();
    }

    private static void DrawStackedWordmark(DrawingContext dc)
    {
        DrawStretchedWord(dc, StackedTop.Value, 335, WordmarkTopBrush);
        DrawStretchedWord(dc, StackedBottom.Value, 405, WordmarkBottomBrush);
    }

    private static void DrawStretchedWord(DrawingContext dc, (Geometry Geometry, double Width) word, double baselineY, Brush fill)
    {
        var xScale = word.Width > 0 ? StackedTextWidth / word.Width : 1;
        var matrix = Matrix.Identity;
        matrix.Scale(xScale, 1);
        matrix.Translate(128 - StackedTextWidth / 2, baselineY);
        dc.PushTransform(new MatrixTransform(matrix));
        dc.DrawGeometry(fill, null, word.Geometry);
        dc.Pop();
    }

    /// <summary>Builds one glyph outline per character so letter spacing matches the design.</summary>
    private static (Geometry Geometry, double Width) BuildWordGeometryMeasured(string text, double fontSize, double letterSpacing)
    {
        var typeface = new Typeface(WordmarkFont, FontStyles.Normal, FontWeights.Black, FontStretches.Normal);
        var group = new GeometryGroup { FillRule = FillRule.Nonzero };
        var penX = 0.0;

        foreach (var character in text)
        {
            var formatted = new FormattedText(
                character.ToString(),
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                typeface,
                fontSize,
                Brushes.White,
                null,
                TextFormattingMode.Ideal,
                1.0);

            group.Children.Add(formatted.BuildGeometry(new Point(penX, -formatted.Baseline)));
            penX += formatted.WidthIncludingTrailingWhitespace + letterSpacing;
        }

        group.Freeze();
        return (group, penX - letterSpacing);
    }

    private static Geometry BuildWordGeometry(string text, double fontSize, double letterSpacing) =>
        BuildWordGeometryMeasured(text, fontSize, letterSpacing).Geometry;

    private static Geometry Polygon(params double[] points)
    {
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.BeginFigure(new Point(points[0], points[1]), isFilled: true, isClosed: true);
            for (var i = 2; i + 1 < points.Length; i += 2)
            {
                context.LineTo(new Point(points[i], points[i + 1]), isStroked: false, isSmoothJoin: false);
            }
        }

        geometry.Freeze();
        return geometry;
    }

    private static Brush Frozen(byte level)
    {
        var brush = new SolidColorBrush(Color.FromRgb(level, level, level));
        brush.Freeze();
        return brush;
    }

    private static Pen FrozenPen(byte level, double thickness)
    {
        var pen = new Pen(Frozen(level), thickness)
        {
            LineJoin = PenLineJoin.Miter,
            MiterLimit = 4,
        };
        pen.Freeze();
        return pen;
    }
}
