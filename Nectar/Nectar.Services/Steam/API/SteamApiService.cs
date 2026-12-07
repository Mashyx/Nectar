using System.Text.Json;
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

    public async Task<List<Game>> GetUserLibrary(bool forceRefresh = false)
    {
        // The key carries a version because older cached entries lack the playtime in minutes.
        return await _cacheService.GetOrFetchAsync(
            key: "user_library_v2",
            expiration: TimeSpan.FromHours(6),
            forceRefresh: forceRefresh,
            returnExpiredWhileRefreshing: true,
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
            returnExpiredWhileRefreshing: true,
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
            returnExpiredWhileRefreshing: true,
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

    public async Task<string> GetGenreForGame(uint appId)
    {
        try
        {
            return await _cacheService.GetOrFetchAsync(
                key: $"genre_{appId}",
                expiration: TimeSpan.FromDays(30),
                returnExpiredWhileRefreshing: true,
                fetch: () => FetchGenreFromStore(appId));
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException)
        {
            return string.Empty;
        }
    }

    private async Task<string> FetchGenreFromStore(uint appId)
    {
        string url = $"https://store.steampowered.com/api/appdetails?appids={appId}&filters=genres";

        using HttpResponseMessage response = await _httpClient.GetAsync(url);
        response.EnsureSuccessStatusCode();

        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument document = JsonDocument.Parse(json);

        if (!document.RootElement.TryGetProperty(appId.ToString(), out JsonElement app) ||
            !app.TryGetProperty("data", out JsonElement data) ||
            data.ValueKind != JsonValueKind.Object ||
            !data.TryGetProperty("genres", out JsonElement genres))
        {
            return string.Empty;
        }

        List<string> genreNames = genres.EnumerateArray()
            .Select(genre => genre.GetProperty("description").GetString() ?? string.Empty)
            .Where(genreName => genreName.Length > 0)
            .ToList();

        // Steam lists labels such as "Indie" next to real genres, so prefer the first actual genre.
        string[] labelsThatAreNotGenres = ["Indie", "Free To Play", "Early Access"];
        return genreNames.FirstOrDefault(genreName => !labelsThatAreNotGenres.Contains(genreName))
               ?? genreNames.FirstOrDefault()
               ?? string.Empty;
    }

    private Game CreateGameObject(OwnedGameModel ownedGameModel)
    {
        Game game = new Game()
        {
            Title = ownedGameModel.Name,
            AppId = ownedGameModel.AppId,
            PlaytimeInMinutes = (int)ownedGameModel.PlaytimeForever.TotalMinutes,
            RecentPlaytimeInMinutes = (int)(ownedGameModel.PlaytimeLastTwoWeeks?.TotalMinutes ?? 0),
            IconHash = ownedGameModel.ImgIconUrl,
        };
        return game;
    }

    private SteamWebInterfaceFactory GetInterfaceFactory()
    {
        return new SteamWebInterfaceFactory(_steamSettings.ApiKey);
    }
}