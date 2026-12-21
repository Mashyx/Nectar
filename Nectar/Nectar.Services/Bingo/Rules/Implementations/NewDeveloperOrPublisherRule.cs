using Nectar.Domain.Models;

namespace Nectar.Services.Bingo.Rules;

/// <summary>
/// No other game the player has played shares a developer or publisher with this game.
/// "Played" means playtime on Steam; games played elsewhere are not known.
/// </summary>
public class NewDeveloperOrPublisherRule : IBingoRule
{
    public async Task<bool> IsCompletedAsync(BingoRuleContext context, CancellationToken cancellationToken = default)
    {
        HashSet<string> companies = GetCompanies(await context.SteamApi.GetStoreItem(context.Game.AppId));
        
        if (companies.Count == 0)
            return false;

        List<uint> otherPlayedGames = (await context.GetLibraryAsync())
            .Where(game => game.AppId != context.Game.AppId && game.PlaytimeInMinutes > 0)
            .Select(game => game.AppId)
            .ToList();

        // One batched request for every played game, instead of one request per game.
        IReadOnlyDictionary<uint, StoreItem> otherItems =
            await context.SteamApi.GetStoreItems(otherPlayedGames, cancellationToken);

        return !otherItems.Values.Any(item => GetCompanies(item).Overlaps(companies));
    }

    private static HashSet<string> GetCompanies(StoreItem item) =>
        item.Developers
            .Concat(item.Publishers)
            .Select(company => company.Trim())
            .Where(company => company.Length > 0)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
}
