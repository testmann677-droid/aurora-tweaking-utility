using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using AuroraTweakingUtility.Models;
using AuroraTweakingUtility.Services;

namespace AuroraTweakingUtility.Views;

public sealed class ConfirmRequest
{
    public required string Title { get; init; }
    public string Intro { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
    public IReadOnlyList<string> Bullets { get; init; } = Array.Empty<string>();
    public string FootNote { get; init; } = string.Empty;
    public string IconKey { get; init; } = "lock";
    public bool Danger { get; init; }
    public string ConfirmLabel { get; init; } = "Apply";
    public string CancelLabel { get; init; } = "Cancel";
}

public sealed class ChooseOption
{
    public required string Title { get; init; }
    public string Badge { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string Warning { get; init; } = string.Empty;
    public bool IsDanger { get; init; }
    public string Footnote { get; init; } = string.Empty;
}

public sealed class ChooseRequest
{
    public required string Title { get; init; }
    public string Intro { get; init; } = string.Empty;
    public string IconKey { get; init; } = "spark";
    public IReadOnlyList<ChooseOption> Options { get; init; } = Array.Empty<ChooseOption>();
    public string CancelLabel { get; init; } = "Cancel";
}

/// <summary>
/// Shared modal dialog layer: confirmations (with red danger styling for risky tweaks),
/// option pickers (power plans, optimization tiers) and a blocking progress dialog.
/// </summary>
public partial class DialogOverlay : UserControl
{
    private TaskCompletionSource<bool>? _confirmTcs;
    private TaskCompletionSource<int?>? _chooseTcs;
    private TextBlock? _progressText;
    private Button? _progressCancelButton;
    private CancellationTokenSource? _progressCts;
    private bool _closing;
    private bool _isProgress;
    private IInputElement? _previousFocus;

    public bool IsOpen => Visibility == Visibility.Visible && !_closing;
    public bool IsProgressRunning => _isProgress;

    public DialogOverlay()
    {
        InitializeComponent();
        SizeChanged += (_, _) => Fit();
    }

    public Task<bool> ConfirmAsync(ConfirmRequest request)
    {
        _confirmTcs?.TrySetResult(false);
        _chooseTcs?.TrySetResult(null);
        var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _confirmTcs = tcs;
        _chooseTcs = null;

        PrepareHeader(request.Title, request.Intro, request.IconKey, request.Danger);
        BodyPanel.Children.Clear();
        ButtonsPanel.Children.Clear();

        if (!string.IsNullOrWhiteSpace(request.Message))
        {
            var banner = new Border
            {
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(14, 12, 14, 12),
                Margin = new Thickness(0, 14, 0, 0),
                BorderThickness = new Thickness(1),
            };
            if (request.Danger)
            {
                banner.Background = (Brush)FindResource("RiskSurfaceBrush");
                banner.BorderBrush = (Brush)FindResource("RiskBorderBrush");
            }
            else
            {
                banner.Background = new SolidColorBrush(Color.FromRgb(0x1B, 0x1B, 0x1B));
                banner.BorderBrush = (Brush)FindResource("CardBorderBrush");
            }

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var icon = new Path
            {
                Data = IconLibrary.Get("lock"),
                Width = 15,
                Height = 15,
                Stretch = Stretch.Uniform,
                StrokeThickness = 1.7,
                StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 2, 0, 0),
                Stroke = request.Danger ? (Brush)FindResource("RiskBrush") : (Brush)FindResource("TextSecondaryBrush"),
            };
            var text = new TextBlock
            {
                Text = request.Message,
                FontSize = 13,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 19,
                Margin = new Thickness(11, 0, 0, 0),
                Foreground = request.Danger ? (Brush)FindResource("RiskSoftBrush") : (Brush)FindResource("TextBrush"),
            };
            Grid.SetColumn(text, 1);
            grid.Children.Add(icon);
            grid.Children.Add(text);
            banner.Child = grid;
            BodyPanel.Children.Add(banner);
        }

        foreach (var bullet in request.Bullets)
        {
            var row = new Grid { Margin = new Thickness(0, 9, 0, 0) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var dot = new Ellipse
            {
                Width = 4,
                Height = 4,
                Fill = (Brush)FindResource("TextMutedBrush"),
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(3, 8, 0, 0),
            };
            var bulletText = new TextBlock
            {
                Text = bullet,
                FontSize = 12.5,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 18,
                Foreground = (Brush)FindResource("TextSecondaryBrush"),
                Margin = new Thickness(11, 0, 0, 0),
            };
            Grid.SetColumn(bulletText, 1);
            row.Children.Add(dot);
            row.Children.Add(bulletText);
            BodyPanel.Children.Add(row);
        }

        if (!string.IsNullOrWhiteSpace(request.FootNote))
        {
            BodyPanel.Children.Add(new TextBlock
            {
                Text = request.FootNote,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 17,
                Foreground = (Brush)FindResource("TextMutedBrush"),
                Margin = new Thickness(0, 14, 0, 0),
            });
        }

        var cancel = new Button
        {
            Content = request.CancelLabel,
            Style = (Style)FindResource("QuietButton"),
            Height = 38,
            Margin = new Thickness(0, 0, 8, 0),
        };
        AutomationProperties.SetName(cancel, request.CancelLabel);
        cancel.Click += (_, _) => FinishConfirm(false);

        var confirm = new Button
        {
            Content = request.ConfirmLabel,
            Style = (Style)FindResource(request.Danger ? "DangerButton" : "PrimaryButton"),
            Height = 38,
            Padding = new Thickness(18, 0, 18, 0),
        };
        AutomationProperties.SetName(confirm, request.ConfirmLabel);
        confirm.Click += (_, _) => FinishConfirm(true);

        ButtonsPanel.Children.Add(cancel);
        ButtonsPanel.Children.Add(confirm);

        ShowAnimated(cancel);
        return tcs.Task;
    }

    public Task<int?> ChooseAsync(ChooseRequest request)
    {
        _confirmTcs?.TrySetResult(false);
        _confirmTcs = null;
        _chooseTcs?.TrySetResult(null);
        var tcs = new TaskCompletionSource<int?>(TaskCreationOptions.RunContinuationsAsynchronously);
        _chooseTcs = tcs;

        PrepareHeader(request.Title, request.Intro, request.IconKey, false);
        BodyPanel.Children.Clear();
        ButtonsPanel.Children.Clear();

        for (var i = 0; i < request.Options.Count; i++)
        {
            var index = i;
            var option = request.Options[i];
            var button = new Button
            {
                Style = (Style)FindResource("OptionButtonStyle"),
                Margin = new Thickness(0, 10, 0, 0),
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
            };
            AutomationProperties.SetName(button, $"Choose {option.Title}");

            var content = new StackPanel();
            var head = new StackPanel { Orientation = Orientation.Horizontal };
            head.Children.Add(new TextBlock
            {
                Text = option.Title,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = (Brush)FindResource("TextBrush"),
                VerticalAlignment = VerticalAlignment.Center,
            });
            if (!string.IsNullOrWhiteSpace(option.Badge))
            {
                head.Children.Add(MakeBadge(option.Badge, option.IsDanger));
            }
            if (!string.IsNullOrWhiteSpace(option.Footnote))
            {
                head.Children.Add(MakeBadge(option.Footnote, false));
            }
            content.Children.Add(head);

            if (!string.IsNullOrWhiteSpace(option.Description))
            {
                content.Children.Add(new TextBlock
                {
                    Text = option.Description,
                    FontSize = 12.5,
                    TextWrapping = TextWrapping.Wrap,
                    LineHeight = 18,
                    Foreground = (Brush)FindResource("TextSecondaryBrush"),
                    Margin = new Thickness(0, 5, 0, 0),
                });
            }

            if (!string.IsNullOrWhiteSpace(option.Warning))
            {
                var warningRow = new Grid { Margin = new Thickness(0, 9, 0, 0) };
                warningRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                warningRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                var warnIcon = new Path
                {
                    Data = (Geometry)FindResource("IconLock"),
                    Width = 13,
                    Height = 13,
                    Stretch = Stretch.Uniform,
                    StrokeThickness = 1.7,
                    StrokeLineJoin = PenLineJoin.Round,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(0, 3, 0, 0),
                    Stroke = option.IsDanger ? (Brush)FindResource("RiskBrush") : (Brush)FindResource("TextSecondaryBrush"),
                };
                var warnText = new TextBlock
                {
                    Text = option.Warning,
                    FontSize = 12.5,
                    TextWrapping = TextWrapping.Wrap,
                    LineHeight = 18,
                    Margin = new Thickness(9, 0, 0, 0),
                    Foreground = option.IsDanger ? (Brush)FindResource("RiskSoftBrush") : (Brush)FindResource("TextSecondaryBrush"),
                };
                Grid.SetColumn(warnText, 1);
                warningRow.Children.Add(warnIcon);
                warningRow.Children.Add(warnText);
                content.Children.Add(warningRow);
            }

            button.Content = content;
            button.Click += (_, _) => FinishChoose(index);
            BodyPanel.Children.Add(button);
        }

        var cancel = new Button
        {
            Content = request.CancelLabel,
            Style = (Style)FindResource("QuietButton"),
            Height = 38,
        };
        AutomationProperties.SetName(cancel, request.CancelLabel);
        cancel.Click += (_, _) => { if (_chooseTcs is not null) FinishChoose(null); };
        ButtonsPanel.Children.Add(cancel);

        ShowAnimated(cancel);
        return tcs.Task;
    }

    public async Task<Exception?> RunProgressAsync(string title, string intro, string iconKey, Func<IProgress<string>, CancellationToken, Task> work)
    {
        _confirmTcs?.TrySetResult(false);
        _confirmTcs = null;
        _chooseTcs?.TrySetResult(null);
        _chooseTcs = null;
        _isProgress = true;
        var cts = new CancellationTokenSource();
        _progressCts = cts;
        _progressCancelButton = null;

        PrepareHeader(title, intro, iconKey, false);
        BodyPanel.Children.Clear();
        ButtonsPanel.Children.Clear();

        var status = new TextBlock
        {
            Text = "Working…",
            FontSize = 13,
            Foreground = (Brush)FindResource("TextSecondaryBrush"),
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 19,
            Margin = new Thickness(0, 14, 0, 0),
        };
        _progressText = status;
        BodyPanel.Children.Add(status);

        var inner = new Border
        {
            Width = 72,
            Height = 3,
            CornerRadius = new CornerRadius(2),
            Background = (Brush)FindResource("AccentBrush"),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        var translate = new TranslateTransform(-72, 0);
        inner.RenderTransform = translate;
        var track = new Border
        {
            Height = 3,
            CornerRadius = new CornerRadius(2),
            Background = new SolidColorBrush(Color.FromRgb(0x2A, 0x2A, 0x2A)),
            Margin = new Thickness(0, 18, 0, 1),
            ClipToBounds = true,
            Child = inner,
        };
        track.Loaded += (_, _) =>
        {
            var distance = Math.Max(1, track.ActualWidth);
            translate.BeginAnimation(
                TranslateTransform.XProperty,
                new DoubleAnimation(-72, distance, TimeSpan.FromMilliseconds(1100))
                {
                    RepeatBehavior = RepeatBehavior.Forever,
                    EasingFunction = Motion.Ease,
                });
        };
        BodyPanel.Children.Add(track);

        var cancel = new Button
        {
            Content = "Cancel",
            Style = (Style)FindResource("QuietButton"),
            Height = 38,
        };
        AutomationProperties.SetName(cancel, "Cancel");
        cancel.Click += (_, _) => RequestCancel();
        _progressCancelButton = cancel;
        ButtonsPanel.Children.Add(cancel);

        ShowAnimated(cancel);

        Exception? error = null;
        try
        {
            var progress = new Progress<string>(text => status.Text = text);
            await work(progress, cts.Token);
        }
        catch (Exception ex)
        {
            error = ex;
        }
        finally
        {
            _isProgress = false;
            _progressText = null;
            _progressCancelButton = null;
            _progressCts = null;
            cts.Dispose();
            HideAnimated();
        }

        return error;
    }

    /// <summary>Asks the running work to stop. The dialog closes when the work returns.</summary>
    private void RequestCancel()
    {
        if (!_isProgress || _progressCts is null || _progressCts.IsCancellationRequested)
        {
            return;
        }

        _progressCts.Cancel();
        if (_progressText is not null)
        {
            _progressText.Text = "Cancelling…";
        }
        if (_progressCancelButton is not null)
        {
            _progressCancelButton.IsEnabled = false;
            _progressCancelButton.Content = "Cancelling…";
        }
    }

    /// <summary>Closes the dialog. A confirm resolves to false, a chooser to null, and running work is cancelled.</summary>
    public void Close()
    {
        if (_isProgress)
        {
            RequestCancel();
            return;
        }
        if (_confirmTcs is not null)
        {
            FinishConfirm(false);
            return;
        }
        if (_chooseTcs is not null)
        {
            FinishChoose(null);
            return;
        }
        HideAnimated();
    }

    private void FinishConfirm(bool result)
    {
        var tcs = _confirmTcs;
        _confirmTcs = null;
        HideAnimated();
        tcs?.TrySetResult(result);
    }

    private void FinishChoose(int? index)
    {
        var tcs = _chooseTcs;
        _chooseTcs = null;
        HideAnimated();
        tcs?.TrySetResult(index);
    }

    private void PrepareHeader(string title, string intro, string iconKey, bool danger)
    {
        HeaderIcon.Data = IconLibrary.Get(iconKey);
        HeaderIcon.Stroke = danger ? (Brush)FindResource("RiskBrush") : (Brush)FindResource("TextBrush");
        HeaderChip.Background = danger ? (Brush)FindResource("RiskSurfaceBrush") : (Brush)FindResource("ChipBrush");
        HeaderChip.BorderBrush = danger ? (Brush)FindResource("RiskBorderBrush") : (Brush)FindResource("CardBorderBrush");
        TitleText.Text = title;
        IntroText.Text = intro;
        IntroText.Visibility = string.IsNullOrWhiteSpace(intro) ? Visibility.Collapsed : Visibility.Visible;
    }

    private Border MakeBadge(string text, bool danger)
    {
        return new Border
        {
            Background = danger ? (Brush)FindResource("RiskSurfaceBrush") : new SolidColorBrush(Color.FromRgb(0x25, 0x25, 0x25)),
            BorderBrush = danger ? (Brush)FindResource("RiskBorderBrush") : Brushes.Transparent,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(7, 3, 7, 3),
            Margin = new Thickness(9, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = text,
                FontSize = 12,
                FontWeight = FontWeights.Medium,
                Foreground = danger ? (Brush)FindResource("RiskSoftBrush") : new SolidColorBrush(Color.FromRgb(0xD6, 0xD6, 0xD6)),
            },
        };
    }

    private void Fit()
    {
        if (ActualHeight > 0)
        {
            Dialog.MaxHeight = Math.Max(320, Math.Min(680, ActualHeight - 72));
        }
    }

    private void ShowAnimated(FrameworkElement? focusTarget)
    {
        _closing = false;
        _previousFocus = Keyboard.FocusedElement;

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

        Fit();
        Visibility = Visibility.Visible;
        focusTarget?.Focus();

        var ease = Motion.Ease;
        Scrim.BeginAnimation(OpacityProperty, new DoubleAnimation(1, Motion.Quick) { EasingFunction = ease });
        Dialog.BeginAnimation(OpacityProperty, new DoubleAnimation(1, Motion.Quick) { EasingFunction = ease });
        DialogScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1, Motion.Normal) { EasingFunction = ease });
        DialogScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1, Motion.Normal) { EasingFunction = ease });
        DialogTranslate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, Motion.Normal) { EasingFunction = ease });
    }

    private void HideAnimated()
    {
        if (_closing || Visibility != Visibility.Visible)
        {
            return;
        }

        _closing = true;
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

    private void OnScrimMouseDown(object sender, MouseButtonEventArgs e) => Close();

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();
}
