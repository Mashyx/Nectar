using Nectar.Services.Bingo.Rules;

namespace Nectar.Services.Bingo.Boards;

/// <summary>
/// A shareable bingo board: its categories and their rules, without any games. Once made, a template does not change;
/// players only add games to it in their own <see cref="BingoSave"/>.
/// </summary>
public sealed class BingoTemplate
{
    public const string FormatName = "nectar-bingo-template";
    public const int CurrentFormatVersion = 1;

    public string Format { get; init; } = FormatName;
    public int FormatVersion { get; init; } = CurrentFormatVersion;

    /// <summary>Stays the same wherever the board is shared, so the same board is recognised when imported again.</summary>
    public Guid Id { get; init; } = Guid.NewGuid();

    public required string Title { get; init; }
    public string? Author { get; init; }
    public string? Description { get; init; }

    /// <summary>The number of rows, which is also the number of columns.</summary>
    public required int Size { get; init; }

    /// <summary>When the bingo starts for everyone; "before the bingo" means before this. Null: when the player imports it.</summary>
    public DateTimeOffset? StartsAt { get; init; }

    public DateTimeOffset? EndsAt { get; init; }

    /// <summary>The cells row by row, left to right; there are <see cref="Size"/> × <see cref="Size"/> of them.</summary>
    public required IReadOnlyList<BingoTemplateCell> Cells { get; init; }
}

public sealed class BingoTemplateCell
{
    /// <summary>Identifies the cell within its board; saves refer to cells by it.</summary>
    public required string Id { get; init; }

    public required string Title { get; init; }
    public string? Description { get; init; }

    /// <summary>The rule Nectar checks the cell's game with, or null when the player confirms the cell by hand.</summary>
    public IBingoRule? Rule { get; init; }
}
