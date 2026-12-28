using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using AuroraTweakingUtility.Services;

namespace AuroraTweakingUtility.Views;

/// <summary>
/// Cleaning tab: a Revo-style app uninstaller entry point and a TreeSize-style disk space tree.
/// Every folder and file is listed; Windows system items are red and cannot be deleted here.
/// </summary>
public partial class CleaningView : UserControl
{
    private readonly DiskSpaceScanner _scanner = new();
    private readonly HashSet<string> _expanded = new(StringComparer.OrdinalIgnoreCase);
    private CancellationTokenSource? _scanCts;
    private DiskScanResult? _result;
    private DiskNode? _root;
    private string _lastRoot;
    private bool _scanning;
    private bool _deleting;
    private bool _clearingTemp;
    private bool _hideCritical;
    private DateTime _lastScanLog = DateTime.MinValue;
    private string _summaryPrefix = string.Empty;

    public DialogOverlay? Dialogs { get; set; }
    public event Action? UninstallerRequested;
    public event Action<string>? NotifyRequested;

    private static string DefaultRoot => Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";

    private static string ScanLogPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AuroraTweakingUtility",
        "disk-scan.log");

    private static void LogScan(string line)
    {
        try
        {
            var dir = Path.GetDirectoryName(ScanLogPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.AppendAllText(ScanLogPath, $"{DateTime.Now:HH:mm:ss} {line}{Environment.NewLine}");
        }
        catch
        {
            // Diagnostics must never break a scan.
        }
    }

    public CleaningView()
    {
        InitializeComponent();
        _lastRoot = DefaultRoot;
        PathBox.Text = DefaultRoot;
    }

    /// <summary>Starts the first scan of the system drive when the tab is opened for the first time.</summary>
    public async Task EnsureScannedAsync()
    {
        if (_result is not null || _scanning)
        {
            return;
        }
        await ScanAsync(_lastRoot);
    }

    private async Task ScanAsync(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
        {
            ScanSummary.Text = "Folder not found. Check the path and try again.";
            NotifyRequested?.Invoke("That folder or drive was not found.");
            return;
        }

        _scanCts?.Cancel();
        var cts = new CancellationTokenSource();
        _scanCts = cts;
        _scanning = true;
        PathBox.Text = path;
        ScanButton.IsEnabled = false;
        ChooseFolderButton.IsEnabled = false;
        var label = path.Length <= 3 ? path : Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar));
        if (string.IsNullOrWhiteSpace(label)) label = path;
        ScanSummary.Text = $"Scanning {label}…";
        TreePanel.Children.Clear();
        _root = null;
        _expanded.Clear();

        LogScan($"start {path}");
        _lastScanLog = DateTime.Now;
        var progress = new Progress<DiskScanProgress>(p =>
        {
            if (ReferenceEquals(_scanCts, cts) && !cts.IsCancellationRequested)
            {
                ScanSummary.Text = $"Scanning {label}… {p.Folders:N0} folders";
                if ((DateTime.Now - _lastScanLog).TotalSeconds >= 10)
                {
                    _lastScanLog = DateTime.Now;
                    LogScan($"progress folders={p.Folders} files={p.Files}");
                }
            }
        });

        try
        {
            var result = await _scanner.ScanAsync(path, progress, cts.Token);
            if (!ReferenceEquals(_scanCts, cts) || cts.IsCancellationRequested)
            {
                return;
            }

            _result = result;
            _root = result.Root;
            _lastRoot = path;
            var seconds = result.Elapsed.TotalSeconds < 0.1 ? "<0.1" : result.Elapsed.TotalSeconds.ToString("0.#");
            _summaryPrefix = $"Scanned {result.FolderCount:N0} folders in {seconds} s";
            LogScan($"done folders={result.FolderCount} files={result.FileCount} seconds={result.Elapsed.TotalSeconds:0.0}");
            UpdateSummary();
            RenderTree();
        }
        catch (OperationCanceledException)
        {
            // A newer scan replaced this one.
        }
        catch (Exception ex)
        {
            ScanSummary.Text = "Scan failed. " + ex.Message;
            LogScan("error " + ex.Message);
            NotifyRequested?.Invoke("Disk scan failed: " + ex.Message);
        }
        finally
        {
            if (ReferenceEquals(_scanCts, cts))
            {
                _scanning = false;
                ScanButton.IsEnabled = true;
                ChooseFolderButton.IsEnabled = true;
            }
        }
    }

    private void UpdateSummary()
    {
        if (_root is null || _result is null)
        {
            return;
        }

        var prefix = string.IsNullOrEmpty(_summaryPrefix) ? "Scanned" : _summaryPrefix;
        ScanSummary.Text = $"{prefix} · {DiskSpaceScanner.FormatSize(_root.SizeBytes)} found · {_result.FileCount:N0} files";
    }

    private void OnHideCriticalClick(object sender, RoutedEventArgs e)
    {
        _hideCritical = !_hideCritical;
        HideCriticalLabel.Text = _hideCritical ? "Show all" : "Hide critical";
        AutomationProperties.SetName(HideCriticalButton, _hideCritical ? "Show all" : "Hide critical");
        if (_root is not null)
        {
            RenderTree();
        }
    }

    // ------------------------------------------------------------------ tree rows

    /// <summary>A protected item, or anything inside a protected folder, counts as critical.</summary>
    private static bool IsCritical(DiskNode node)
    {
        for (var current = node; current is not null; current = current.Parent)
        {
            // The scan root is always protected so it cannot be deleted, but it must not turn every child red.
            if (current.Parent is null)
            {
                break;
            }
            if (current.IsProtected)
            {
                return true;
            }
        }
        return false;
    }

    private void RenderTree()
    {
        TreePanel.Children.Clear();
        if (_root is null)
        {
            return;
        }

        var shown = 0;
        foreach (var child in _root.Children)
        {
            if (_hideCritical && IsCritical(child))
            {
                continue;
            }
            AddRow(child, 0);
            shown++;
        }

        if (shown == 0)
        {
            TreePanel.Children.Add(new TextBlock
            {
                Text = _hideCritical
                    ? "Only Windows system items are here. Choose Show all to see them."
                    : "Nothing was found here.",
                FontSize = 13,
                Foreground = (Brush)FindResource("TextSecondaryBrush"),
                Margin = new Thickness(10, 12, 10, 12),
                TextWrapping = TextWrapping.Wrap,
            });
        }
    }

    private void AddRow(DiskNode node, int depth)
    {
        TreePanel.Children.Add(BuildRow(node, depth));
        if (node.IsDirectory && node.HasChildren && _expanded.Contains(node.FullPath))
        {
            foreach (var child in node.Children)
            {
                if (_hideCritical && IsCritical(child))
                {
                    continue;
                }
                AddRow(child, depth + 1);
            }
        }
    }

    private Border BuildRow(DiskNode node, int depth)
    {
        var criticalNode = IsCritical(node);
        var canDelete = !criticalNode && node.Parent is not null && node.Parent.Parent is not null;
        var expandable = node.IsDirectory && node.HasChildren;
        var expanded = _expanded.Contains(node.FullPath);
        var riskBrush = (Brush)FindResource("RiskBrush");
        var riskSoftBrush = (Brush)FindResource("RiskSoftBrush");
        var textBrush = (Brush)FindResource("TextBrush");
        var secondaryBrush = (Brush)FindResource("TextSecondaryBrush");
        var mutedBrush = (Brush)FindResource("TextMutedBrush");

        var row = new Border
        {
            CornerRadius = new CornerRadius(8),
            MinHeight = 34,
            Padding = new Thickness(8 + depth * 18, 0, 8, 0),
            Margin = new Thickness(0, 0, 0, 1),
            Cursor = expandable ? System.Windows.Input.Cursors.Hand : System.Windows.Input.Cursors.Arrow,
            ToolTip = node.IsProtected
                ? $"{node.ProtectedReason} — Aurora will not delete this."
                : node.FullPath,
        };
        AttachRowHover(row);

        if (expandable)
        {
            row.MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                ToggleExpanded(node);
            };
        }

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(80) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(50) });

        // Expand / collapse chevron.
        if (expandable)
        {
            var chevron = new System.Windows.Shapes.Path
            {
                Data = (Geometry)FindResource(expanded ? "IconChevronDown" : "IconChevronRight"),
                Width = 12,
                Height = 12,
                Stretch = Stretch.Uniform,
                Stroke = secondaryBrush,
                StrokeThickness = 1.7,
                StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
            };
            grid.Children.Add(chevron);
        }

        // Folder or file icon.
        var icon = new System.Windows.Shapes.Path
        {
            Data = (Geometry)FindResource(node.IsDirectory ? "IconFolder" : "IconFile"),
            Width = 15,
            Height = 15,
            Stretch = Stretch.Uniform,
            Stroke = criticalNode ? riskBrush : secondaryBrush,
            StrokeThickness = 1.6,
            StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(2, 0, 8, 0),
        };
        Grid.SetColumn(icon, 1);
        grid.Children.Add(icon);

        // Name and the red warning for protected items.
        var namePanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0),
        };
        namePanel.Children.Add(new TextBlock
        {
            Text = node.Name,
            FontSize = 13,
            FontWeight = criticalNode ? FontWeights.SemiBold : FontWeights.Medium,
            Foreground = criticalNode ? riskBrush : textBrush,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        });
        if (node.IsProtected)
        {
            namePanel.Children.Add(new System.Windows.Shapes.Path
            {
                Data = (Geometry)FindResource("IconLock"),
                Width = 12,
                Height = 12,
                Stretch = Stretch.Uniform,
                Stroke = riskBrush,
                StrokeThickness = 1.7,
                StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                Margin = new Thickness(9, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
            });
            namePanel.Children.Add(new TextBlock
            {
                Text = "Do not remove",
                FontSize = 12,
                Foreground = riskSoftBrush,
                Margin = new Thickness(5, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
            });
        }
        Grid.SetColumn(namePanel, 2);
        grid.Children.Add(namePanel);

        // Share of the parent folder: a filled bar on the right and the percent beside it.
        var parentSize = node.Parent?.SizeBytes ?? 0;
        var fraction = parentSize > 0 ? Math.Clamp(node.SizeBytes / (double)parentSize, 0.0, 1.0) : 0.0;
        var bar = new Grid
        {
            Height = 4,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 10, 0),
        };
        bar.Children.Add(new Border
        {
            CornerRadius = new CornerRadius(2),
            Background = new SolidColorBrush(Color.FromRgb(0x26, 0x26, 0x26)),
        });
        bar.Children.Add(new Border
        {
            CornerRadius = new CornerRadius(2),
            HorizontalAlignment = HorizontalAlignment.Left,
            Width = fraction > 0 ? Math.Max(2, 90 * fraction) : 0,
            Background = criticalNode ? riskBrush : new SolidColorBrush(Color.FromRgb(0xE6, 0xE6, 0xE6)),
        });
        Grid.SetColumn(bar, 3);
        grid.Children.Add(bar);

        // Size.
        var size = new TextBlock
        {
            Text = DiskSpaceScanner.FormatSize(node.SizeBytes),
            FontSize = 12.5,
            FontWeight = FontWeights.Medium,
            Foreground = criticalNode ? riskSoftBrush : textBrush,
            TextAlignment = TextAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(size, 4);
        grid.Children.Add(size);

        // Percent of the parent folder.
        var percent = new TextBlock
        {
            Text = FormatPercent(fraction),
            FontSize = 12,
            Foreground = mutedBrush,
            TextAlignment = TextAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 2, 0),
        };
        Grid.SetColumn(percent, 5);
        grid.Children.Add(percent);

        row.Child = grid;
        row.ContextMenu = BuildMenu(node, canDelete);
        return row;
    }

    private ContextMenu BuildMenu(DiskNode node, bool canDelete)
    {
        var menu = new ContextMenu { Style = (Style)FindResource("ContextMenuStyle") };
        var go = new MenuItem { Header = "Go to path" };
        go.Click += (_, _) => OpenInExplorer(node);
        menu.Items.Add(go);
        if (canDelete)
        {
            var delete = new MenuItem { Header = "Delete" };
            delete.Click += async (_, _) => await DeleteNodeAsync(node);
            menu.Items.Add(delete);
        }
        return menu;
    }

    private static string FormatPercent(double fraction)
    {
        var value = fraction * 100.0;
        if (value <= 0)
        {
            return "0%";
        }
        return value >= 9.95 ? $"{value:0}%" : $"{value:0.0}%";
    }

    private void ToggleExpanded(DiskNode node)
    {
        if (!_expanded.Remove(node.FullPath))
        {
            _expanded.Add(node.FullPath);
        }
        RenderTree();
    }

    private void OpenInExplorer(DiskNode node)
    {
        try
        {
            var arguments = node.IsDirectory
                ? $"\"{node.FullPath}\""
                : $"/select,\"{node.FullPath}\"";
            Process.Start(new ProcessStartInfo("explorer.exe", arguments) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            NotifyRequested?.Invoke("Could not open Explorer: " + ex.Message);
        }
    }

    private async Task DeleteNodeAsync(DiskNode node)
    {
        if (_deleting || node.IsProtected || node.Parent is null || Dialogs is null)
        {
            return;
        }

        var confirmed = await Dialogs.ConfirmAsync(new ConfirmRequest
        {
            Title = $"Delete \"{node.Name}\"?",
            Intro = node.IsDirectory
                ? "Aurora moves this folder and everything inside it to the Recycle Bin."
                : "Aurora moves this file to the Recycle Bin.",
            Message = $"{node.FullPath} ({DiskSpaceScanner.FormatSize(node.SizeBytes)}). You can restore it from the Recycle Bin until you empty it.",
            IconKey = "trash",
            Danger = true,
            ConfirmLabel = "Delete",
            CancelLabel = "Cancel",
            FootNote = "Red Windows system items are never offered for deletion.",
        });
        if (!confirmed)
        {
            return;
        }

        _deleting = true;
        var parent = node.Parent;
        try
        {
            if (!Directory.Exists(node.FullPath) && !File.Exists(node.FullPath))
            {
                NotifyRequested?.Invoke($"{node.Name} is already gone. The list was refreshed.");
            }
            else
            {
                await Task.Run(() => RecycleBin.Delete(node.FullPath, node.IsDirectory));
                NotifyRequested?.Invoke($"{node.Name} moved to the Recycle Bin.");
            }

            parent.Children.Remove(node);
            var delta = node.SizeBytes;
            for (var ancestor = parent; ancestor is not null; ancestor = ancestor.Parent)
            {
                ancestor.SizeBytes = Math.Max(0, ancestor.SizeBytes - delta);
            }
            _expanded.Remove(node.FullPath);
            if (_result is not null && _root is not null)
            {
                _result = _result with { Root = _root };
            }
            UpdateSummary();
            RenderTree();
        }
        catch (OperationCanceledException)
        {
            NotifyRequested?.Invoke("Delete was cancelled.");
        }
        catch (Exception ex)
        {
            NotifyRequested?.Invoke($"Could not delete {node.Name}: {ex.Message}");
        }
        finally
        {
            _deleting = false;
        }
    }

    private static void AttachRowHover(Border row)
    {
        var background = new SolidColorBrush(Color.FromArgb(0, 0x1C, 0x1C, 0x1C));
        row.Background = background;
        row.MouseEnter += (_, _) => background.BeginAnimation(
            SolidColorBrush.ColorProperty,
            new ColorAnimation(Color.FromRgb(0x1C, 0x1C, 0x1C), TimeSpan.FromMilliseconds(100)) { EasingFunction = Motion.Ease });
        row.MouseLeave += (_, _) => background.BeginAnimation(
            SolidColorBrush.ColorProperty,
            new ColorAnimation(Color.FromArgb(0, 0x1C, 0x1C, 0x1C), TimeSpan.FromMilliseconds(100)) { EasingFunction = Motion.Ease });
    }

    private void OnUninstallerClick(object sender, RoutedEventArgs e) => UninstallerRequested?.Invoke();

    private async void OnClearTempClick(object sender, RoutedEventArgs e)
    {
        if (_clearingTemp || Dialogs is null)
        {
            return;
        }

        var folders = TempFilesService.TempFolders();
        var list = folders.Count == 0 ? "the Windows temp folders" : string.Join(", ", folders);
        var confirmed = await Dialogs.ConfirmAsync(new ConfirmRequest
        {
            Title = "Clear temp files?",
            Intro = "Aurora removes the contents of the Windows temp folders. Files in use are skipped.",
            Message = $"Folders: {list}. Deleted files cannot be restored.",
            IconKey = "trash",
            Danger = true,
            ConfirmLabel = "Clear temp files",
            CancelLabel = "Cancel",
            FootNote = "Windows and apps rebuild the files they need.",
        });
        if (!confirmed || _clearingTemp)
        {
            return;
        }

        _clearingTemp = true;
        ClearTempButton.IsEnabled = false;
        TempCleanResult? result = null;
        var error = await Dialogs.RunProgressAsync(
            "Clear temp files",
            "Removing files from the temp folders…",
            "trash",
            async (progress, ct) =>
            {
                result = await TempFilesService.ClearAsync(progress, ct);
            });
        _clearingTemp = false;
        ClearTempButton.IsEnabled = true;

        if (error is OperationCanceledException)
        {
            NotifyRequested?.Invoke("Temp cleanup cancelled. Files already removed stay removed.");
            return;
        }
        if (error is not null)
        {
            NotifyRequested?.Invoke("Temp cleanup failed: " + error.Message);
            return;
        }
        if (result is null)
        {
            return;
        }

        var message = result.FilesRemoved == 0
            ? "No temp files could be removed. They may all be in use."
            : $"Cleared {DiskSpaceScanner.FormatSize(result.BytesFreed)} from temp files ({result.FilesRemoved:N0} files removed).";
        if (result.ItemsSkipped > 0)
        {
            message += $" {result.ItemsSkipped:N0} items were in use and skipped.";
        }
        NotifyRequested?.Invoke(message);
    }

    private void OnScanClick(object sender, RoutedEventArgs e)
    {
        var typed = PathBox.Text.Trim().Trim('"');
        _ = ScanAsync(string.IsNullOrWhiteSpace(typed) ? _lastRoot : typed);
    }

    private void OnPathKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Enter)
        {
            e.Handled = true;
            OnScanClick(sender, e);
        }
    }

    private void OnChooseFolderClick(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog
        {
            Title = "Choose a folder to scan",
            Multiselect = false,
        };
        try
        {
            dialog.InitialDirectory = Directory.Exists(_lastRoot) ? _lastRoot : DefaultRoot;
        }
        catch
        {
            // Keep the default folder.
        }

        if (dialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(dialog.FolderName))
        {
            PathBox.Text = dialog.FolderName;
            _ = ScanAsync(dialog.FolderName);
        }
    }
}
