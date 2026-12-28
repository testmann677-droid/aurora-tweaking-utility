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
/// Windows system folders and files are red and cannot be deleted from here.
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
    private DateTime _lastScanLog = DateTime.MinValue;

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
            ScanStatus.Text = "Folder not found";
            NotifyRequested?.Invoke("That folder no longer exists.");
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
        ScanStatus.Text = $"Scanning {label}…";
        ScanSummary.Text = "Counting folders and large files…";
        TreePanel.Children.Clear();
        _root = null;
        _expanded.Clear();

        LogScan($"start {path}");
        _lastScanLog = DateTime.Now;
        var progress = new Progress<DiskScanProgress>(p =>
        {
            if (ReferenceEquals(_scanCts, cts) && !cts.IsCancellationRequested)
            {
                ScanStatus.Text = $"Scanning {label}… {p.Folders:N0} folders";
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
            ScanStatus.Text = $"Scanned {result.FolderCount:N0} folders in {seconds} s";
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
            ScanStatus.Text = "Scan failed";
            ScanSummary.Text = "Nothing scanned.";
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

        var name = _root.FullPath.Length <= 3 ? _root.FullPath : _root.FullPath;
        ScanSummary.Text = $"{name} · {DiskSpaceScanner.FormatSize(_root.SizeBytes)} found · {_result.FolderCount:N0} folders · {_result.FileCount:N0} large files";
    }

    // ------------------------------------------------------------------ tree rows

    private void RenderTree()
    {
        TreePanel.Children.Clear();
        if (_root is null)
        {
            return;
        }

        if (_root.Children.Count == 0)
        {
            TreePanel.Children.Add(new TextBlock
            {
                Text = "No folders or files of 40 MB or more were found here.",
                FontSize = 13,
                Foreground = (Brush)FindResource("TextSecondaryBrush"),
                Margin = new Thickness(10, 12, 10, 12),
                TextWrapping = TextWrapping.Wrap,
            });
            return;
        }

        foreach (var child in _root.Children)
        {
            AddRow(child, 0);
        }
    }

    private void AddRow(DiskNode node, int depth)
    {
        TreePanel.Children.Add(BuildRow(node, depth));
        if (node.IsDirectory && node.HasChildren && _expanded.Contains(node.FullPath))
        {
            foreach (var child in node.Children)
            {
                AddRow(child, depth + 1);
            }
        }
    }

    private Border BuildRow(DiskNode node, int depth)
    {
        var protectedNode = node.IsProtected;
        var expanded = _expanded.Contains(node.FullPath);
        var riskBrush = (Brush)FindResource("RiskBrush");
        var riskSoftBrush = (Brush)FindResource("RiskSoftBrush");
        var textBrush = (Brush)FindResource("TextBrush");
        var secondaryBrush = (Brush)FindResource("TextSecondaryBrush");
        var mutedBrush = (Brush)FindResource("TextMutedBrush");

        var row = new Border
        {
            CornerRadius = new CornerRadius(8),
            MinHeight = 36,
            Padding = new Thickness(8 + depth * 18, 0, 8, 0),
            Margin = new Thickness(0, 0, 0, 1),
            ToolTip = protectedNode
                ? $"{node.ProtectedReason} — Aurora will not delete this."
                : node.FullPath,
        };
        AttachRowHover(row);

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        // Expand / collapse chevron.
        if (node.IsDirectory && node.HasChildren)
        {
            var chevron = new Button
            {
                Style = (Style)FindResource("LinkButton"),
                Width = 24,
                Height = 28,
                Padding = new Thickness(0),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = expanded ? "Collapse" : "Expand",
                Content = new System.Windows.Shapes.Path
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
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            };
            AutomationProperties.SetName(chevron, (expanded ? "Collapse " : "Expand ") + node.Name);
            chevron.Click += (_, _) =>
            {
                if (!_expanded.Remove(node.FullPath))
                {
                    _expanded.Add(node.FullPath);
                }
                RenderTree();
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
            Stroke = protectedNode ? riskBrush : secondaryBrush,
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
            FontWeight = protectedNode ? FontWeights.SemiBold : FontWeights.Medium,
            Foreground = protectedNode ? riskBrush : textBrush,
            MaxWidth = 430,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        });
        if (protectedNode)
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

        // Share of the parent folder.
        var parentSize = node.Parent?.SizeBytes ?? 0;
        var fraction = parentSize > 0 ? Math.Clamp(node.SizeBytes / (double)parentSize, 0.0, 1.0) : 0.0;
        var bar = new Grid
        {
            Width = 64,
            Height = 4,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 12, 0),
        };
        bar.Children.Add(new Border
        {
            CornerRadius = new CornerRadius(2),
            Background = new SolidColorBrush(Color.FromRgb(0x2A, 0x2A, 0x2A)),
        });
        bar.Children.Add(new Border
        {
            CornerRadius = new CornerRadius(2),
            HorizontalAlignment = HorizontalAlignment.Left,
            Width = Math.Max(1, 64 * fraction),
            Background = protectedNode ? riskBrush : new SolidColorBrush(Color.FromRgb(0xE6, 0xE6, 0xE6)),
        });
        Grid.SetColumn(bar, 3);
        grid.Children.Add(bar);

        // Size.
        var size = new TextBlock
        {
            Text = DiskSpaceScanner.FormatSize(node.SizeBytes),
            FontSize = 13,
            FontWeight = FontWeights.Medium,
            Foreground = protectedNode ? riskSoftBrush : textBrush,
            Width = 86,
            TextAlignment = TextAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(size, 4);
        grid.Children.Add(size);

        // Actions.
        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(10, 0, 0, 0),
        };
        var open = new Button
        {
            Style = (Style)FindResource("LinkButton"),
            Content = "Open",
            FontSize = 12,
            Height = 28,
            Padding = new Thickness(7, 0, 7, 0),
            Foreground = secondaryBrush,
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetName(open, "Open " + node.Name);
        open.Click += (_, _) => OpenInExplorer(node);
        actions.Children.Add(open);

        if (!protectedNode && node.Parent is not null && node.Parent.Parent is not null)
        {
            var delete = new Button
            {
                Style = (Style)FindResource("LinkButton"),
                Content = "Delete",
                FontSize = 12,
                Height = 28,
                Padding = new Thickness(7, 0, 7, 0),
                Foreground = riskSoftBrush,
                Margin = new Thickness(2, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
            };
            AutomationProperties.SetName(delete, "Delete " + node.Name);
            delete.Click += async (_, _) => await DeleteNodeAsync(node);
            actions.Children.Add(delete);
        }
        Grid.SetColumn(actions, 5);
        grid.Children.Add(actions);

        row.Child = grid;
        return row;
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
            new ColorAnimation(Color.FromRgb(0x1C, 0x1C, 0x1C), Motion.Quick) { EasingFunction = Motion.Ease });
        row.MouseLeave += (_, _) => background.BeginAnimation(
            SolidColorBrush.ColorProperty,
            new ColorAnimation(Color.FromArgb(0, 0x1C, 0x1C, 0x1C), Motion.Quick) { EasingFunction = Motion.Ease });
    }

    private void OnUninstallerClick(object sender, RoutedEventArgs e) => UninstallerRequested?.Invoke();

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
