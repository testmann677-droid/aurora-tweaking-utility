using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using AuroraTweakingUtility.Services;

namespace AuroraTweakingUtility.Controls;

public partial class MetricTile : UserControl
{
    private bool _showBar = true;
    private double _barValue;

    public MetricTile()
    {
        InitializeComponent();
    }

    public void Configure(string label, string iconKey, bool showBar = true)
    {
        LabelText.Text = label;
        _showBar = showBar;
        BarTrack.Visibility = showBar ? Visibility.Visible : Visibility.Collapsed;
        IconPath.Data = (Geometry)Application.Current.FindResource(iconKey);
    }

    /// <summary>Writes one live sample and animates the usage bar with the shared easing curve.</summary>
    public void Update(string value, string unit, string caption, double? percent, double[] history, double? chartMaximum = null)
    {
        ValueText.Text = value;
        UnitText.Text = unit;
        CaptionText.Text = caption;
        Spark.Maximum = chartMaximum ?? 0;
        Spark.Values = history;

        if (!_showBar || percent is not double target)
        {
            return;
        }

        var next = Math.Clamp(target / 100.0, 0, 1);
        var animation = new DoubleAnimation(_barValue, next, TimeSpan.FromMilliseconds(650))
        {
            EasingFunction = Motion.Ease,
        };
        _barValue = next;
        BarScale.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
    }
}
