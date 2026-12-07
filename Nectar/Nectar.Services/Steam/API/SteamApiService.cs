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

    public Task<GameAchievementSet?> GetCachedGameAchievements(uint appId) =>
        _cacheService.GetCachedAsync<GameAchievementSet>(GetGameAchievementsCacheKey(appId));

    public async Task<GameAchievementSet> GetGameAchievements(uint appId, bool forceRefresh = false)
    {
        return await _cacheService.GetOrFetchAsync(
            key: GetGameAchievementsCacheKey(appId),
            expiration: ISteamApi.GameAchievementsCacheDuration,
            forceRefresh: forceRefresh,
            fetch: () => FetchGameAchievementsFromSteam(appId));
    }

    private static string GetGameAchievementsCacheKey(uint appId) => $"game_achievements_{appId}";

    private async Task<GameAchievementSet> FetchGameAchievementsFromSteam(uint appId)
    {
        SteamUserStats userStats = GetInterfaceFactory()
            .CreateSteamWebInterface<SteamUserStats>(_httpClient);

        Task<ISteamWebResponse<SchemaForGameResultModel>> schemaTask =
            userStats.GetSchemaForGameAsync(appId, "english");
        Task<IReadOnlyCollection<PlayerAchievementModel>> playerAchievementsTask =
            FetchPlayerAchievementsOrEmpty(userStats, appId);
        Task<IReadOnlyCollection<GlobalAchievementPercentageModel>> globalPercentagesTask =
            FetchGlobalPercentagesOrEmpty(userStats, appId);

        await Task.WhenAll(schemaTask, playerAchievementsTask, globalPercentagesTask);

        IReadOnlyCollection<SchemaGameAchievementModel> schemaAchievements =
            schemaTask.Result?.Data?.AvailableGameStats?.Achievements ?? [];

        Dictionary<string, PlayerAchievementModel> playerAchievementsByName = playerAchievementsTask.Result
            .GroupBy(achievement => achievement.APIName)
            .ToDictionary(group => group.Key, group => group.First());

        Dictionary<string, double> globalPercentagesByName = globalPercentagesTask.Result
            .GroupBy(percentage => percentage.Name)
            .ToDictionary(group => group.Key, group => group.First().Percent);

        List<GameAchievement> achievements = schemaAchievements
            .Select(schemaAchievement =>
            {
                playerAchievementsByName.TryGetValue(schemaAchievement.Name, out PlayerAchievementModel? playerAchievement);
                bool isUnlocked = playerAchievement?.Achieved == 1;

                return new GameAchievement
                {
                    ApiName = schemaAchievement.Name,
                    Name = schemaAchievement.DisplayName ?? schemaAchievement.Name,
                    Description = schemaAchievement.Description ?? string.Empty,
                    IsHidden = schemaAchievement.Hidden == 1,
                    IsUnlocked = isUnlocked,
                    UnlockedAt = isUnlocked ? new DateTimeOffset(playerAchievement!.UnlockTime, TimeSpan.Zero) : null,
                    GlobalUnlockPercentage = globalPercentagesByName.GetValueOrDefault(schemaAchievement.Name)
                };
            })
            .ToList();

        await UpdateAchievementCountCachesAsync(appId, achievements);

        return new GameAchievementSet
        {
            SyncedAt = DateTimeOffset.UtcNow,
            Achievements = achievements
        };
    }

    private async Task UpdateAchievementCountCachesAsync(uint appId, List<GameAchievement> achievements)
    {
        await _cacheService.SetAsync(
            $"user_achievements_{appId}",
            achievements.Count(achievement => achievement.IsUnlocked),
            TimeSpan.FromHours(1));

        await _cacheService.SetAsync(
            $"total_achievements_{appId}",
            achievements.Count,
            TimeSpan.FromDays(7));
    }

    private async Task<IReadOnlyCollection<PlayerAchievementModel>> FetchPlayerAchievementsOrEmpty(
        SteamUserStats userStats,
        uint appId)
    {
        // Steam answers with an error for games without stats, which simply means no unlocks.
        try
        {
            ISteamWebResponse<PlayerAchievementResultModel>? response =
                await userStats.GetPlayerAchievementsAsync(appId, _steamSettings.UserId);
            return response?.Data?.Achievements ?? [];
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return [];
        }
    }

    private static async Task<IReadOnlyCollection<GlobalAchievementPercentageModel>> FetchGlobalPercentagesOrEmpty(
        SteamUserStats userStats,
        uint appId)
    {
        try
        {
            ISteamWebResponse<IReadOnlyCollection<GlobalAchievementPercentageModel>>? response =
                await userStats.GetGlobalAchievementPercentagesForAppAsync(appId);
            return response?.Data ?? [];
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return [];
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