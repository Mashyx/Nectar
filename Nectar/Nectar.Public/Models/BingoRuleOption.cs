namespace Nectar.Public.Models;

public enum BingoRuleKind
{
    Manual,
    Tags,
    ReleaseYear,
    TitleStartsWithPlayerName,
    NewDeveloperOrPublisher,
    StartedButUnfinished,
    Always,
    RandomGame
}

/// <summary>A kind of rule a board maker can pick for a cell, with the text the picker shows for it.</summary>
public sealed record BingoRuleOption(BingoRuleKind Kind, string Title, string Explanation)
{
    public static IReadOnlyList<BingoRuleOption> All { get; } =
    [
        new(BingoRuleKind.Manual, "Custom rule (you decide)",
            "A rule Nectar cannot check, such as a game a friend recommended. You pick any game you think fits; Nectar only tracks its achievements."),
        new(BingoRuleKind.Tags, "Has a store tag",
            "The game has at least one of the store tags you list, such as Horror or Cozy. Tags are chosen by Steam players, so they are not always complete."),
        new(BingoRuleKind.ReleaseYear, "Released between years",
            "The game is out and was released in one of these years."),
        new(BingoRuleKind.TitleStartsWithPlayerName, "Title starts with the player's initial",
            "The title starts with the same letter as the player's Steam name."),
        new(BingoRuleKind.NewDeveloperOrPublisher, "First game from its developer or publisher",
            "The player has no playtime in another game from the same developer or publisher."),
        new(BingoRuleKind.StartedButUnfinished, "Started before the bingo, not finished",
            "At least one achievement, but not all, was unlocked before the bingo started."),
        new(BingoRuleKind.Always, "Any game (free space)",
            "Every game counts."),
        new(BingoRuleKind.RandomGame, "Random game",
            "Nectar rolls a game for you from your unfinished games, and you can roll again until you like it.")
    ];

    public static BingoRuleOption Get(BingoRuleKind kind) => All.First(option => option.Kind == kind);

    public override string ToString() => Title;
}
