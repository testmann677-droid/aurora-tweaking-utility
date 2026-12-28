using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using AuroraTweakingUtility.Services;

namespace AuroraTweakingUtility.Views;

public partial class PerformanceView : UserControl
{
    private readonly SystemMonitor _monitor;
    private bool _entrancePlayed;

    public PerformanceView(SystemMonitor monitor)
    {
        _monitor = monitor;
        InitializeComponent();

        PerfCpu.Configure("CPU", "IconCpu");
        PerfMemory.Configure("Memory", "IconMemory");
        PerfDisk.Configure("Disk", "IconDisk");
        PerfNetwork.Configure("Network", "IconGlobe", showBar: false);

        _monitor.Updated += OnSample;
        Loaded += OnLoaded;

        if (_monitor.Current is { } current)
        {
            OnSample(current);
        }
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_entrancePlayed)
        {
            return;
        }

        _entrancePlayed = true;

        var pulse = new DoubleAnimation(1, 0.25, TimeSpan.FromMilliseconds(900))
        {
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = Motion.Ease,
        };
        LiveDot.BeginAnimation(OpacityProperty, pulse);

        Motion.FadeSlideIn(PerfCpu, 0, 12, 300);
        Motion.FadeSlideIn(PerfMemory, 40, 12, 300);
        Motion.FadeSlideIn(PerfDisk, 80, 12, 300);
        Motion.FadeSlideIn(PerfNetwork, 120, 12, 300);
        Motion.FadeSlideIn(ActivityCard, 150, 14, 320);
        Motion.FadeSlideIn(SystemCard, 190, 14, 320);
    }

    private void OnSample(SystemSnapshot s)
    {
        PerfCpu.Update(
            s.CpuPercent.ToString("0"),
            "%",
            $"{s.LogicalProcessors} logical processors",
            s.CpuPercent);

        PerfMemory.Update(
            s.RamPercent.ToString("0"),
            "%",
            $"{MetricsFormat.Gb(s.RamUsedGb)} of {MetricsFormat.Gb(s.RamTotalGb)} GB used",
            s.RamPercent);

        PerfDisk.Update(
            s.DiskPercent.ToString("0"),
            "%",
            $"{MetricsFormat.Gb(s.DiskUsedGb)} of {MetricsFormat.Gb(s.DiskTotalGb)} GB used",
            s.DiskPercent);

        var (downValue, downUnit) = MetricsFormat.Rate(s.NetInKbps);
        PerfNetwork.Update(
            downValue,
            downUnit,
            $"↑ {MetricsFormat.RateLong(s.NetOutKbps)} upload",
            null);

        ActivityCpuLegend.Text = $"CPU {s.CpuPercent:0}%";
        ActivityRamLegend.Text = $"RAM {s.RamPercent:0}%";
        ActivityCpuChart.Values = s.CpuHistory;
        ActivityRamChart.Values = s.RamHistory;

        InfoOs.Text = s.OsName;
        InfoCpu.Text = s.CpuName;
        InfoRam.Text = $"{MetricsFormat.Gb(s.RamTotalGb)} GB";
        InfoCores.Text = $"{s.LogicalProcessors} logical processors";
        InfoUptime.Text = MetricsFormat.Uptime(s.Uptime);
        InfoNetwork.Text = $"↓ {MetricsFormat.RateShort(s.NetInKbps)}   ↑ {MetricsFormat.RateShort(s.NetOutKbps)}";
    }
}
