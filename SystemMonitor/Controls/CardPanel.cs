using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace SystemMonitor.Controls;

/// <summary>
/// Lays cards out in equal columns. A last card that would sit alone on its row is stretched
/// across it, so hiding or showing metrics never leaves a hole.
/// </summary>
public sealed class CardPanel : Panel
{
    public static readonly DependencyProperty ColumnsProperty = DependencyProperty.Register(
        nameof(Columns),
        typeof(int),
        typeof(CardPanel),
        new FrameworkPropertyMetadata(1, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public int Columns
    {
        get => (int)GetValue(ColumnsProperty);
        set => SetValue(ColumnsProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var cards = VisibleCards();
        var columnWidth = availableSize.Width / Columns;
        var rowHeight = 0d;
        for (var i = 0; i < cards.Length; i++)
        {
            cards[i].Measure(new Size(columnWidth * Span(i, cards.Length), double.PositiveInfinity));
            rowHeight = Math.Max(rowHeight, cards[i].DesiredSize.Height);
        }

        var rows = (cards.Length + Columns - 1) / Columns;
        var width = double.IsInfinity(availableSize.Width)
            ? cards.Select(card => card.DesiredSize.Width).DefaultIfEmpty().Max() * Columns
            : availableSize.Width;
        return new Size(width, rowHeight * rows);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var cards = VisibleCards();
        var columnWidth = finalSize.Width / Columns;
        var rowHeight = cards.Select(card => card.DesiredSize.Height).DefaultIfEmpty().Max();
        for (var i = 0; i < cards.Length; i++)
        {
            cards[i].Arrange(new Rect(
                columnWidth * (i % Columns),
                rowHeight * (i / Columns),
                columnWidth * Span(i, cards.Length),
                rowHeight));
        }

        return finalSize;
    }

    private UIElement[] VisibleCards() =>
        InternalChildren.Cast<UIElement>().Where(child => child.Visibility != Visibility.Collapsed).ToArray();

    private int Span(int index, int count) => index == count - 1 ? Columns - (index % Columns) : 1;
}
