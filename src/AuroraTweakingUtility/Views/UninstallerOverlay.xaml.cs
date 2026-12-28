using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using AuroraTweakingUtility.Services;

namespace AuroraTweakingUtility.Views;

/// <summary>
/// App uninstaller overlay: lists installed programs from the registry, runs their own
/// uninstaller, then offers leftover registry keys and folders for removal.
/// </summary>
public partial class UninstallerOverlay : UserControl
{
    private readonly InstalledAppsService _apps = new();
    private readonly DispatcherTimer _searchTimer;
    private List<InstalledApp> _all = new();
    private List<LeftoverItem> _leftovers = new();
    private Button? _removeButton;
    private string _appName = string.Empty;
    private bool _busy;
    private bool _closing;
    private bool _opened;
    private IInputElement? _previousFocus;

    public DialogOverlay? Dialogs { get; set; }

    public bool IsOpen => Visibility == Visibility.Visible && !_closing;

    public UninstallerOverlay()
    {
        InitializeComponent();
        SizeChanged += (_, _) => Fit();

        _searchTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(140) };
        _searchTimer.Tick += (_, _) =>
        {
            _searchTimer.Stop();
            if (_opened)
            {
                ApplyFilter();
            }
        };
    }

    public void Open()
    {
        _closing = false;
        _busy = false;
        _opened = true;
        SearchBox.Text = string.Empty;
        UpdateSearchHint();
        ShowListState();
        _all = new List<InstalledApp>();
        AppsPanel.Children.Clear();
        AppsCountText.Text = "Loading installed apps…";

        _previousFocus = Keyboard.FocusedElement;
        Fit();
        ResetVisual();
        Visibility = Visibility.Visible;
        SearchBox.Focus();

        var ease = Motion.Ease;
        Scrim.BeginAnimation(OpacityProperty, new DoubleAnimation(1, Motion.Quick) { EasingFunction = ease });
        Dialog.BeginAnimation(OpacityProperty, new DoubleAnimation(1, Motion.Quick) { EasingFunction = ease });
        DialogScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1, Motion.Normal) { EasingFunction = ease });
        DialogScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1, Motion.Normal) { EasingFunction = ease });
        DialogTranslate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, Motion.Normal) { EasingFunction = ease });

        _ = LoadAppsAsync();
    }

    public void Close()
    {
        if (_closing || Visibility != Visibility.Visible || _busy)
        {
            return;
        }

        _closing = true;
        _opened = false;
        StopProgress();
        var ease = Motion.Ease;
        var duration = Motion.Quick;
        var fade = new DoubleAnimation(0, duration) { EasingFunction = ease };
        fade.Completed += (_, _) =>
        {
            if (!_closing)
            {
                return;
            }
            Visibility = Visibility.Collapsed;
            _closing = false;
            if (_previousFocus is UIElement previous)
            {
                previous.Focus();
            }
            _previousFocus = null;
        };

        Dialog.BeginAnimation(OpacityProperty, fade);
        Scrim.BeginAnimation(OpacityProperty, new DoubleAnimation(0, duration) { EasingFunction = ease });
        DialogTranslate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(8, duration) { EasingFunction = ease });
        DialogScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.98, duration) { EasingFunction = ease });
        DialogScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.98, duration) { EasingFunction = ease });
    }

    private async Task LoadAppsAsync()
    {
        AppsCountText.Text = "Loading installed apps…";
        try
        {
            var apps = await _apps.ListAsync();
            if (!_opened)
            {
                return;
            }
            _all = apps;
            ApplyFilter();
        }
        catch (Exception ex)
        {
            if (!_opened)
            {
                return;
            }
            _all = new List<InstalledApp>();
            ApplyFilter();
            AppsCountText.Text = "Could not read the app list: " + ex.Message;
        }
    }

    private void UpdateSearchHint() =>
        SearchHint.Visibility = SearchBox.Text.Length == 0 && !SearchBox.IsKeyboardFocused
            ? Visibility.Visible
            : Visibility.Collapsed;

    private void OnSearchFocusChanged(object sender, KeyboardFocusChangedEventArgs e) => UpdateSearchHint();

    private void ApplyFilter()
    {
        var query = SearchBox.Text.Trim().ToLowerInvariant();
        UpdateSearchHint();
        var filtered = query.Length == 0
            ? _all
            : _all.Where(a => a.SearchText.Contains(query, StringComparison.Ordinal)).ToList();

        AppsCountText.Text = _all.Count == 0
            ? "No apps found"
            : query.Length == 0
                ? $"{_all.Count} installed apps"
                : $"{filtered.Count} of {_all.Count} apps";

        AppsPanel.Children.Clear();
        if (filtered.Count == 0)
        {
            AppsPanel.Children.Add(new TextBlock
            {
                Text = _all.Count == 0 ? "No installed apps were found in the registry." : "No installed apps match your search.",
                FontSize = 13,
                Foreground = (Brush)FindResource("TextSecondaryBrush"),
                Margin = new Thickness(2, 18, 0, 0),
                TextWrapping = TextWrapping.Wrap,
            });
            return;
        }

        foreach (var app in filtered)
        {
            AppsPanel.Children.Add(BuildAppRow(app));
        }
    }

    private Border BuildAppRow(InstalledApp app)
    {
        var row = new Border
        {
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x26, 0x26, 0x26)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(12, 10, 12, 10),
            Margin = new Thickness(0, 0, 0, 6),
        };
        AttachRowHover(row);

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        texts.Children.Add(new TextBlock
        {
            Text = app.DisplayName,
            FontSize = 13.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = (Brush)FindResource("TextBrush"),
            TextTrimming = TextTrimming.CharacterEllipsis,
        });
        var detail = app.DetailLine;
        if (!string.IsNullOrWhiteSpace(detail))
        {
            texts.Children.Add(new TextBlock
            {
                Text = detail,
                FontSize = 12,
                Foreground = (Brush)FindResource("TextMutedBrush"),
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 3, 0, 0),
            });
        }
        grid.Children.Add(texts);

        var button = new Button
        {
            Content = "Uninstall",
            Style = (Style)FindResource("SubtleButton"),
            Height = 30,
            Padding = new Thickness(12, 0, 12, 0),
            Margin = new Thickness(12, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetName(button, $"Uninstall {app.DisplayName}");
        button.Click += async (_, _) => await UninstallAsync(app);
        Grid.SetColumn(button, 1);
        grid.Children.Add(button);

        row.Child = grid;
        return row;
    }

    private async Task UninstallAsync(InstalledApp app)
    {
        if (_busy || !_opened)
        {
            return;
        }

        if (Dialogs is null)
        {
            return;
        }

        var confirmed = await Dialogs.ConfirmAsync(new ConfirmRequest
        {
            Title = $"Uninstall {app.DisplayName}?",
            Intro = "Aurora starts the app's own uninstaller and waits for it to finish.",
            Message = "The app's uninstaller may open behind Aurora. Follow its steps; when it closes, Aurora scans for leftover folders and registry keys.",
            IconKey = "trash",
            ConfirmLabel = "Uninstall",
            CancelLabel = "Cancel",
            FootNote = "Aurora removes nothing until you review the leftovers and pick what to remove.",
        });
        if (!confirmed || !_opened)
        {
            return;
        }

        _busy = true;
        _appName = app.DisplayName;
        ShowProgress($"Uninstalling {app.DisplayName}", "Starting the uninstaller…");

        var progress = new Progress<string>(text =>
        {
            if (ProgressState.Visibility == Visibility.Visible)
            {
                ProgressStatus.Text = text;
            }
        });

        UninstallOutcome outcome;
        try
        {
            outcome = await _apps.UninstallAsync(app, progress);
        }
        catch (Exception ex)
        {
            outcome = new UninstallOutcome(-1, true, "The uninstall failed: " + ex.Message, Array.Empty<LeftoverItem>(), false);
        }

        _busy = false;
        _leftovers = outcome.Leftovers.ToList();
        ShowResult(outcome);
    }

    private void ShowResult(UninstallOutcome outcome)
    {
        StopProgress();
        ListState.Visibility = Visibility.Collapsed;
        ProgressState.Visibility = Visibility.Collapsed;
        ResultState.Visibility = Visibility.Visible;
        ResultState.ScrollToTop();
        _removeButton = null;
        ResultButtons.Children.Clear();

        ResultTitle.Text = outcome.Success
            ? $"{_appName} was uninstalled"
            : $"{_appName} may still be installed";
        ResultMessage.Text = outcome.Message;

        var back = new Button
        {
            Content = "Back to apps",
            Style = (Style)FindResource(outcome.Success && _leftovers.Count > 0 ? "QuietButton" : "PrimaryButton"),
            Height = 38,
            Padding = new Thickness(18, 0, 18, 0),
            Margin = new Thickness(0, 0, 8, 0),
        };
        AutomationProperties.SetName(back, "Back to apps");
        back.Click += (_, _) =>
        {
            ShowListState();
            _ = LoadAppsAsync();
        };

        if (_leftovers.Count > 0)
        {
            LeftoverSection.Visibility = Visibility.Visible;
            LeftoverHeader.Text = $"Leftovers found ({_leftovers.Count})";
            LeftoverPanel.Children.Clear();
            foreach (var item in _leftovers)
            {
                LeftoverPanel.Children.Add(BuildLeftoverRow(item));
            }

            _removeButton = new Button
            {
                Style = (Style)FindResource("PrimaryButton"),
                Height = 38,
                Padding = new Thickness(18, 0, 18, 0),
            };
            AutomationProperties.SetName(_removeButton, "Remove selected leftovers");
            _removeButton.Click += async (_, _) => await RemoveLeftoversAsync();
            UpdateRemoveButton();

            ResultButtons.Children.Add(back);
            ResultButtons.Children.Add(_removeButton);
            ResultNote.Text = "Selected items are deleted permanently. Turn off anything you want to keep.";
        }
        else
        {
            LeftoverSection.Visibility = Visibility.Collapsed;
            ResultNote.Text = outcome.Success
                ? "No leftover folders or registry keys were found."
                : outcome.StillListed
                    ? "Run the uninstaller again, or restart Windows and refresh the list."
                    : string.Empty;
            ResultButtons.Children.Add(back);
        }
    }

    private Border BuildLeftoverRow(LeftoverItem item)
    {
        var row = new Border
        {
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x26, 0x26, 0x26)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(12, 9, 12, 9),
            Margin = new Thickness(0, 0, 0, 6),
        };
        AttachRowHover(row);

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var path = new TextBlock
        {
            Text = item.Path,
            FontSize = 12.5,
            FontWeight = FontWeights.Medium,
            Foreground = (Brush)FindResource("TextBrush"),
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        path.ToolTip = item.Path;
        texts.Children.Add(path);
        if (!string.IsNullOrWhiteSpace(item.Detail))
        {
            texts.Children.Add(new TextBlock
            {
                Text = item.Detail,
                FontSize = 12,
                Foreground = (Brush)FindResource("TextMutedBrush"),
                Margin = new Thickness(0, 2, 0, 0),
            });
        }
        grid.Children.Add(texts);

        var toggle = new Controls.ToggleSwitch
        {
            Style = (Style)FindResource("ToggleSwitchStyle"),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(12, 0, 0, 0),
        };
        toggle.SetBinding(ToggleButton.IsCheckedProperty, new Binding(nameof(LeftoverItem.IsSelected))
        {
            Source = item,
            Mode = BindingMode.TwoWay,
            UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged,
        });
        AutomationProperties.SetName(toggle, "Remove " + item.Path);
        toggle.Checked += (_, _) => UpdateRemoveButton();
        toggle.Unchecked += (_, _) => UpdateRemoveButton();
        Grid.SetColumn(toggle, 1);
        grid.Children.Add(toggle);

        row.Child = grid;
        return row;
    }

    private void UpdateRemoveButton()
    {
        if (_removeButton is null)
        {
            return;
        }

        var count = _leftovers.Count(l => l.IsSelected);
        _removeButton.Content = $"Remove selected ({count})";
        _removeButton.IsEnabled = count > 0;
    }

    private async Task RemoveLeftoversAsync()
    {
        if (_busy)
        {
            return;
        }

        var selected = _leftovers.Where(l => l.IsSelected).ToList();
        if (selected.Count == 0)
        {
            ResultNote.Text = "Nothing is selected. Turn on the items you want to remove.";
            return;
        }

        _busy = true;
        ShowProgress("Removing leftovers", "Deleting the selected items…");
        LeftoverRemovalResult result;
        try
        {
            result = await _apps.RemoveLeftoversAsync(selected);
        }
        catch (Exception ex)
        {
            result = new LeftoverRemovalResult(0, new[] { ex.Message });
        }
        _busy = false;

        _leftovers = selected
            .Where(item => result.Errors.Any(error => error.StartsWith(item.Path, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        StopProgress();
        ListState.Visibility = Visibility.Collapsed;
        ProgressState.Visibility = Visibility.Collapsed;
        ResultState.Visibility = Visibility.Visible;
        ResultState.ScrollToTop();
        _removeButton = null;
        ResultButtons.Children.Clear();

        ResultTitle.Text = result.Errors.Count == 0
            ? $"{result.Removed} leftover{(result.Removed == 1 ? string.Empty : "s")} removed"
            : $"{result.Removed} removed, {result.Errors.Count} failed";
        ResultMessage.Text = _leftovers.Count == 0
            ? $"{_appName} is gone and no leftovers remain."
            : $"{_leftovers.Count} item{(_leftovers.Count == 1 ? string.Empty : "s")} could not be removed. Close any app using them and try again.";
        ResultNote.Text = result.Errors.Count > 0
            ? string.Join(Environment.NewLine, result.Errors.Take(4))
            : "The selected items were deleted permanently.";

        if (_leftovers.Count > 0)
        {
            LeftoverSection.Visibility = Visibility.Visible;
            LeftoverHeader.Text = $"Still left ({_leftovers.Count})";
            LeftoverPanel.Children.Clear();
            foreach (var item in _leftovers)
            {
                LeftoverPanel.Children.Add(BuildLeftoverRow(item));
            }
            _removeButton = new Button
            {
                Style = (Style)FindResource("PrimaryButton"),
                Height = 38,
                Padding = new Thickness(18, 0, 18, 0),
            };
            AutomationProperties.SetName(_removeButton, "Remove selected leftovers");
            _removeButton.Click += async (_, _) => await RemoveLeftoversAsync();
            UpdateRemoveButton();
        }
        else
        {
            LeftoverSection.Visibility = Visibility.Collapsed;
        }

        var back = new Button
        {
            Content = "Back to apps",
            Style = (Style)FindResource(_leftovers.Count > 0 ? "QuietButton" : "PrimaryButton"),
            Height = 38,
            Padding = new Thickness(18, 0, 18, 0),
            Margin = new Thickness(0, 0, 8, 0),
        };
        AutomationProperties.SetName(back, "Back to apps");
        back.Click += (_, _) =>
        {
            ShowListState();
            _ = LoadAppsAsync();
        };
        ResultButtons.Children.Add(back);
        if (_removeButton is not null)
        {
            ResultButtons.Children.Add(_removeButton);
        }
    }

    private void ShowListState()
    {
        StopProgress();
        ListState.Visibility = Visibility.Visible;
        ProgressState.Visibility = Visibility.Collapsed;
        ResultState.Visibility = Visibility.Collapsed;
    }

    private void ShowProgress(string title, string status)
    {
        ListState.Visibility = Visibility.Collapsed;
        ResultState.Visibility = Visibility.Collapsed;
        ProgressState.Visibility = Visibility.Visible;
        ProgressTitle.Text = title;
        ProgressStatus.Text = status;
        StartProgress();
    }

    private void StartProgress()
    {
        ProgressBarTransform.BeginAnimation(
            TranslateTransform.XProperty,
            new DoubleAnimation(-72, 260, TimeSpan.FromMilliseconds(1100))
            {
                RepeatBehavior = RepeatBehavior.Forever,
                EasingFunction = Motion.Ease,
            });
    }

    private void StopProgress()
    {
        if (ProgressBarTransform is null)
        {
            return;
        }
        ProgressBarTransform.BeginAnimation(TranslateTransform.XProperty, null);
        ProgressBarTransform.X = -72;
    }

    private void Fit()
    {
        if (ActualHeight > 0)
        {
            Dialog.MaxHeight = Math.Max(420, Math.Min(720, ActualHeight - 64));
        }
        if (ActualWidth > 0)
        {
            Dialog.Width = Math.Min(920, Math.Max(680, ActualWidth - 80));
        }
    }

    private void ResetVisual()
    {
        Scrim.BeginAnimation(OpacityProperty, null);
        Scrim.Opacity = 0;
        Dialog.BeginAnimation(OpacityProperty, null);
        Dialog.Opacity = 0;
        DialogScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        DialogScale.ScaleX = 0.97;
        DialogScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        DialogScale.ScaleY = 0.97;
        DialogTranslate.BeginAnimation(TranslateTransform.YProperty, null);
        DialogTranslate.Y = 14;
    }

    private void OnSearchChanged(object sender, TextChangedEventArgs e)
    {
        if (!_opened)
        {
            return;
        }
        UpdateSearchHint();
        _searchTimer.Stop();
        _searchTimer.Start();
    }

    private static void AttachRowHover(Border row)
    {
        var background = new SolidColorBrush(Color.FromRgb(0x19, 0x19, 0x19));
        row.Background = background;
        row.MouseEnter += (_, _) => background.BeginAnimation(
            SolidColorBrush.ColorProperty,
            new ColorAnimation(Color.FromRgb(0x21, 0x21, 0x21), Motion.Quick) { EasingFunction = Motion.Ease });
        row.MouseLeave += (_, _) => background.BeginAnimation(
            SolidColorBrush.ColorProperty,
            new ColorAnimation(Color.FromRgb(0x19, 0x19, 0x19), Motion.Quick) { EasingFunction = Motion.Ease });
    }

    private void OnScrimMouseDown(object sender, MouseButtonEventArgs e) => Close();

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();
}
