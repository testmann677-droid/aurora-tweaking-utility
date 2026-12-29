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
    private readonly List<ProcessRow> _processRows = new();
    private TextBlock? _processEmptyText;
    private Brush? _processTextBrush;
    private Brush? _processSecondaryBrush;
    private bool _entrancePlayed;

    private sealed class ProcessRow
    {
        public required Grid Root { get; init; }
        public required TextBlock Name { get; init; }
        public required TextBlock Cpu { get; init; }
        public required TextBlock Memory { get; init; }
    }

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

        SetTextIfChanged(InfoOs, s.OsName);
        SetTextIfChanged(InfoCpu, s.CpuName);
        SetTextIfChanged(InfoGpu, s.GpuTotalGb > 0 ? $"{s.GpuName} · {MetricsFormat.Gb(s.GpuTotalGb)} GB" : s.GpuName);
        SetTextIfChanged(InfoRam, $"{MetricsFormat.Gb(s.RamTotalGb)} GB");
        SetTextIfChanged(InfoCores, $"{s.LogicalProcessors} logical processors");
        SetTextIfChanged(InfoUptime, MetricsFormat.Uptime(s.Uptime));

        UpdateProcesses(s.Processes);
    }

    private static void SetTextIfChanged(TextBlock block, string text)
    {
        if (!string.Equals(block.Text, text, StringComparison.Ordinal))
        {
            block.Text = text;
        }
    }

    private void UpdateProcesses(IReadOnlyList<ProcessSample> processes)
    {
        _processTextBrush ??= (Brush)FindResource("TextBrush");
        _processSecondaryBrush ??= (Brush)FindResource("TextSecondaryBrush");

        if (processes.Count == 0)
        {
            foreach (var existing in _processRows)
            {
                existing.Root.Visibility = Visibility.Collapsed;
            }

            if (_processEmptyText is null)
            {
                _processEmptyText = new TextBlock
                {
                    Text = "Reading processes…",
                    FontSize = 12.5,
                    Foreground = _processSecondaryBrush,
                    Margin = new Thickness(0, 6, 0, 4),
                };
                ProcessPanel.Children.Add(_processEmptyText);
            }
            _processEmptyText.Visibility = Visibility.Visible;
            return;
        }

        if (_processEmptyText is not null)
        {
            _processEmptyText.Visibility = Visibility.Collapsed;
        }

        // Reuse one row per visible process. The panel used to clear and rebuild nine rows
        // with three text blocks each every second, which caused a visible hitch.
        while (_processRows.Count < processes.Count)
        {
            var created = CreateProcessRow();
            _processRows.Add(created);
            ProcessPanel.Children.Add(created.Root);
        }

        var textBrush = _processTextBrush;
        var secondary = _processSecondaryBrush;
        for (var i = 0; i < _processRows.Count; i++)
        {
            var row = _processRows[i];
            if (i >= processes.Count)
            {
                row.Root.Visibility = Visibility.Collapsed;
                continue;
            }

            var process = processes[i];
            row.Name.Text = process.Count > 1 ? $"{process.Name} ({process.Count})" : process.Name;
            row.Cpu.Text = (process.CpuPercent >= 10 ? process.CpuPercent.ToString("0") : process.CpuPercent.ToString("0.0")) + "%";
            row.Cpu.Foreground = process.CpuPercent >= 1 ? textBrush : secondary;
            row.Memory.Text = process.MemoryMb >= 1024
                ? (process.MemoryMb / 1024.0).ToString("0.00") + " GB"
                : process.MemoryMb.ToString("0") + " MB";
            row.Root.Visibility = Visibility.Visible;
        }
    }

    private ProcessRow CreateProcessRow()
    {
        var row = new Grid { Margin = new Thickness(0, 2, 0, 2), Height = 22 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });

        var name = new TextBlock
        {
            FontSize = 12.5,
            Foreground = _processTextBrush,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };
        row.Children.Add(name);

        var cpu = new TextBlock
        {
            FontSize = 12.5,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(cpu, 1);
        row.Children.Add(cpu);

        var memory = new TextBlock
        {
            FontSize = 12.5,
            Foreground = _processSecondaryBrush,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(memory, 2);
        row.Children.Add(memory);

        return new ProcessRow { Root = row, Name = name, Cpu = cpu, Memory = memory };
    }
}
