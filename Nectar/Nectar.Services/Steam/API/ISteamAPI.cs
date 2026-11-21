using Nectar.Public.Models;
using Steam.Models.SteamCommunity;

namespace Nectar.Services.Steam.API;

public interface ISteamApi
{
    public Task<PlayerSummaryModel> GetPlayerProfile();
    public Task<List<Game>> GetUserLibrary();
    public Task<int> GetUserAchievementsForGame(uint AppId);
    public Task<int>  GetTotalAchievementsForGame(uint AppId);
}