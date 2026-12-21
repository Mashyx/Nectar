using Nectar.Domain.Models;
using Nectar.Services.Steam.API;

namespace Nectar.Services.Bingo.Rules;

public class BingoRuleEngine
{
    // Rules that need achievements make one request per game, so only a few run at the same time.
    private const int MaximumParallelChecks = 6;

    private readonly ISteamApi _steamApi;

    public BingoRuleEngine(ISteamApi steamApi)
    {
        _steamApi = steamApi;
    }

    public async Task<BingoRuleResult> CheckAsync(
        IBingoRule? rule,
        Game game,
        DateTimeOffset bingoStartedAt,
        string? playerName = null,
        CancellationToken cancellationToken = default)
    {
        if (rule is null)
            return BingoRuleResult.NoRule;

        return await CheckAsync(rule, new BingoRuleContext(game, bingoStartedAt, _steamApi, playerName), cancellationToken);
    }

    /// <summary>
    /// Returns the games that meet the rule, in the order they were given. Games whose check fails are left out.
    /// The store data of every game is fetched first in a few batched requests, so the checks find it in memory.
    /// </summary>
    public async Task<IReadOnlyList<Game>> FindMatchingGamesAsync(
        IBingoRule rule,
        IReadOnlyList<Game> games,
        DateTimeOffset bingoStartedAt,
        string? playerName = null,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<Game> library = await _steamApi.GetUserLibrary();
        await _steamApi.GetStoreItems(games.Select(game => game.AppId).ToList(), cancellationToken);

        bool[] matches = new bool[games.Count];
        await Parallel.ForEachAsync(
            Enumerable.Range(0, games.Count),
            new ParallelOptions { MaxDegreeOfParallelism = MaximumParallelChecks, CancellationToken = cancellationToken },
            async (index, token) =>
            {
                BingoRuleContext context = new(games[index], bingoStartedAt, _steamApi, playerName, library);
                matches[index] = await CheckAsync(rule, context, token) == BingoRuleResult.Completed;
            });

        return games.Where((_, index) => matches[index]).ToList();
    }

    /// <summary>How many of a game's achievements the player has unlocked, out of how many.</summary>
    /// <summary>The minutes the player has put into a game, as the Steam library counts them; 0 when it is not in it.</summary>
    public async Task<int> GetPlaytimeInMinutesAsync(
        uint appId,
        bool forceRefresh = false,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        List<Game> library = await _steamApi.GetUserLibrary(forceRefresh);
        return library.FirstOrDefault(game => game.AppId == appId)?.PlaytimeInMinutes ?? 0;
    }

    public async Task<(int Unlocked, int Total)> GetAchievementProgressAsync(
        uint appId,
        bool forceRefresh = false,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        GameAchievementSet achievements = await _steamApi.GetGameAchievements(appId, forceRefresh);
        return (achievements.Achievements.Count(achievement => achievement.IsUnlocked), achievements.Achievements.Count);
    }

    /// <summary>
    /// Returns the games a bingo cell can hold, in the order they were given: games with achievements that are not
    /// all unlocked yet. Cached counts are used where there are any, even old ones; the cell check asks again.
    /// A game whose counts cannot be fetched is kept, as it may still be worth hunting.
    /// </summary>
    public async Task<IReadOnlyList<Game>> FindUnfinishedGamesAsync(
        IReadOnlyList<Game> games,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyDictionary<uint, CachedGameData> cached =
            await _steamApi.GetCachedGameData(games.Select(game => game.AppId).ToList());

        bool[] keep = new bool[games.Count];
        await Parallel.ForEachAsync(
            Enumerable.Range(0, games.Count),
            new ParallelOptions { MaxDegreeOfParallelism = MaximumParallelChecks, CancellationToken = cancellationToken },
            async (index, _) =>
            {
                uint appId = games[index].AppId;
                try
                {
                    cached.TryGetValue(appId, out CachedGameData? data);
                    int total = data?.TotalAchievements?.Value ?? await _steamApi.GetTotalAchievementsForGame(appId);
                    if (total == 0)
                        return;

                    int unlocked = data?.UnlockedAchievements?.Value ?? await _steamApi.GetUserAchievementsForGame(appId);
                    keep[index] = unlocked < total;
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    Console.WriteLine(exception);
                    keep[index] = true;
                }
            });

        return games.Where((_, index) => keep[index]).ToList();
    }

    private static async Task<BingoRuleResult> CheckAsync(
        IBingoRule rule,
        BingoRuleContext context,
        CancellationToken cancellationToken)
    {
        try
        {
            return await rule.IsCompletedAsync(context, cancellationToken)
                ? BingoRuleResult.Completed
                : BingoRuleResult.NotCompleted;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            Console.WriteLine(exception);
            return BingoRuleResult.Failed;
        }
    }
}
