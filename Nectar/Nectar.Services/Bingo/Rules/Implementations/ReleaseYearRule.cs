using Nectar.Domain.Models;

namespace Nectar.Services.Bingo.Rules;

/// <summary>The game is out and was released between two years, both included.</summary>
public class ReleaseYearRule : IBingoRule
{
    public ReleaseYearRule(int fromYear, int toYear)
    {
        FromYear = fromYear;
        ToYear = toYear;
    }

    public int FromYear { get; }
    public int ToYear { get; }

    public async Task<bool> IsCompletedAsync(BingoRuleContext context, CancellationToken cancellationToken = default)
    {
        StoreItem item = await context.SteamApi.GetStoreItem(context.Game.AppId);
        
        if (item.IsComingSoon || item.ReleaseDate is not { } releaseDate)
            return false;

        int releaseYear = releaseDate.UtcDateTime.Year;
        return releaseYear >= FromYear && releaseYear <= ToYear;
    }
}
