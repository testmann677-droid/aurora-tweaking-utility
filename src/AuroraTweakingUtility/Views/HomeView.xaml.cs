using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using AuroraTweakingUtility.Data;
using AuroraTweakingUtility.Services;

namespace AuroraTweakingUtility.Views;

public partial class HomeView : UserControl
{
    private readonly SystemMonitor _monitor;
    private bool _entrancePlayed;

    public event Action<string>? NavigateRequested;
    public event Action<string>? ToastRequested;

    public HomeView(SystemMonitor monitor)
    {
        _monitor = monitor;
        InitializeComponent();

        TileCpu.Configure("CPU", "IconCpu");
        TileMemory.Configure("Memory", "IconMemory");
        TileDisk.Configure("Disk", "IconDisk");
        TileNetwork.Configure("Network", "IconGlobe", showBar: false);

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

        Motion.FadeSlideIn(TileCpu, 0, 14, 300);
        Motion.FadeSlideIn(TileMemory, 45, 14, 300);
        Motion.FadeSlideIn(TileDisk, 90, 14, 300);
        Motion.FadeSlideIn(TileNetwork, 135, 14, 300);
        Motion.FadeSlideIn(PerformanceCard, 150, 16, 320);
        Motion.FadeSlideIn(QuickStartCard, 200, 16, 320);
        Motion.FadeSlideIn(OverviewCard, 190, 16, 320);
        Motion.FadeSlideIn(BackupsCard, 240, 16, 320);
    }

    private void OnSample(SystemSnapshot s)
    {
        TileCpu.Update(
            s.CpuPercent.ToString("0"),
            "%",
            $"{s.LogicalProcessors} logical processors",
            s.CpuPercent,
            s.CpuHistory);

        TileMemory.Update(
            s.RamPercent.ToString("0"),
            "%",
            $"{MetricsFormat.Gb(s.RamUsedGb)} of {MetricsFormat.Gb(s.RamTotalGb)} GB used",
            s.RamPercent,
            s.RamHistory);

        TileDisk.Update(
            s.DiskPercent.ToString("0"),
            "%",
            $"{MetricsFormat.Gb(s.DiskUsedGb)} GB of {MetricsFormat.Gb(s.DiskTotalGb)} GB used",
            s.DiskPercent,
            s.DiskHistory);

        var (downValue, downUnit) = MetricsFormat.Rate(s.NetInKbps);
        TileNetwork.Update(
            downValue,
            downUnit,
            $"↑ {MetricsFormat.RateLong(s.NetOutKbps)} upload",
            null,
            s.NetHistory);

        UptimeText.Text = $"Uptime {MetricsFormat.Uptime(s.Uptime)}";
        HomeCpuLegend.Text = $"CPU {s.CpuPercent:0}%";
        HomeRamLegend.Text = $"RAM {s.RamPercent:0}%";
        HomeCpuChart.Values = s.CpuHistory;
        HomeRamChart.Values = s.RamHistory;
    }

    public void RefreshStats()
    {
        var on = TweakCatalog.Pages
            .SelectMany(page => page.Tabs)
            .SelectMany(tab => tab.Cards)
            .Count(card => card.IsOn);

        TweaksCountText.Text = on.ToString();
        TweaksHintText.Text = on switch
        {
            0 => "Nothing applied yet.",
            1 => "1 tweak switched on in this preview.",
            _ => $"{on} tweaks switched on in this preview.",
        };
    }

    private void OnGeneralClick(object sender, RoutedEventArgs e) => NavigateRequested?.Invoke("general");

    private void OnNetworkClick(object sender, RoutedEventArgs e) => NavigateRequested?.Invoke("network");

    private void OnDebloatClick(object sender, RoutedEventArgs e) => NavigateRequested?.Invoke("debloat");

    private void OnPerformanceClick(object sender, RoutedEventArgs e) => NavigateRequested?.Invoke("performance");

    private void OnBackupClick(object sender, RoutedEventArgs e) =>
        ToastRequested?.Invoke("Preview build — backups are not connected yet. No system changes were made.");
}
