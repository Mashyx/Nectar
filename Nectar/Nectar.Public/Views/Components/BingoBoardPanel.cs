using Avalonia;
using Avalonia.Controls;

namespace Nectar.Public.Views.Components;

/// <summary>Arranges a bingo board as a grid of banner-shaped tiles that fits its available area.</summary>
public sealed class BingoBoardPanel : Panel
{
    public static readonly StyledProperty<int> BoardSizeProperty =
        AvaloniaProperty.Register<BingoBoardPanel, int>(nameof(BoardSize));

    private const double TileRatio = 460d / 215d;
    private const double TileGap = 10;

    static BingoBoardPanel()
    {
        AffectsMeasure<BingoBoardPanel>(BoardSizeProperty);
        AffectsArrange<BingoBoardPanel>(BoardSizeProperty);
    }

    public int BoardSize
    {
        get => GetValue(BoardSizeProperty);
        set => SetValue(BoardSizeProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        Size boardSize = GetBoardSize(availableSize);
        Size tileSize = GetTileContentSize(boardSize);

        foreach (Control child in Children)
            child.Measure(tileSize);

        return boardSize;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (BoardSize <= 0)
            return finalSize;

        Size boardSize = GetBoardSize(finalSize);
        double tileWidth = boardSize.Width / BoardSize;
        double tileHeight = boardSize.Height / BoardSize;
        double left = (finalSize.Width - boardSize.Width) / 2;
        double top = (finalSize.Height - boardSize.Height) / 2;

        for (int index = 0; index < Children.Count; index++)
        {
            int column = index % BoardSize;
            int row = index / BoardSize;
            Children[index].Arrange(new Rect(
                left + column * tileWidth + TileGap / 2,
                top + row * tileHeight + TileGap / 2,
                Math.Max(0, tileWidth - TileGap),
                Math.Max(0, tileHeight - TileGap)));
        }

        return finalSize;
    }

    private Size GetBoardSize(Size availableSize)
    {
        if (BoardSize <= 0)
            return default;

        double width = double.IsFinite(availableSize.Width) ? availableSize.Width : 900;
        double height = double.IsFinite(availableSize.Height) ? availableSize.Height : double.PositiveInfinity;
        double maxWidthFromHeight = double.IsPositiveInfinity(height)
            ? double.PositiveInfinity
            : Math.Max(0, height - BoardSize * TileGap) * TileRatio + BoardSize * TileGap;
        width = Math.Max(0, Math.Min(width, maxWidthFromHeight));
        if (width < BoardSize * TileGap)
            return default;

        return new Size(
            width,
            (width - BoardSize * TileGap) / TileRatio + BoardSize * TileGap);
    }

    private Size GetTileContentSize(Size boardSize)
    {
        if (BoardSize <= 0)
            return default;

        double tileWidth = Math.Max(0, boardSize.Width / BoardSize - TileGap);
        double tileHeight = Math.Max(0, boardSize.Height / BoardSize - TileGap);
        return new Size(tileWidth, tileHeight);
    }
}
