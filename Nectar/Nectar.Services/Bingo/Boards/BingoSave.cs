using System.Text.Json.Serialization;
using Nectar.Services.Bingo.Rules;

namespace Nectar.Services.Bingo.Boards;

/// <summary>
/// A player's progress on a board: a copy of the board's template, which stays as it was imported,
/// and the games the player put on its cells.
/// </summary>
public sealed class BingoSave
{
    public const string FormatName = "nectar-bingo-save";
    public const int CurrentFormatVersion = 1;

    public string Format { get; init; } = FormatName;
    public int FormatVersion { get; init; } = CurrentFormatVersion;

    public required DateTimeOffset ImportedAt { get; init; }

    /// <summary>The SteamID64 of the account this progress belongs to, written as text so no reader rounds it.</summary>
    public required string SteamId { get; init; }

    public required BingoTemplate Template { get; init; }

    /// <summary>The name for name based rules, such as a first name. Null: the Steam profile name.</summary>
    public string? PlayerName { get; set; }

    /// <summary>When the player last opened the board, so Nectar can open it again next time.</summary>
    public DateTimeOffset? LastOpenedAt { get; set; }

    /// <summary>Only the cells that have a game; empty cells are left out.</summary>
    public List<BingoSaveCell> Cells { get; init; } = [];

    /// <summary>The moment "before the bingo" refers to: the board's start, or when it was imported.</summary>
    [JsonIgnore]
    public DateTimeOffset BingoStartedAt => Template.StartsAt ?? ImportedAt;

    public BingoSaveCell? FindCell(string cellId) =>
        Cells.FirstOrDefault(cell => cell.CellId == cellId);

    /// <summary>Puts a game on a cell, replacing any game that was there and its result.</summary>
    public BingoSaveCell AssignGame(string cellId, uint appId, string title)
    {
        BingoTemplateCell templateCell = GetTemplateCell(cellId);

        Cells.RemoveAll(cell => cell.CellId == templateCell.Id);
        BingoSaveCell cell = new()
        {
            CellId = templateCell.Id,
            Game = new BingoSaveGame { AppId = appId, Title = title },
            AssignedAt = DateTimeOffset.UtcNow
        };
        Cells.Add(cell);
        return cell;
    }

    public void ClearGame(string cellId) =>
        Cells.RemoveAll(cell => cell.CellId == cellId);

    public BingoTemplateCell GetTemplateCell(string cellId) =>
        Template.Cells.FirstOrDefault(cell => cell.Id == cellId)
        ?? throw new ArgumentException($"The board has no cell '{cellId}'.", nameof(cellId));
}

public sealed class BingoSaveCell
{
    public required string CellId { get; init; }
    public required BingoSaveGame Game { get; init; }
    public required DateTimeOffset AssignedAt { get; init; }

    /// <summary>The player chose to let this game count even when it has none of the tags of the cell's tag rule.</summary>
    public bool AllowsOtherTags { get; set; }

    /// <summary>The game did not have the rule's tags at the last check, and counts because the player allowed that.</summary>
    public bool TagsOverridden { get; set; }

    /// <summary>
    /// The last outcome of the cell's rule (<see cref="BingoRuleResult.NoRule"/> for a cell without one), kept so
    /// the board shows at once; cells are checked again later. Null: not checked yet.
    /// </summary>
    public BingoRuleResult? Result { get; set; }

    public DateTimeOffset? CheckedAt { get; set; }

    /// <summary>The game's unlocked achievements at the last check, when the game met the rule.</summary>
    public int? UnlockedAchievements { get; set; }

    /// <summary>The game's number of achievements at the last check, when the game met the rule.</summary>
    public int? TotalAchievements { get; set; }

    /// <summary>The minutes the game was played at the last check, from the Steam library.</summary>
    public int? PlaytimeInMinutes { get; set; }

    [JsonIgnore]
    public bool MeetsRule => Result is BingoRuleResult.Completed or BingoRuleResult.NoRule;

    [JsonIgnore]
    public bool IsFullyUnlocked => TotalAchievements > 0 && UnlockedAchievements >= TotalAchievements;

    /// <summary>A game can be put on a cell at any playtime, but only counts as done once it was played this long.</summary>
    public const int MinimumPlaytimeInMinutes = 3 * 60;

    [JsonIgnore]
    public bool HasEnoughPlaytime => PlaytimeInMinutes >= MinimumPlaytimeInMinutes;

    /// <summary>
    /// A cell counts as done once its game meets the rule, every achievement of the game is unlocked
    /// and the game was played for at least three hours.
    /// </summary>
    [JsonIgnore]
    public bool IsCompleted => MeetsRule && IsFullyUnlocked && HasEnoughPlaytime;
}

public sealed class BingoSaveGame
{
    public required uint AppId { get; init; }

    /// <summary>Kept so the board can show the game without asking Steam.</summary>
    public required string Title { get; init; }
}
