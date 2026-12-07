using Microsoft.Extensions.Options;
using Nectar.Domain.Models;
using Nectar.Integrations.Steam;
using Steam.Models;
using Steam.Models.SteamCommunity;
using Steam.Models.SteamPlayer;
using SteamWebAPI2.Interfaces;
using SteamWebAPI2.Utilities;

namespace Nectar.Services.Steam.API;

public class SteamApiService : ISteamApi
{
    private readonly SteamSettings _steamSettings;
    private readonly HttpClient _httpClient;
    private readonly CacheService _cacheService;
    private ISteamApi _steamApiImplementation;

    public SteamApiService(IOptions<SteamSettings> settings,HttpClient httpClient, CacheService cacheService)
    {
        _steamSettings = settings.Value;
        _httpClient = httpClient;
        _cacheService = cacheService;
    }

    public async Task<PlayerSummaryModel> GetPlayerProfile()
    {
        SteamWebInterfaceFactory factory = GetInterfaceFactory();
        SteamUser webInterface = factory.CreateSteamWebInterface<SteamUser>(_httpClient);
        
        ISteamWebResponse<PlayerSummaryModel> response = await webInterface.GetPlayerSummaryAsync(_steamSettings.UserId);
        return response.Data;
    }

    public async Task<List<Game>> GetUserLibrary()
    {
        return await _cacheService.GetOrFetchAsync(
            key: "user_library",
            expiration: TimeSpan.FromHours(6),
            fetch: async () =>
            {
                SteamWebInterfaceFactory factory = GetInterfaceFactory();

                PlayerService webInterface =
                    factory.CreateSteamWebInterface<PlayerService>(_httpClient);

                ISteamWebResponse<OwnedGamesResultModel> response =
                    await webInterface.GetOwnedGamesAsync(
                        steamId: _steamSettings.UserId,
                        includeAppInfo: true
                    );

                List<Game> data = new();

                foreach (OwnedGameModel game in response.Data.OwnedGames)
                {
                    data.Add(CreateGameObject(game));
                }

                return data;
            }
        );
    }
    

    public async Task<int> GetTotalAchievementsForGame(
        uint appId)
    {
        return await _cacheService.GetOrFetchAsync(
            key: $"total_achievements_{appId}",
            expiration: TimeSpan.FromDays(7),
            fetch: () => FetchTotalAchievementsFromSteam(appId));
    }

    private async Task<int> FetchTotalAchievementsFromSteam(uint appId)
    {
        SteamUserStats userStats = GetInterfaceFactory()
            .CreateSteamWebInterface<SteamUserStats>(_httpClient);

        ISteamWebResponse<SchemaForGameResultModel>? response =
            await userStats.GetSchemaForGameAsync(appId);

        IReadOnlyCollection<SchemaGameAchievementModel>? achievements =
            response?.Data?.AvailableGameStats?.Achievements;

        return achievements?.Count ?? 0;
    }

    public async Task<int> GetUserAchievementsForGame(
        uint appId)
    {
        return await _cacheService.GetOrFetchAsync(
            key: $"user_achievements_{appId}",
            expiration: TimeSpan.FromHours(1),
            fetch: () => FetchUserAchievementsFromSteam(appId));
    }

    private async Task<int> FetchUserAchievementsFromSteam(uint appId)
    {
        try
        {
            SteamUserStats userStats = GetInterfaceFactory()
                .CreateSteamWebInterface<SteamUserStats>(_httpClient);

            ISteamWebResponse<PlayerAchievementResultModel>? response =
                await userStats.GetPlayerAchievementsAsync(
                    appId,
                    _steamSettings.UserId);

            IReadOnlyCollection<PlayerAchievementModel>? achievements =
                response?.Data?.Achievements;

            return achievements?.Count(a => a.Achieved == 1) ?? 0;
        }
        catch
        {
            return 0;
        }
    }

    
    private Game CreateGameObject(OwnedGameModel ownedGameModel)
    {
        Game game = new Game()
        {
            Title = ownedGameModel.Name,
            AppId = ownedGameModel.AppId,
            Playtime = $"{ownedGameModel.PlaytimeForever.Hours}:{ownedGameModel.PlaytimeForever.Minutes}",
            IconHash = ownedGameModel.ImgIconUrl,
        };
        return game;
    }

    private SteamWebInterfaceFactory GetInterfaceFactory()
    {
        return new SteamWebInterfaceFactory(_steamSettings.ApiKey);
    }
}