using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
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
        PerfGpu.Configure("GPU", "IconGpu");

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

        Motion.FadeSlideIn(PerfCpu, 0, 8, 240);
        Motion.FadeSlideIn(PerfMemory, 30, 8, 240);
        Motion.FadeSlideIn(PerfGpu, 60, 8, 240);
        Motion.FadeSlideIn(ActivityCard, 90, 10, 260);
        Motion.FadeSlideIn(SystemCard, 120, 10, 260);
        Motion.FadeSlideIn(ProcessesCard, 150, 10, 260);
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

        var gpuCaption = s.GpuTotalGb > 0
            ? $"{MetricsFormat.Gb(s.GpuUsedGb)} of {MetricsFormat.Gb(s.GpuTotalGb)} GB VRAM"
            : s.GpuName;

        PerfGpu.UpdateValue(
            s.GpuPercent,
            "0",
            "%",
            gpuCaption,
            s.GpuPercent);

        _cpuLegend.To(s.CpuPercent, Motion.Slow);
        _ramLegend.To(s.RamPercent, Motion.Slow);

        ActivityCpuChart.Values = s.CpuHistory;
        ActivityRamChart.Values = s.RamHistory;

        InfoOs.Text = s.OsName;
        InfoCpu.Text = s.CpuName;
        InfoGpu.Text = s.GpuTotalGb > 0 ? $"{s.GpuName} · {MetricsFormat.Gb(s.GpuTotalGb)} GB" : s.GpuName;
        InfoRam.Text = $"{MetricsFormat.Gb(s.RamTotalGb)} GB";
        InfoCores.Text = $"{s.LogicalProcessors} logical processors";
        InfoUptime.Text = MetricsFormat.Uptime(s.Uptime);

        UpdateProcesses(s.Processes);
    }

    private void UpdateProcesses(IReadOnlyList<ProcessSample> processes)
    {
        ProcessPanel.Children.Clear();
        if (processes.Count == 0)
        {
            ProcessPanel.Children.Add(new TextBlock
            {
                Text = "Reading processes…",
                FontSize = 12.5,
                Foreground = (Brush)FindResource("TextSecondaryBrush"),
                Margin = new Thickness(0, 6, 0, 4),
            });
            return;
        }

        var textBrush = (Brush)FindResource("TextBrush");
        var secondary = (Brush)FindResource("TextSecondaryBrush");
        foreach (var process in processes)
        {
            var row = new Grid { Margin = new Thickness(0, 2, 0, 2), Height = 22 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });

            var name = process.Count > 1 ? $"{process.Name} ({process.Count})" : process.Name;
            var nameText = new TextBlock
            {
                Text = name,
                FontSize = 12.5,
                Foreground = textBrush,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
            };
            row.Children.Add(nameText);

            var cpu = new TextBlock
            {
                Text = (process.CpuPercent >= 10 ? process.CpuPercent.ToString("0") : process.CpuPercent.ToString("0.0")) + "%",
                FontSize = 12.5,
                Foreground = process.CpuPercent >= 1 ? textBrush : secondary,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(cpu, 1);
            row.Children.Add(cpu);

            var memory = new TextBlock
            {
                Text = process.MemoryMb >= 1024
                    ? (process.MemoryMb / 1024.0).ToString("0.00") + " GB"
                    : process.MemoryMb.ToString("0") + " MB",
                FontSize = 12.5,
                Foreground = secondary,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(memory, 2);
            row.Children.Add(memory);

            ProcessPanel.Children.Add(row);
        }
    }
}
