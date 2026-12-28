using System.Windows;
using System.Windows.Controls;
using AuroraTweakingUtility.Data;
using AuroraTweakingUtility.Services;

namespace AuroraTweakingUtility.Views;

public partial class HomeView : UserControl
{
    private readonly SystemMonitor _monitor;
    private readonly NumberRoll _cpuLegend;
    private readonly NumberRoll _ramLegend;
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

        _cpuLegend = new NumberRoll(value => HomeCpuLegend.Text = $"CPU {value:0}%");
        _ramLegend = new NumberRoll(value => HomeRamLegend.Text = $"RAM {value:0}%");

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

        Motion.FadeSlideIn(TileCpu, 0, 12, 300);
        Motion.FadeSlideIn(TileMemory, 40, 12, 300);
        Motion.FadeSlideIn(TileDisk, 80, 12, 300);
        Motion.FadeSlideIn(TileNetwork, 120, 12, 300);
        Motion.FadeSlideIn(PerformanceCard, 150, 14, 320);
        Motion.FadeSlideIn(OverviewCard, 180, 14, 320);
        Motion.FadeSlideIn(QuickStartCard, 220, 14, 320);
    }

    private void OnSample(SystemSnapshot s)
    {
        TileCpu.UpdateValue(
            s.CpuPercent,
            "0",
            "%",
            $"{s.LogicalProcessors} logical processors",
            s.CpuPercent);

        TileMemory.UpdateValue(
            s.RamPercent,
            "0",
            "%",
            $"{MetricsFormat.Gb(s.RamUsedGb)} of {MetricsFormat.Gb(s.RamTotalGb)} GB used",
            s.RamPercent);

        TileDisk.UpdateValue(
            s.DiskPercent,
            "0",
            "%",
            $"{MetricsFormat.Gb(s.DiskUsedGb)} of {MetricsFormat.Gb(s.DiskTotalGb)} GB used",
            s.DiskPercent);

        TileNetwork.UpdateRate(
            s.NetInKbps,
            $"↑ {MetricsFormat.RateLong(s.NetOutKbps)} upload");

        _cpuLegend.To(s.CpuPercent, Motion.Slow);
        _ramLegend.To(s.RamPercent, Motion.Slow);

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
            1 => "1 tweak switched on.",
            _ => $"{on} tweaks switched on.",
        };
    }

    private void OnGeneralClick(object sender, RoutedEventArgs e) => NavigateRequested?.Invoke("general");

    private void OnNetworkClick(object sender, RoutedEventArgs e) => NavigateRequested?.Invoke("network");

    private void OnDebloatClick(object sender, RoutedEventArgs e) => NavigateRequested?.Invoke("debloat");

    private void OnPerformanceClick(object sender, RoutedEventArgs e) => NavigateRequested?.Invoke("performance");

    private void OnBackupClick(object sender, RoutedEventArgs e) =>
        ToastRequested?.Invoke("Preview build — backups are not connected yet. No system changes were made.");
}
