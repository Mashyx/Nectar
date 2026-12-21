namespace Nectar.Public.Models;

public enum BingoLineKind
{
    Row,
    Column,

    /// <summary>From the top left to the bottom right.</summary>
    Diagonal,

    /// <summary>From the top right to the bottom left.</summary>
    AntiDiagonal
}

/// <summary>A row, column or diagonal of a board. <paramref name="Index"/> is the row or column; unused for diagonals.</summary>
public readonly record struct BingoLine(BingoLineKind Kind, int Index);
