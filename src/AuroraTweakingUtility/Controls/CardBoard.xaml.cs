using System.Windows;
using System.Windows.Controls;
using AuroraTweakingUtility.Models;

namespace AuroraTweakingUtility.Controls;

public sealed class CardRow
{
    public required IReadOnlyList<TweakCard> Cards { get; init; }
    public required int Columns { get; init; }
}

/// <summary>
/// Shows tweak cards in a reflowing grid. Rows are virtualized: only the rows in view exist,
/// so a page with hundreds of cards opens instantly and tab switches stay smooth.
/// </summary>
public partial class CardBoard : UserControl
{
    private const double Gap = 12;
    private const double MinCardWidth = 288;
    private const int MaxColumns = 4;

    private IReadOnlyList<TweakCard> _cards = Array.Empty<TweakCard>();
    private int _columns;

    public event Action<TweakCard>? CardActivated;
    public event Action<TweakCard>? ToggleRequested;

    public CardBoard()
    {
        InitializeComponent();
        List.SizeChanged += OnListSizeChanged;
    }

    public void SetCards(IReadOnlyList<TweakCard> cards)
    {
        _cards = cards;
        _columns = 0;
        Rebuild();
    }

    public void ScrollToTop()
    {
        if (List.Items.Count > 0)
        {
            List.ScrollIntoView(List.Items[0]);
        }
    }

    private void OnListSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (ComputeColumns(List.ActualWidth) != _columns)
        {
            Rebuild();
        }
    }

    private static int ComputeColumns(double width)
    {
        if (double.IsNaN(width) || width <= 0)
        {
            width = 900;
        }
        var columns = (int)Math.Floor((width + Gap) / (MinCardWidth + Gap));
        return Math.Clamp(columns, 1, MaxColumns);
    }

    private void Rebuild()
    {
        var columns = ComputeColumns(List.ActualWidth);
        _columns = columns;
        var rows = new List<CardRow>();
        for (var index = 0; index < _cards.Count; index += columns)
        {
            var row = new List<TweakCard>(columns);
            for (var i = index; i < Math.Min(index + columns, _cards.Count); i++)
            {
                row.Add(_cards[i]);
            }
            rows.Add(new CardRow { Cards = row, Columns = columns });
        }
        List.ItemsSource = rows;
    }

    private void OnCardActivated(object? sender, EventArgs e)
    {
        if (sender is TweakCardView view && view.DataContext is TweakCard card)
        {
            CardActivated?.Invoke(card);
        }
    }

    private void OnToggleRequested(object? sender, EventArgs e)
    {
        if (sender is TweakCardView view && view.DataContext is TweakCard card)
        {
            ToggleRequested?.Invoke(card);
        }
    }
}
