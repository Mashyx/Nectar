using Nectar.Domain.Models;
using Steam.Models.SteamCommunity;

namespace Nectar.Services.Steam.API;

public interface ISteamApi
{
    public Task<PlayerSummaryModel> GetPlayerProfile();
    public Task<List<Game>> GetUserLibrary(bool forceRefresh = false);
    public Task<int> GetUserAchievementsForGame(uint AppId);
    public Task<int>  GetTotalAchievementsForGame(uint AppId);
    public Task<string> GetGenreForGame(uint appId);
}
