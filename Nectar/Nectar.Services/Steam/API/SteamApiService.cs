using Microsoft.Extensions.Options;
using Nectar.Integrations.Steam;
using Nectar.Public.Models;
using Nectar.Services.Misc;
using Steam.Models.SteamCommunity;
using SteamWebAPI2.Interfaces;
using SteamWebAPI2.Utilities;

namespace Nectar.Services.Steam.API;

public class SteamApiService : ISteamApi
{
    private readonly SteamSettings _steamSettings;
    private readonly HttpClient _httpClient;

    public SteamApiService(IOptions<SteamSettings> settings,HttpClient httpClient)
    {
        _steamSettings = settings.Value;
        _httpClient = httpClient;
    }

    public async Task<PlayerSummaryModel> GetPlayerProfile()
    {
        SteamWebInterfaceFactory factory = GetInterfaceFactory();
        var webInterface = factory.CreateSteamWebInterface<SteamUser>(_httpClient);
        
        var response = await webInterface.GetPlayerSummaryAsync(_steamSettings.UserId);
        return response.Data;
    }

    public async Task<List<Game>> GetUserLibrary()
    {
        SteamWebInterfaceFactory factory = GetInterfaceFactory();
        var webInterface = factory.CreateSteamWebInterface<PlayerService>(_httpClient);

        var response = await webInterface.GetOwnedGamesAsync(
            steamId: _steamSettings.UserId,
            includeAppInfo: true
        );

        List<Game> data = new List<Game>();
        foreach (OwnedGameModel game in response.Data.OwnedGames)
        {
            data.Add(CreateGameObject(game));
        }

        return data;
    }

    public async Task<int> GetTotalAchievementsForGame(uint appId)
    {
        var userStats = GetInterfaceFactory().CreateSteamWebInterface<SteamUserStats>(_httpClient);
        var schemaResponse = await userStats.GetSchemaForGameAsync(appId);
        var schemaAchievements = schemaResponse?.Data?.AvailableGameStats?.Achievements;
        
        return schemaAchievements?.Count ?? 0;
    }
    
    public async Task<int> GetUserAchievementsForGame(uint appId)
    {
        var userStats = GetInterfaceFactory().CreateSteamWebInterface<SteamUserStats>(_httpClient);
        var playerResponse = await userStats.GetPlayerAchievementsAsync(appId,  _steamSettings.UserId);
        var playerAchievements = playerResponse?.Data?.Achievements;

        return playerAchievements?.Count ?? 0;
    }
    
    private Game CreateGameObject(OwnedGameModel ownedGameModel)
    {
        var game = new Game()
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