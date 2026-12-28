using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using AuroraTweakingUtility.Services;

namespace AuroraTweakingUtility.Views;

/// <summary>One row in the Home lists: applied tweaks or backups.</summary>
public sealed class OverlayRow
{
    public required string Title { get; init; }
    public string Subtitle { get; init; } = string.Empty;
    public string IconKey { get; init; } = "sliders";
    public string ActionLabel { get; init; } = string.Empty;
    public Func<Task>? Action { get; init; }
}

/// <summary>
/// Modal list used from Home: the applied tweaks (each can be restored) and the backups
/// (restore points and registry backups, named with their date and time).
/// </summary>
public partial class RecordsOverlay : UserControl
{
    private Func<IReadOnlyList<OverlayRow>>? _rows;
    private string _emptyText = string.Empty;
    private bool _closing;
    private IInputElement? _previousFocus;

    public RecordsOverlay()
    {
        InitializeComponent();
        SizeChanged += (_, _) => Fit();
    }

    public bool IsOpen => Visibility == Visibility.Visible && !_closing;

    public void Open(string title, string intro, string iconKey, string emptyText, Func<IReadOnlyList<OverlayRow>> rows)
    {
        _closing = false;
        _rows = rows;
        _emptyText = emptyText;

        HeaderIcon.Data = Models.IconLibrary.Get(iconKey);
        TitleText.Text = title;
        IntroText.Text = intro;
        IntroText.Visibility = string.IsNullOrWhiteSpace(intro) ? Visibility.Collapsed : Visibility.Visible;

        _previousFocus = Keyboard.FocusedElement;
        Fit();
        Refresh();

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

        Visibility = Visibility.Visible;
        CloseButton.Focus();

        var ease = Motion.Ease;
        Scrim.BeginAnimation(OpacityProperty, new DoubleAnimation(1, Motion.Quick) { EasingFunction = ease });
        Dialog.BeginAnimation(OpacityProperty, new DoubleAnimation(1, Motion.Quick) { EasingFunction = ease });
        DialogScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1, Motion.Normal) { EasingFunction = ease });
        DialogScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1, Motion.Normal) { EasingFunction = ease });
        DialogTranslate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, Motion.Normal) { EasingFunction = ease });
    }

    /// <summary>Rebuilds the rows from the latest data, for example after a restore.</summary>
    public void Refresh()
    {
        if (_rows is null)
        {
            return;
        }

        RowsPanel.Children.Clear();
        var rows = _rows();
        if (rows.Count == 0)
        {
            RowsPanel.Children.Add(new TextBlock
            {
                Text = _emptyText,
                FontSize = 13,
                Foreground = (Brush)FindResource("TextSecondaryBrush"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(2, 10, 2, 8),
            });
            return;
        }

        for (var i = 0; i < rows.Count; i++)
        {
            RowsPanel.Children.Add(BuildRow(rows[i], i == 0));
        }
    }

    private FrameworkElement BuildRow(OverlayRow row, bool first)
    {
        var root = new StackPanel();
        var grid = new Grid { Margin = new Thickness(0, first ? 0 : 10, 0, 10) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var chip = new Border
        {
            Width = 30,
            Height = 30,
            CornerRadius = new CornerRadius(8),
            Background = (Brush)FindResource("ChipBrush"),
            BorderBrush = (Brush)FindResource("CardBorderBrush"),
            BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Top,
            Child = new Path
            {
                Data = Models.IconLibrary.Get(row.IconKey),
                Width = 14,
                Height = 14,
                Stretch = Stretch.Uniform,
                Stroke = (Brush)FindResource("TextSecondaryBrush"),
                StrokeThickness = 1.7,
                StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
        grid.Children.Add(chip);

        var texts = new StackPanel { Margin = new Thickness(11, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
        texts.Children.Add(new TextBlock
        {
            Text = row.Title,
            FontSize = 13.5,
            FontWeight = FontWeights.Medium,
            Foreground = (Brush)FindResource("TextBrush"),
            TextWrapping = TextWrapping.Wrap,
        });
        if (!string.IsNullOrWhiteSpace(row.Subtitle))
        {
            texts.Children.Add(new TextBlock
            {
                Text = row.Subtitle,
                FontSize = 12,
                Foreground = (Brush)FindResource("TextSecondaryBrush"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 3, 0, 0),
            });
        }
        Grid.SetColumn(texts, 1);
        grid.Children.Add(texts);

        if (!string.IsNullOrWhiteSpace(row.ActionLabel) && row.Action is not null)
        {
            var action = new Button
            {
                Content = row.ActionLabel,
                Style = (Style)FindResource("SubtleButton"),
                Height = 32,
                Padding = new Thickness(12, 0, 12, 0),
                VerticalAlignment = VerticalAlignment.Center,
            };
            AutomationProperties.SetName(action, row.ActionLabel + " " + row.Title);
            action.Click += async (_, _) =>
            {
                action.IsEnabled = false;
                try
                {
                    await row.Action();
                }
                finally
                {
                    if (IsOpen)
                    {
                        Refresh();
                    }
                }
            };
            Grid.SetColumn(action, 2);
            grid.Children.Add(action);
        }

        root.Children.Add(grid);
        root.Children.Add(new Border
        {
            Height = 1,
            Background = (Brush)FindResource("HairlineBrush"),
        });
        return root;
    }

    public void Close()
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

    private void Fit()
    {
        if (ActualHeight > 0)
        {
            Dialog.MaxHeight = Math.Max(320, Math.Min(680, ActualHeight - 72));
        }
    }

    private void OnScrimMouseDown(object sender, MouseButtonEventArgs e) => Close();

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();
}
