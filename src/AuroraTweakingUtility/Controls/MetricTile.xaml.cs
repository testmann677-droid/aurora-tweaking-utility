using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using AuroraTweakingUtility.Services;

namespace AuroraTweakingUtility.Controls;

public partial class MetricTile : UserControl
{
    private readonly NumberRoll _number;
    private bool _showBar = true;
    private bool _hasValue;
    private double _barValue;
    private Func<double, (string Value, string Unit)> _format =
        value => (value.ToString("0", CultureInfo.InvariantCulture), "%");

    public MetricTile()
    {
        InitializeComponent();
        _number = new NumberRoll(ApplyValue);
    }

    public void Configure(string label, string iconKey, bool showBar = true)
    {
        LabelText.Text = label;
        _showBar = showBar;
        BarTrack.Visibility = showBar ? Visibility.Visible : Visibility.Collapsed;
        IconPath.Data = (Geometry)Application.Current.FindResource(iconKey);
    }

    /// <summary>Shows a numeric reading (for example CPU %) and glides smoothly to the new value.</summary>
    public void UpdateValue(double value, string numberFormat, string unit, string caption, double? percent = null)
    {
        _format = shown => (Math.Max(0, shown).ToString(numberFormat, CultureInfo.InvariantCulture), unit);
        CaptionText.Text = caption;
        ApplyValue(_number.Value);
        AnimateNumber(value);
        AnimateBar(percent);
    }

    /// <summary>Shows a network rate in Kbps and glides smoothly to the new value, changing unit as needed.</summary>
    public void UpdateRate(double kbps, string caption)
    {
        _format = shown => MetricsFormat.Rate(Math.Max(0, shown));
        CaptionText.Text = caption;
        ApplyValue(_number.Value);
        AnimateNumber(kbps);
    }

    private void AnimateNumber(double target)
    {
        var first = !_hasValue;
        _hasValue = true;
        _number.To(target, first ? TimeSpan.FromMilliseconds(700) : TimeSpan.FromMilliseconds(560));
    }

    private void ApplyValue(double shown)
    {
        var (value, unit) = _format(shown);
        ValueText.Text = value;
        UnitText.Text = unit;
    }

    private void AnimateBar(double? percent)
    {
        if (!_showBar || percent is not double target)
        {
            return;
        }

        var next = Math.Clamp(target / 100.0, 0, 1);
        var animation = new DoubleAnimation(_barValue, next, TimeSpan.FromMilliseconds(600))
        {
            EasingFunction = Motion.Ease,
        };
        _barValue = next;
        BarScale.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
    }
}
