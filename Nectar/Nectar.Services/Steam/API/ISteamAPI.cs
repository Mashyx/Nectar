using Nectar.Domain.Models;
using Steam.Models.SteamCommunity;

namespace Nectar.Services.Steam.API;

public interface ISteamApi
{
    public Task<PlayerSummaryModel> GetPlayerProfile();
    public Task<List<Game>> GetUserLibrary(bool forceRefresh = false);
    public Task<int> GetUserAchievementsForGame(uint AppId);
    public Task<int>  GetTotalAchievementsForGame(uint AppId);
    public Task<List<string>> GetGenresForGame(uint appId);

    /// <summary>Returns the last cached achievements for a game, even when they have expired, or null when none are cached.</summary>
    public Task<GameAchievementSet?> GetCachedGameAchievements(uint appId);

    /// <summary>Returns the achievements for a game, fetching them from Steam when the cache is missing, expired or a refresh is forced.</summary>
    public Task<GameAchievementSet> GetGameAchievements(uint appId, bool forceRefresh = false);

    public static readonly TimeSpan GameAchievementsCacheDuration = TimeSpan.FromMinutes(10);
}
