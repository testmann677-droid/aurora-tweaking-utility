using System.Windows;
using System.Windows.Controls;
using AuroraTweakingUtility.Services;

namespace AuroraTweakingUtility.Views;

public partial class PerformanceView : UserControl
{
    private readonly SystemMonitor _monitor;
    private readonly NumberRoll _cpuLegend;
    private readonly NumberRoll _ramLegend;
    private bool _entrancePlayed;

    public PerformanceView(SystemMonitor monitor)
    {
        _monitor = monitor;
        InitializeComponent();

        PerfCpu.Configure("CPU", "IconCpu");
        PerfMemory.Configure("Memory", "IconMemory");
        PerfDisk.Configure("Disk", "IconDisk");
        PerfNetwork.Configure("Network", "IconGlobe", showBar: false);

        _cpuLegend = new NumberRoll(value => ActivityCpuLegend.Text = $"CPU {value:0}%");
        _ramLegend = new NumberRoll(value => ActivityRamLegend.Text = $"RAM {value:0}%");

        _monitor.Updated += OnSampleIfVisible;
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible && _monitor.Current is { } current)
            {
                OnSample(current);
            }
        };
        Loaded += OnLoaded;

        if (_monitor.Current is { } existing)
        {
            OnSample(existing);
        }
    }

    private void OnSampleIfVisible(SystemSnapshot snapshot)
    {
        // A hidden page skips the update so it never runs tweens or repaints in the background.
        if (IsVisible)
        {
            OnSample(snapshot);
        }
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_entrancePlayed)
        {
            return;
        }

        _entrancePlayed = true;

        Motion.FadeSlideIn(PerfCpu, 0, 12, 300);
        Motion.FadeSlideIn(PerfMemory, 40, 12, 300);
        Motion.FadeSlideIn(PerfDisk, 80, 12, 300);
        Motion.FadeSlideIn(PerfNetwork, 120, 12, 300);
        Motion.FadeSlideIn(ActivityCard, 150, 14, 320);
        Motion.FadeSlideIn(SystemCard, 190, 14, 320);
    }

    private void OnSample(SystemSnapshot s)
    {
        PerfCpu.UpdateValue(
            s.CpuPercent,
            "0",
            "%",
            $"{s.LogicalProcessors} logical processors",
            s.CpuPercent);

        PerfMemory.UpdateValue(
            s.RamPercent,
            "0",
            "%",
            $"{MetricsFormat.Gb(s.RamUsedGb)} of {MetricsFormat.Gb(s.RamTotalGb)} GB used",
            s.RamPercent);

        PerfDisk.UpdateValue(
            s.DiskPercent,
            "0",
            "%",
            $"{MetricsFormat.Gb(s.DiskUsedGb)} of {MetricsFormat.Gb(s.DiskTotalGb)} GB used",
            s.DiskPercent);

        PerfNetwork.UpdateRate(
            s.NetInKbps,
            $"↑ {MetricsFormat.RateLong(s.NetOutKbps)} upload");

        _cpuLegend.To(s.CpuPercent, Motion.Slow);
        _ramLegend.To(s.RamPercent, Motion.Slow);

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
