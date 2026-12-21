using Nectar.Services.Bingo.Rules;

namespace Nectar.Public.Models;

/// <summary>Describes a bingo rule in one sentence for players.</summary>
public static class BingoRuleText
{
    public static string Describe(IBingoRule? rule) => rule switch
    {
        null => "Nectar does not check this category; pick a game that fits.",
        TagRule { Tags.Count: 0 } => "Has one of the store tags you name.",
        TagRule tagRule => $"Has the store tag {JoinAlternatives(tagRule.Tags.Select(tag => $"\"{tag}\""))}.",
        ReleaseYearRule { FromYear: var from, ToYear: var to } when from == to => $"Released in {from}.",
        ReleaseYearRule yearRule => $"Released between {yearRule.FromYear} and {yearRule.ToYear}.",
        TitleStartsWithRule { Text: null } => "The title starts with the first letter of your Steam name.",
        TitleStartsWithRule titleRule => $"The title starts with the first letter of \"{titleRule.Text}\".",
        NewDeveloperOrPublisherRule => "The first game you play from its developer or publisher.",
        StartedButUnfinishedRule => "Started before the bingo but not finished, going by its achievements.",
        AlwaysRule => "Any game counts.",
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
