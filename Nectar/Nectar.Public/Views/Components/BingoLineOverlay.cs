using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Nectar.Public.Models;

namespace Nectar.Public.Views.Components;

/// <summary>
/// Draws a yellow highlight around every finished row and column of a board, and a line over every finished diagonal.
/// It lies on top of the board's grid, which it matches in size, and does not take clicks.
/// </summary>
public sealed class BingoLineOverlay : Control
{
    public static readonly StyledProperty<int> SizeProperty =
        AvaloniaProperty.Register<BingoLineOverlay, int>(nameof(Size));

    public static readonly StyledProperty<IReadOnlyList<BingoLine>?> LinesProperty =
        AvaloniaProperty.Register<BingoLineOverlay, IReadOnlyList<BingoLine>?>(nameof(Lines));

    static BingoLineOverlay()
    {
        AffectsRender<BingoLineOverlay>(SizeProperty, LinesProperty);
    }

    public BingoLineOverlay()
    {
        IsHitTestVisible = false;
    }

    /// <summary>The number of cells along one side of the board.</summary>
    public int Size
    {
        get => GetValue(SizeProperty);
        set => SetValue(SizeProperty, value);
    }

    public IReadOnlyList<BingoLine>? Lines
    {
        get => GetValue(LinesProperty);
        set => SetValue(LinesProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        if (Size <= 0 || Lines is not { Count: > 0 } lines || Bounds.Width <= 0 || Bounds.Height <= 0)
            return;

        Color accent = this.TryFindResource("AccentColor", ActualThemeVariant, out object? value) && value is Color color
            ? color
            : Color.Parse("#F7C51E");

        IBrush fill = new SolidColorBrush(accent, 0.12);
        Pen outline = new(new SolidColorBrush(accent), 3);
        Pen diagonal = new(new SolidColorBrush(accent, 0.85), 5, lineCap: PenLineCap.Round);

        double cellWidth = Bounds.Width / Size;
        double cellHeight = Bounds.Height / Size;

        foreach (BingoLine line in lines)
        {
            switch (line.Kind)
            {
                case BingoLineKind.Row:
                    context.DrawRectangle(fill, outline,
                        new Rect(0, line.Index * cellHeight, Bounds.Width, cellHeight).Deflate(2), 14, 14);
                    break;

                case BingoLineKind.Column:
                    context.DrawRectangle(fill, outline,
                        new Rect(line.Index * cellWidth, 0, cellWidth, Bounds.Height).Deflate(2), 14, 14);
                    break;

                case BingoLineKind.Diagonal:
                    context.DrawLine(diagonal,
                        new Point(cellWidth / 2, cellHeight / 2),
                        new Point(Bounds.Width - cellWidth / 2, Bounds.Height - cellHeight / 2));
                    break;

                case BingoLineKind.AntiDiagonal:
                    context.DrawLine(diagonal,
                        new Point(Bounds.Width - cellWidth / 2, cellHeight / 2),
                        new Point(cellWidth / 2, Bounds.Height - cellHeight / 2));
                    break;
            }
        }
    }
}
