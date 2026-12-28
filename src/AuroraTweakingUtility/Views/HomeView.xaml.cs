using System.Windows;
using System.Windows.Controls;
using AuroraTweakingUtility.Services;

namespace AuroraTweakingUtility.Views;

public partial class HomeView : UserControl
{
    private readonly SystemMonitor _monitor;
    private readonly TweakService _tweaks;
    private readonly NumberRoll _cpuLegend;
    private readonly NumberRoll _ramLegend;
    private bool _entrancePlayed;

    public event Action<string>? NavigateRequested;
    public event Action? RestorePointRequested;
    public event Action? AppliedTweaksRequested;
    public event Action? BackupsRequested;

    public HomeView(SystemMonitor monitor, TweakService tweaks)
    {
        _monitor = monitor;
        _tweaks = tweaks;
        InitializeComponent();

        TileCpu.Configure("CPU", "IconCpu");
        TileMemory.Configure("Memory", "IconMemory");
        TileGpu.Configure("GPU", "IconGpu");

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

        Motion.FadeSlideIn(TileCpu, 0, 8, 240);
        Motion.FadeSlideIn(TileMemory, 30, 8, 240);
        Motion.FadeSlideIn(TileGpu, 60, 8, 240);
        Motion.FadeSlideIn(PerformanceCard, 90, 10, 260);
        Motion.FadeSlideIn(OverviewCard, 120, 10, 260);
        Motion.FadeSlideIn(QuickStartCard, 150, 10, 260);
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

        var gpuCaption = s.GpuTotalGb > 0
            ? $"{MetricsFormat.Gb(s.GpuUsedGb)} of {MetricsFormat.Gb(s.GpuTotalGb)} GB VRAM"
            : s.GpuName;

        TileGpu.UpdateValue(
            s.GpuPercent,
            "0",
            "%",
            gpuCaption,
            s.GpuPercent);

        _cpuLegend.To(s.CpuPercent, Motion.Slow);
        _ramLegend.To(s.RamPercent, Motion.Slow);

        HomeCpuChart.Values = s.CpuHistory;
        HomeRamChart.Values = s.RamHistory;
    }

    public void RefreshStats()
    {
        var on = _tweaks.AppliedCount;
        TweaksCountText.Text = on.ToString();
        TweaksHintText.Text = on switch
        {
            0 => "Nothing applied yet.",
            1 => "1 tweak switched on.",
            _ => $"{on} tweaks switched on.",
        };
    }

    public async Task RefreshBackupsAsync()
    {
        var backups = await _tweaks.GetBackupsAsync();
        var count = backups.Count;
        BackupsCountText.Text = count.ToString();
        BackupsHintText.Text = count switch
        {
            0 => "No backup yet.",
            1 => "1 backup saved.",
            _ => $"{count} backups saved.",
        };
    }

    private void OnQuickClick(object sender, RoutedEventArgs e) => NavigateRequested?.Invoke("quick");

    private void OnNetworkClick(object sender, RoutedEventArgs e) => NavigateRequested?.Invoke("network");

    private void OnDebloatClick(object sender, RoutedEventArgs e) => NavigateRequested?.Invoke("debloat");

    private void OnPerformanceClick(object sender, RoutedEventArgs e) => NavigateRequested?.Invoke("performance");

    private void OnBackupClick(object sender, RoutedEventArgs e) => RestorePointRequested?.Invoke();

    private void OnAppliedClick(object sender, RoutedEventArgs e) => AppliedTweaksRequested?.Invoke();

    private void OnBackupsClick(object sender, RoutedEventArgs e) => BackupsRequested?.Invoke();
}
