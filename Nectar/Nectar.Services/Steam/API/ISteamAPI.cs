using Nectar.Domain.Models;
using Steam.Models.SteamCommunity;

namespace Nectar.Services.Steam.API;

public interface ISteamApi
{
    public Task<PlayerSummaryModel> GetPlayerProfile();

    /// <summary>Looks up a profile with the given key instead of the saved one, so an account can be checked before it is saved.</summary>
    public Task<PlayerSummaryModel?> FindPlayerProfile(string apiKey, ulong userId);

    /// <summary>Turns a SteamID64, a profile link or a custom profile name into a SteamID64, or null when Steam knows no such profile.</summary>
    public Task<ulong?> ResolveSteamId(string apiKey, string profileText);

    /// <summary>Removes cached data that belongs to the current Steam account.</summary>
    public Task ClearAccountCache();

    /// <summary>Makes all cached achievements and counts outdated, so they are fetched from Steam the next time they are needed.</summary>
    public Task ExpireAchievementCache();
    public Task<List<Game>> GetUserLibrary(bool forceRefresh = false);
    public Task<int> GetUserAchievementsForGame(uint appId, bool forceRefresh = false);
    public Task<int> GetTotalAchievementsForGame(uint appId, bool forceRefresh = false);
    public Task<List<string>> GetTagsForGame(uint appId);

    /// <summary>Returns the names of all store tags Steam knows, sorted, cached for 30 days.</summary>
    public Task<IReadOnlyList<string>> GetAllStoreTags();

    /// <summary>The address of the game's header image from the store service, or null when the store has none.</summary>
    public Task<string?> GetHeaderImageUrl(uint appId);

    /// <summary>Returns the store tags, release date, developers and publishers of a game.</summary>
    public Task<StoreItem> GetStoreItem(uint appId);

    /// <summary>
    /// Returns the store data of many games, fetching what is not cached in batches. Ask for all games at once
    /// before checking them one by one: the checks then find everything in memory.
    /// </summary>
    public Task<IReadOnlyDictionary<uint, StoreItem>> GetStoreItems(
        IReadOnlyCollection<uint> appIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads the cached achievement counts and tags of many games in a few queries, expired values included,
    /// without asking Steam. Games with nothing cached are left out.
    /// </summary>
    public Task<IReadOnlyDictionary<uint, CachedGameData>> GetCachedGameData(IReadOnlyCollection<uint> appIds);

    /// <summary>Returns the last cached achievements for a game, even when they have expired, or null when none are cached.</summary>
    public Task<GameAchievementSet?> GetCachedGameAchievements(uint appId);
    /// <summary>Reads cached achievement sets for many games in one query, including expired sets.</summary>
    public Task<IReadOnlyDictionary<uint, CachedValue<GameAchievementSet>>> GetManyCachedGameAchievements(
        IReadOnlyCollection<uint> appIds);

    /// <summary>Returns the achievements for a game, fetching them from Steam when the cache is missing, expired or a refresh is forced.</summary>
    public Task<GameAchievementSet> GetGameAchievements(uint appId, bool forceRefresh = false);

    public static readonly TimeSpan GameAchievementsCacheDuration = TimeSpan.FromMinutes(10);
}
