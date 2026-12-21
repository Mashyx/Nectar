using Nectar.Services.Bingo.Rules;

namespace Nectar.Public.Models;

/// <summary>Describes a bingo rule in one sentence for players.</summary>
public static class BingoRuleText
{
    public static string Describe(IBingoRule? rule) => rule switch
    {
        null => "Custom rule: you decide.",
        TagRule { Tags.Count: 0 } => "Has one of the store tags you name.",
        TagRule tagRule => $"Store tag: {JoinAlternatives(tagRule.Tags)}",
        ReleaseYearRule { FromYear: var from, ToYear: var to } when from == to => $"Released in {from}.",
        ReleaseYearRule yearRule => $"Released between {yearRule.FromYear} and {yearRule.ToYear}.",
        TitleStartsWithRule { Text: null } => "The title starts with the first letter of your Steam name.",
        TitleStartsWithRule titleRule => $"The title starts with the first letter of \"{titleRule.Text}\".",
        NewDeveloperOrPublisherRule => "The first game you play from its developer or publisher.",
        StartedButUnfinishedRule => "Started before the bingo but not finished, going by its achievements.",
        AlwaysRule => "Free space: any game counts.",
        RandomGameRule => "Random game: Nectar rolls one for you, and you can roll again.",
        AnyOfRule anyOfRule => "One of: " + string.Join(" Or: ", anyOfRule.Rules.Select(Describe)),
        AllOfRule allOfRule => "All of: " + string.Join(" And: ", allOfRule.Rules.Select(Describe)),
        _ => "Checked by Nectar."
    };

    private static string JoinAlternatives(IEnumerable<string> values)
    {
        List<string> list = values.ToList();
        return list.Count <= 1
            ? string.Concat(list)
            : $"{string.Join(", ", list.Take(list.Count - 1))} or {list[^1]}";
    }
}
